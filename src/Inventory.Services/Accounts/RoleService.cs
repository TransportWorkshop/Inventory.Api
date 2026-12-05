using Inventory.Data;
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

public sealed class RoleService(InventoryDbContext db, RoleManager<AppRole> roles) : IRoleService
{
    public async Task<IReadOnlyList<RoleResponse>> ListAsync(CancellationToken cancellationToken) =>
        await db.Roles.AsNoTracking().OrderBy(role => role.NormalizedName)
            .Select(role => new RoleResponse(role.Id, role.Name!, role.Description)).ToListAsync(cancellationToken);

    public Task<RoleResponse?> FindAsync(Guid id, CancellationToken cancellationToken) =>
        db.Roles.AsNoTracking().Where(role => role.Id == id)
            .Select(role => new RoleResponse(role.Id, role.Name!, role.Description)).SingleOrDefaultAsync(cancellationToken);

    public async Task<Result<RoleResponse>> CreateAsync(CreateRoleRequest request, CancellationToken cancellationToken)
    {
        var role = new AppRole { Name = request.Name.Trim(), Description = request.Description.Trim() };
        var duplicate = Result<RoleResponse>.Fail(Result.Conflict("Ya existe un rol con ese nombre"));
        try
        {
            return (await roles.CreateAsync(role)).Succeeded ? new RoleResponse(role.Id, role.Name, role.Description) : duplicate;
        }
        catch (DbUpdateException exception) when (exception.IsUniqueViolation())
        {
            return duplicate;
        }
    }

    public async Task<Result> UpdateAsync(Guid id, UpdateRoleRequest request, CancellationToken cancellationToken)
    {
        var description = request.Description.Trim();
        var changed = await db.Roles.Where(role => role.Id == id)
            .ExecuteUpdateAsync(setters => setters.SetProperty(role => role.Description, description), cancellationToken);
        return changed == 0 ? Result.NotFound("Rol no encontrado") : Result.Ok();
    }
}
