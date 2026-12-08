using Inventory.Data.Repositories;
using Inventory.Entities;
using Inventory.Entities.Contracts;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Inventory.Services.Accounts;

public interface IUserService
{
    Task<PageResponse<ManagedUserResponse>> ListAsync(int page, int pageSize, CancellationToken cancellationToken);
    Task<ManagedUserResponse?> FindAsync(Guid id, CancellationToken cancellationToken);
    Task<Result<ManagedUserResponse>> CreateAsync(CreateUserRequest request, CancellationToken cancellationToken, bool emailConfirmed = true);
    Task<Result> UpdateAsync(Guid id, Guid actorId, UserDetailsRequest request, CancellationToken cancellationToken);
    Task<Result> SetEnabledAsync(Guid id, Guid actorId, bool isEnabled, CancellationToken cancellationToken);
    Task<Result> ReviewRegistrationAsync(Guid id, bool approve, CancellationToken cancellationToken);
    Task<Result> ChangePasswordAsync(Guid id, string password, CancellationToken cancellationToken);
}

public sealed class UserService(IDatabaseRepository database, IAccountRepository repository, UserManager<AppUser> users, AuditLog audit) : IUserService
{
    private const string NotFound = "Usuario no encontrado";
    private const string DuplicateAccount = "El correo o nombre de usuario ya existe";
    private const string LastAdministrator = "Debe quedar al menos un administrador habilitado";
    private const string UnknownBranches = "Uno o más locales no existen";

    public Task<PageResponse<ManagedUserResponse>> ListAsync(int page, int pageSize, CancellationToken cancellationToken) =>
        repository.ListUsersAsync(page, pageSize, cancellationToken);

    public async Task<ManagedUserResponse?> FindAsync(Guid id, CancellationToken cancellationToken)
    {
        var user = await users.FindByIdAsync(id.ToString());
        return user is null ? null : await ToResponseAsync(user, cancellationToken);
    }

