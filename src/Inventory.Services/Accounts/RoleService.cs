using Inventory.Data.Repositories;
using Inventory.Entities;
using Inventory.Entities.Contracts;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Inventory.Services.Accounts;

public interface IRoleService
{
    Task<IReadOnlyList<RoleResponse>> ListAsync(CancellationToken cancellationToken);
    Task<RoleResponse?> FindAsync(Guid id, CancellationToken cancellationToken);
    Task<Result<RoleResponse>> CreateAsync(CreateRoleRequest request, CancellationToken cancellationToken);
    Task<Result> UpdateAsync(Guid id, UpdateRoleRequest request, CancellationToken cancellationToken);
}

public sealed class RoleService(IAccountRepository repository, RoleManager<AppRole> roles, AuditLog audit) : IRoleService
{
    public Task<IReadOnlyList<RoleResponse>> ListAsync(CancellationToken cancellationToken) => repository.ListRolesAsync(cancellationToken);

    public Task<RoleResponse?> FindAsync(Guid id, CancellationToken cancellationToken) => repository.FindRoleAsync(id, cancellationToken);

    public async Task<Result<RoleResponse>> CreateAsync(CreateRoleRequest request, CancellationToken cancellationToken)
    {
        var role = new AppRole { Name = request.Name.Trim(), Description = request.Description.Trim() };
        var duplicate = Result<RoleResponse>.Fail(Result.Conflict("Ya existe un rol con ese nombre"));
        try
        {
            if (!(await roles.CreateAsync(role)).Succeeded) return duplicate;
        }
        catch (DbUpdateException exception) when (exception.IsUniqueViolation())
        {
            return duplicate;
        }
        await audit.WriteAsync("Role.Created", "Role", role.Name, $"Rol {role.Name}: {role.Description}", cancellationToken);
        return new RoleResponse(role.Id, role.Name, role.Description);
    }

    public async Task<Result> UpdateAsync(Guid id, UpdateRoleRequest request, CancellationToken cancellationToken)
    {
        var changed = await repository.UpdateRoleDescriptionAsync(id, request.Description.Trim(), cancellationToken);
        if (changed == 0) return Result.NotFound("Rol no encontrado");
        var role = (await repository.FindRoleAsync(id, cancellationToken))!;
        await audit.WriteAsync("Role.Updated", "Role", role.Name, $"Rol {role.Name}: {role.Description}", cancellationToken);
        return Result.Ok();
    }
}
