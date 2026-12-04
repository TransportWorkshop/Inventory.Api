using Inventory.Api.Auth;
using Microsoft.AspNetCore.Identity;
using MongoDB.Bson;

namespace Inventory.Api.Users;

public sealed class UserService(IUserStore users, IPasswordHasher<User> passwordHasher)
{
    public async Task<UserPageResponse> ListAsync(int page, int pageSize, CancellationToken cancellationToken)
    {
        var (items, total) = await users.ListAsync(page, pageSize, cancellationToken);
        return new UserPageResponse(items.Select(ManagedUserResponse.FromUser).ToArray(), page, pageSize, total);
    }

    public async Task<ManagedUserResponse?> FindAsync(string id, CancellationToken cancellationToken)
    {
        if (!ObjectId.TryParse(id, out _))
        {
            return null;
        }

        var user = await users.FindByIdAsync(id, cancellationToken);
        return user is null ? null : ManagedUserResponse.FromUser(user);
    }

    public async Task<ManagedUserResponse?> CreateAsync(CreateUserRequest request, CancellationToken cancellationToken)
    {
        var roleNames = await ResolveRolesAsync(request.Details.Roles, cancellationToken);
        if (roleNames is null)
        {
            throw new InvalidRoleException();
        }
        var user = new User
        {
            Email = request.Details.Email.Trim(),
            NormalizedEmail = User.NormalizeEmail(request.Details.Email),
            DisplayName = request.Details.DisplayName.Trim(),
            UserName = request.Details.UserName,
            NormalizedUserName = User.NormalizeEmail(request.Details.UserName),
            Roles = roleNames
        };
        user.PasswordHash = passwordHasher.HashPassword(user, request.Password);
        return await users.CreateAsync(user, cancellationToken) ? ManagedUserResponse.FromUser(user) : null;
    }

    public async Task<UserChangeResult> UpdateAsync(string id, string actorId, UserDetailsRequest request, CancellationToken cancellationToken)
    {
        if (!ObjectId.TryParse(id, out _))
        {
            return UserChangeResult.NotFound;
        }

        var roles = await ResolveRolesAsync(request.Roles, cancellationToken);
        if (roles is null)
        {
            return UserChangeResult.InvalidRoles;
        }
        if (ObjectId.Parse(id) == ObjectId.Parse(actorId) && !roles.Contains("Administrator", StringComparer.Ordinal))
        {
            return UserChangeResult.SelfRestricted;
        }

        return await users.UpdateDetailsAsync(id, request.Email.Trim(), User.NormalizeEmail(request.Email), request.DisplayName.Trim(), request.UserName, User.NormalizeEmail(request.UserName), roles, cancellationToken);
    }

    public Task<UserChangeResult> SetEnabledAsync(string id, string actorId, bool enabled, CancellationToken cancellationToken)
    {
        if (!ObjectId.TryParse(id, out _))
        {
            return Task.FromResult(UserChangeResult.NotFound);
        }

        if (ObjectId.Parse(id) == ObjectId.Parse(actorId) && !enabled)
        {
            return Task.FromResult(UserChangeResult.SelfRestricted);
        }

        return users.SetEnabledAsync(id, enabled, cancellationToken);
    }

    public async Task<UserChangeResult> ChangePasswordAsync(string id, string password, CancellationToken cancellationToken)
    {
        if (!ObjectId.TryParse(id, out _))
        {
            return UserChangeResult.NotFound;
        }

        var user = await users.FindByIdAsync(id, cancellationToken);
        if (user is null)
        {
            return UserChangeResult.NotFound;
        }

        return await users.SetPasswordHashAsync(id, passwordHasher.HashPassword(user, password), cancellationToken);
    }

    private async Task<string[]?> ResolveRolesAsync(string[] names, CancellationToken cancellationToken)
    {
        var roles = await users.ListRolesAsync(cancellationToken);
        var resolved = names.Select(name => roles.SingleOrDefault(role => role.NormalizedName == name.ToUpperInvariant())?.Name).ToArray();
        return resolved.Any(name => name is null) || resolved.Distinct(StringComparer.Ordinal).Count() != resolved.Length
            ? null : resolved.Select(name => name!).ToArray();
    }
}

public sealed class InvalidRoleException : Exception;

public enum UserChangeResult
{
    Success,
    NotFound,
    DuplicateEmail,
    InvalidRoles,
    SelfRestricted
}