    public async Task<Result<ManagedUserResponse>> CreateAsync(CreateUserRequest request, CancellationToken cancellationToken, bool emailConfirmed = true)
    {
        var roles = await ResolveRolesAsync(request.Roles, cancellationToken);
        if (roles is null) return Result<ManagedUserResponse>.Fail(Result.Invalid("Uno o más roles no existen"));
        var branchIds = await ResolveBranchesAsync(request.BranchIds, cancellationToken);
        if (branchIds is null) return Result<ManagedUserResponse>.Fail(Result.Invalid(UnknownBranches));

        var user = new AppUser
        {
            DisplayName = request.DisplayName.Trim(),
            UserName = request.UserName.Trim(),
            Email = request.Email.Trim(),
            EmailConfirmed = emailConfirmed,
            IsEnabled = emailConfirmed,
            ApprovalStatus = emailConfirmed ? "Approved" : "Pending"
        };
        await using var transaction = await database.BeginTransactionAsync(cancellationToken);
        var failure = await ToFailureAsync(() => users.CreateAsync(user, request.Password))
            ?? await ToFailureAsync(() => users.AddToRolesAsync(user, roles));
        if (failure is not null) return Result<ManagedUserResponse>.Fail(failure);
        await repository.SetUserBranchesAsync(user.Id, branchIds, cancellationToken);
        await audit.WriteAsync("User.Created", "User", user.Id, $"Cuenta {user.UserName}; roles: {string.Join(", ", roles)}; locales: {Describe(branchIds)}", cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return await ToResponseAsync(user, cancellationToken);
    }

    public async Task<Result> UpdateAsync(Guid id, Guid actorId, UserDetailsRequest request, CancellationToken cancellationToken)
    {
        var roles = await ResolveRolesAsync(request.Roles, cancellationToken);
        if (roles is null) return Result.Invalid("Uno o más roles no existen");
        var branchIds = await ResolveBranchesAsync(request.BranchIds, cancellationToken);
        if (branchIds is null) return Result.Invalid(UnknownBranches);

        await using var transaction = await BeginAdministratorGuardAsync(cancellationToken);
        var user = await users.FindByIdAsync(id.ToString());
        if (user is null) return Result.NotFound(NotFound);

        var currentRoles = await users.GetRolesAsync(user);
        if (currentRoles.Contains(AppRole.Administrator) && !roles.Contains(AppRole.Administrator))
        {
            if (id == actorId) return Result.Conflict("No puede quitarse a sí mismo el rol de administrador");
            if (user.IsEnabled && await CountEnabledAdministratorsAsync(cancellationToken) <= 1) return Result.Conflict(LastAdministrator);
        }

        user.DisplayName = request.DisplayName.Trim();
        user.UserName = request.UserName.Trim();
        user.Email = request.Email.Trim();
        var failure = await ToFailureAsync(() => users.UpdateAsync(user))
            ?? await ToFailureAsync(() => users.RemoveFromRolesAsync(user, currentRoles.Except(roles)))
            ?? await ToFailureAsync(() => users.AddToRolesAsync(user, roles.Except(currentRoles)));
        if (failure is not null) return failure;
        await repository.SetUserBranchesAsync(user.Id, branchIds, cancellationToken);
        await audit.WriteAsync("User.Updated", "User", user.Id, $"Cuenta {user.UserName}; roles: {string.Join(", ", roles)}; locales: {Describe(branchIds)}", cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return Result.Ok();
    }

    public async Task<Result> SetEnabledAsync(Guid id, Guid actorId, bool isEnabled, CancellationToken cancellationToken)
    {
        await using var transaction = await BeginAdministratorGuardAsync(cancellationToken);
        var user = await users.FindByIdAsync(id.ToString());
        if (user is null) return Result.NotFound(NotFound);
        if (user.ApprovalStatus != "Approved") return Result.Conflict("La solicitud debe revisarse antes de cambiar el estado de la cuenta");
        if (!isEnabled && user.IsEnabled)
        {
            if (id == actorId) return Result.Conflict("No puede deshabilitar su propia cuenta");
            if (await users.IsInRoleAsync(user, AppRole.Administrator) && await CountEnabledAdministratorsAsync(cancellationToken) <= 1)
            {
                return Result.Conflict(LastAdministrator);
            }
        }

        user.IsEnabled = isEnabled;
        var failure = await ToFailureAsync(() => users.UpdateAsync(user));
        if (failure is not null) return failure;
        await audit.WriteAsync(isEnabled ? "User.Enabled" : "User.Disabled", "User", user.Id, $"Cuenta {user.UserName} {(isEnabled ? "habilitada" : "deshabilitada")}", cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return Result.Ok();
    }

    public async Task<Result> ReviewRegistrationAsync(Guid id, bool approve, CancellationToken cancellationToken)
    {
        await using var transaction = await BeginAdministratorGuardAsync(cancellationToken);
        var user = await users.FindByIdAsync(id.ToString());
        if (user is null) return Result.NotFound(NotFound);
        if (user.ApprovalStatus != "Pending") return Result.Conflict("Esta solicitud ya fue revisada");
        if (approve && (await repository.FindUserBranchIdsAsync(id, cancellationToken)).Length == 0)
            return Result.Conflict("Asigne al menos un local antes de aprobar la solicitud");
        user.ApprovalStatus = approve ? "Approved" : "Rejected";
        user.IsEnabled = approve;
        var failure = await ToFailureAsync(() => users.UpdateAsync(user));
        if (failure is not null) return failure;
        await audit.WriteAsync(approve ? "User.Approved" : "User.Rejected", "User", user.Id, $"Solicitud de {user.UserName} {(approve ? "aprobada" : "rechazada")}", cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return Result.Ok();
    }

    public async Task<Result> ChangePasswordAsync(Guid id, string password, CancellationToken cancellationToken)
    {
        var user = await users.FindByIdAsync(id.ToString());
        if (user is null) return Result.NotFound(NotFound);

        await using var transaction = await database.BeginTransactionAsync(cancellationToken);
        var failure = await ToFailureAsync(() => users.RemovePasswordAsync(user))
            ?? await ToFailureAsync(() => users.AddPasswordAsync(user, password));
        if (failure is not null) return failure;
        await audit.WriteAsync("User.PasswordChanged", "User", user.Id, $"Contraseña de {user.UserName} restablecida", cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return Result.Ok();
    }

    private async Task<string[]?> ResolveRolesAsync(IEnumerable<string> names, CancellationToken cancellationToken)
    {
        var normalized = names.Select(name => name.Trim().ToUpperInvariant()).Distinct().ToArray();
        var roles = await repository.FindRoleNamesAsync(normalized, cancellationToken);
        return roles.Length == normalized.Length ? roles : null;
    }

    private async Task<int[]?> ResolveBranchesAsync(IEnumerable<int> ids, CancellationToken cancellationToken)
    {
        var distinct = ids.Distinct().ToArray();
        return distinct.Length == 0 || await repository.CountBranchesAsync(distinct, cancellationToken) == distinct.Length ? distinct : null;
    }

    private static string Describe(int[] branchIds) => branchIds.Length == 0 ? "ninguno" : string.Join(", ", branchIds.Order());

    private async Task<Microsoft.EntityFrameworkCore.Storage.IDbContextTransaction> BeginAdministratorGuardAsync(CancellationToken cancellationToken)
    {
        var transaction = await database.BeginTransactionAsync(cancellationToken);
        await repository.LockAdministratorsAsync(cancellationToken);
        return transaction;
    }

    private Task<int> CountEnabledAdministratorsAsync(CancellationToken cancellationToken) => repository.CountEnabledAdministratorsAsync(cancellationToken);

    private async Task<ManagedUserResponse> ToResponseAsync(AppUser user, CancellationToken cancellationToken) =>
        new(user.Id, user.Email!, user.DisplayName, user.UserName!, (await users.GetRolesAsync(user)).Order().ToArray(), user.IsEnabled,
            await repository.FindUserBranchIdsAsync(user.Id, cancellationToken), user.ApprovalStatus);

    private static async Task<Result?> ToFailureAsync(Func<Task<IdentityResult>> operation)
    {
        try
        {
            var result = await operation();
            if (result.Succeeded) return null;
            return result.Errors.Any(error => error.Code is "DuplicateUserName" or "DuplicateEmail")
                ? Result.Conflict(DuplicateAccount)
                : Result.Invalid("Los datos de la cuenta no cumplen las reglas de seguridad");
        }
        catch (DbUpdateException exception) when (exception.IsUniqueViolation())
        {
            return Result.Conflict(DuplicateAccount);
        }
    }
}
