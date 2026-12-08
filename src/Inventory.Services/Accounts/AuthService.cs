using Inventory.Entities;
using Inventory.Entities.Contracts;
using Microsoft.AspNetCore.Identity;

namespace Inventory.Services.Accounts;

public sealed record AuthenticatedUser(UserResponse User, string SecurityStamp);

public sealed record LoginResult(AuthenticatedUser? Account, bool ApprovalPending = false);

public interface IAuthService
{
    Task<Result<UserResponse>> RegisterAsync(RegisterRequest request, CancellationToken cancellationToken);
    Task<LoginResult> LoginAsync(LoginRequest request);
    Task<AuthenticatedUser?> FindActiveAsync(Guid id, string? securityStamp);
}

public sealed class AuthService(UserManager<AppUser> users, IUserService accounts) : IAuthService
{
    private static readonly AppUser DummyUser = new();
    private static readonly string DummyHash = new PasswordHasher<AppUser>().HashPassword(DummyUser, Guid.NewGuid().ToString());

    public async Task<Result<UserResponse>> RegisterAsync(RegisterRequest request, CancellationToken cancellationToken)
    {
        var created = await accounts.CreateAsync(new CreateUserRequest
        {
            DisplayName = request.DisplayName,
            UserName = request.UserName,
            Email = request.Email,
            Password = request.Password,
            Roles = [AppRole.User]
        }, cancellationToken, emailConfirmed: false);
        if (!created.Succeeded) return Result<UserResponse>.Fail(created);
        var user = created.Value!;
        return new UserResponse(user.Id, user.Email, user.DisplayName, user.UserName, user.Roles);
    }

    public async Task<LoginResult> LoginAsync(LoginRequest request)
    {
        var identifier = request.Identifier.Trim();
        var user = identifier.Contains('@') ? await users.FindByEmailAsync(identifier) : await users.FindByNameAsync(identifier);
        if (user is null)
        {
            users.PasswordHasher.VerifyHashedPassword(DummyUser, DummyHash, request.Password);
            return new LoginResult(null);
        }

        if (await users.IsLockedOutAsync(user))
        {
            return new LoginResult(null);
        }

        if (!await users.CheckPasswordAsync(user, request.Password))
        {
            await users.AccessFailedAsync(user);
            return new LoginResult(null);
        }

        await users.ResetAccessFailedCountAsync(user);
        if (user.ApprovalStatus == "Pending") return new LoginResult(null, ApprovalPending: true);
        if (!user.IsEnabled || user.ApprovalStatus != "Approved") return new LoginResult(null);
        return new LoginResult(await ToAuthenticatedAsync(user));
    }

    public async Task<AuthenticatedUser?> FindActiveAsync(Guid id, string? securityStamp)
    {
        var user = await users.FindByIdAsync(id.ToString());
        return user is { IsEnabled: true, ApprovalStatus: "Approved" } && user.SecurityStamp == securityStamp ? await ToAuthenticatedAsync(user) : null;
    }

    private async Task<AuthenticatedUser> ToAuthenticatedAsync(AppUser user) => new(
        new UserResponse(user.Id, user.Email!, user.DisplayName, user.UserName!, (await users.GetRolesAsync(user)).Order().ToArray()),
        user.SecurityStamp!);
}
