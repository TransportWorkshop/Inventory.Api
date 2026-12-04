using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;

namespace Inventory.Api.Auth;

public sealed class AdminInitializer(IUserStore users, IPasswordHasher<User> passwordHasher, IOptions<BootstrapAdminOptions> options)
{
    public async Task<AdminInitializationResult> InitializeAsync(CancellationToken cancellationToken)
    {
        var settings = options.Value;
        var normalizedEmail = User.NormalizeEmail(settings.Email);

        if (await users.FindByEmailAsync(normalizedEmail, cancellationToken) is not null)
        {
            return AdminInitializationResult.ExistingEmail;
        }
        if (await users.FindByUserNameAsync(User.NormalizeEmail(settings.UserName), cancellationToken) is not null)
        {
            return AdminInitializationResult.DuplicateUserName;
        }

        var user = new User
        {
            Email = settings.Email.Trim(),
            NormalizedEmail = normalizedEmail,
            DisplayName = settings.DisplayName.Trim(),
            UserName = settings.UserName,
            NormalizedUserName = User.NormalizeEmail(settings.UserName),
            Roles = ["Administrator"]
        };
        user.PasswordHash = passwordHasher.HashPassword(user, settings.Password);
        if (await users.CreateAsync(user, cancellationToken))
        {
            return AdminInitializationResult.Created;
        }
        return await users.FindByEmailAsync(normalizedEmail, cancellationToken) is not null
            ? AdminInitializationResult.ExistingEmail : AdminInitializationResult.DuplicateUserName;
    }
}

public enum AdminInitializationResult
{
    Created,
    ExistingEmail,
    DuplicateUserName
}
