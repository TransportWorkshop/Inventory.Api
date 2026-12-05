using Inventory.Data;
using Inventory.Entities;
using Inventory.Entities.Contracts;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Inventory.Services.Accounts;

public interface IUserService
{
    Task<PageResponse<ManagedUserResponse>> ListAsync(int page, int pageSize, CancellationToken cancellationToken);
    Task<ManagedUserResponse?> FindAsync(Guid id, CancellationToken cancellationToken);
    Task<Result<ManagedUserResponse>> CreateAsync(CreateUserRequest request, CancellationToken cancellationToken);
    Task<Result> UpdateAsync(Guid id, Guid actorId, UserDetailsRequest request, CancellationToken cancellationToken);
    Task<Result> SetEnabledAsync(Guid id, Guid actorId, bool isEnabled, CancellationToken cancellationToken);
    Task<Result> ChangePasswordAsync(Guid id, string password, CancellationToken cancellationToken);
}

public sealed class UserService(InventoryDbContext db, UserManager<AppUser> users) : IUserService
{
    private const string NotFound = "Usuario no encontrado";
    private const string DuplicateAccount = "El correo o nombre de usuario ya existe";
    private const string LastAdministrator = "Debe quedar al menos un administrador habilitado";

    public async Task<PageResponse<ManagedUserResponse>> ListAsync(int page, int pageSize, CancellationToken cancellationToken)
    {
        var accounts = await db.Users.AsNoTracking().OrderBy(user => user.NormalizedUserName)
            .Select(user => new
            {
                user.Id,
                user.Email,
                user.DisplayName,
                user.UserName,
                user.IsEnabled,
                Roles = db.UserRoles.Where(link => link.UserId == user.Id)
                    .Join(db.Roles, link => link.RoleId, role => role.Id, (_, role) => role.Name!).ToList()
            })
            .ToPageAsync(page, pageSize, cancellationToken);
        return new PageResponse<ManagedUserResponse>(
            accounts.Items.Select(user => new ManagedUserResponse(user.Id, user.Email!, user.DisplayName, user.UserName!, user.Roles.Order().ToArray(), user.IsEnabled)).ToArray(),
            accounts.Page, accounts.PageSize, accounts.Total);
    }

    public async Task<ManagedUserResponse?> FindAsync(Guid id, CancellationToken cancellationToken)
    {
        var user = await users.FindByIdAsync(id.ToString());
        return user is null ? null : await ToResponseAsync(user);
    }

    public async Task<Result<ManagedUserResponse>> CreateAsync(CreateUserRequest request, CancellationToken cancellationToken)
    {
        var roles = await ResolveRolesAsync(request.Roles, cancellationToken);
        if (roles is null) return Result<ManagedUserResponse>.Fail(Result.Invalid("Uno o más roles no existen"));

        var user = new AppUser
        {
            DisplayName = request.DisplayName.Trim(),
            UserName = request.UserName.Trim(),
            Email = request.Email.Trim()
        };
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var failure = await ToFailureAsync(() => users.CreateAsync(user, request.Password))
            ?? await ToFailureAsync(() => users.AddToRolesAsync(user, roles));
        if (failure is not null) return Result<ManagedUserResponse>.Fail(failure);
        await transaction.CommitAsync(cancellationToken);
        return await ToResponseAsync(user);
    }

    public async Task<Result> UpdateAsync(Guid id, Guid actorId, UserDetailsRequest request, CancellationToken cancellationToken)
    {
        var roles = await ResolveRolesAsync(request.Roles, cancellationToken);
        if (roles is null) return Result.Invalid("Uno o más roles no existen");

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
        await transaction.CommitAsync(cancellationToken);
        return Result.Ok();
    }

    public async Task<Result> SetEnabledAsync(Guid id, Guid actorId, bool isEnabled, CancellationToken cancellationToken)
    {
        await using var transaction = await BeginAdministratorGuardAsync(cancellationToken);
        var user = await users.FindByIdAsync(id.ToString());
        if (user is null) return Result.NotFound(NotFound);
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
        await transaction.CommitAsync(cancellationToken);
        return Result.Ok();
    }

    public async Task<Result> ChangePasswordAsync(Guid id, string password, CancellationToken cancellationToken)
    {
        var user = await users.FindByIdAsync(id.ToString());
        if (user is null) return Result.NotFound(NotFound);

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var failure = await ToFailureAsync(() => users.RemovePasswordAsync(user))
            ?? await ToFailureAsync(() => users.AddPasswordAsync(user, password));
        if (failure is not null) return failure;
        await transaction.CommitAsync(cancellationToken);
        return Result.Ok();
    }

    private async Task<string[]?> ResolveRolesAsync(IEnumerable<string> names, CancellationToken cancellationToken)
    {
        var normalized = names.Select(name => name.Trim().ToUpperInvariant()).Distinct().ToArray();
        var roles = await db.Roles.AsNoTracking().Where(role => normalized.Contains(role.NormalizedName!)).Select(role => role.Name!).ToArrayAsync(cancellationToken);
        return roles.Length == normalized.Length ? roles : null;
    }

    private async Task<Microsoft.EntityFrameworkCore.Storage.IDbContextTransaction> BeginAdministratorGuardAsync(CancellationToken cancellationToken)
    {
        var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        await db.Database.ExecuteSqlRawAsync(
            "DECLARE @result int; EXEC @result = sp_getapplock @Resource = N'AdministratorAccounts', @LockMode = N'Exclusive', @LockOwner = N'Transaction', @LockTimeout = 10000; IF @result < 0 THROW 50001, N'Administrator lock timeout', 1;",
            cancellationToken);
        return transaction;
    }

    private Task<int> CountEnabledAdministratorsAsync(CancellationToken cancellationToken) =>
        db.Users.CountAsync(user => user.IsEnabled && db.UserRoles.Any(link => link.UserId == user.Id
            && db.Roles.Any(role => role.Id == link.RoleId && role.NormalizedName == "ADMINISTRATOR")), cancellationToken);

    private async Task<ManagedUserResponse> ToResponseAsync(AppUser user) =>
        new(user.Id, user.Email!, user.DisplayName, user.UserName!, (await users.GetRolesAsync(user)).Order().ToArray(), user.IsEnabled);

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
