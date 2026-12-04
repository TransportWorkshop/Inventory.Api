using Inventory.Api.Users;
using Inventory.Api.Roles;

namespace Inventory.Api.Auth;

public interface IUserStore
{
    Task EnsureInitializedAsync(CancellationToken cancellationToken);
    Task<User?> FindByEmailAsync(string normalizedEmail, CancellationToken cancellationToken);
    Task<User?> FindByUserNameAsync(string normalizedUserName, CancellationToken cancellationToken);
    Task<User?> FindByIdAsync(string id, CancellationToken cancellationToken);
    Task<IReadOnlyList<Role>> ListRolesAsync(CancellationToken cancellationToken);
    Task<Role?> FindRoleAsync(string id, CancellationToken cancellationToken);
    Task<bool> CreateRoleAsync(Role role, CancellationToken cancellationToken);
    Task<bool> UpdateRoleDescriptionAsync(string id, string description, CancellationToken cancellationToken);
    Task<bool> CreateAsync(User user, CancellationToken cancellationToken);
    Task<(IReadOnlyList<User> Items, long Total)> ListAsync(int page, int pageSize, CancellationToken cancellationToken);
    Task<UserChangeResult> UpdateDetailsAsync(string id, string email, string normalizedEmail, string displayName, string? userName, string? normalizedUserName, string[] roles, CancellationToken cancellationToken);
    Task<UserChangeResult> SetEnabledAsync(string id, bool enabled, CancellationToken cancellationToken);
    Task<UserChangeResult> SetPasswordHashAsync(string id, string hash, CancellationToken cancellationToken);
    Task UpdatePasswordHashAsync(string id, string previousHash, string passwordHash, CancellationToken cancellationToken);
}
