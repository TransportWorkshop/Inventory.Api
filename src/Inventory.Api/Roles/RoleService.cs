using Inventory.Api.Auth;
using MongoDB.Bson;

namespace Inventory.Api.Roles;

public sealed class RoleService(IUserStore store)
{
    public async Task<RoleResponse[]> ListAsync(CancellationToken cancellationToken) =>
        (await store.ListRolesAsync(cancellationToken)).Select(RoleResponse.FromRole).ToArray();

    public async Task<RoleResponse?> FindAsync(string id, CancellationToken cancellationToken)
    {
        var role = ObjectId.TryParse(id, out _) ? await store.FindRoleAsync(id, cancellationToken) : null;
        return role is null ? null : RoleResponse.FromRole(role);
    }

    public async Task<RoleResponse?> CreateAsync(CreateRoleRequest request, CancellationToken cancellationToken)
    {
        var role = new Role { Name = request.Name, NormalizedName = request.Name.ToUpperInvariant(), Description = request.Description.Trim() };
        return await store.CreateRoleAsync(role, cancellationToken) ? RoleResponse.FromRole(role) : null;
    }

    public Task<bool> UpdateAsync(string id, UpdateRoleRequest request, CancellationToken cancellationToken) =>
        ObjectId.TryParse(id, out _) ? store.UpdateRoleDescriptionAsync(id, request.Description.Trim(), cancellationToken) : Task.FromResult(false);
}
