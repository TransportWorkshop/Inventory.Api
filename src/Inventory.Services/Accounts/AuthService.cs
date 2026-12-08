using Inventory.Entities;
using Inventory.Entities.Contracts;
using System.Net;
using System.Text;
using Microsoft.AspNetCore.Identity;
using System.Buffers.Text;
using Microsoft.Extensions.Options;

namespace Inventory.Services.Accounts;

public sealed record AuthenticatedUser(UserResponse User, string SecurityStamp);

public sealed record LoginResult(AuthenticatedUser? Account, bool EmailNotConfirmed = false);

public interface IAuthService
{
    Task<Result<UserResponse>> RegisterAsync(RegisterRequest request, CancellationToken cancellationToken);
    Task<LoginResult> LoginAsync(LoginRequest request);
    Task<bool> ConfirmEmailAsync(Guid userId, string code, CancellationToken cancellationToken);
    Task ResendConfirmationAsync(string email, CancellationToken cancellationToken);
    Task<AuthenticatedUser?> FindActiveAsync(Guid id, string? securityStamp);
}

public sealed class AuthService(UserManager<AppUser> users, IUserService accounts, IEmailSender email, IOptions<AccountEmailOptions> options, AuditLog audit) : IAuthService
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
        await SendConfirmationAsync((await users.FindByIdAsync(user.Id.ToString()))!, cancellationToken);
        return new UserResponse(user.Id, user.Email, user.DisplayName, user.UserName, user.Roles);
    }

    public async Task<bool> ConfirmEmailAsync(Guid userId, string code, CancellationToken cancellationToken)
    {
        var user = await users.FindByIdAsync(userId.ToString());
        if (user is null) return false;
        string token;
        try
        {
            token = Encoding.UTF8.GetString(Base64Url.DecodeFromChars(code));
        }
        catch (FormatException)
        {
            return false;
        }
        var wasConfirmed = user.EmailConfirmed;
        if (!(await users.ConfirmEmailAsync(user, token)).Succeeded) return false;
        if (!wasConfirmed) await audit.WriteAsync("User.EmailConfirmed", "User", user.Id, $"Correo de {user.UserName} confirmado", cancellationToken);
        return true;
    }

    public async Task ResendConfirmationAsync(string email, CancellationToken cancellationToken)
    {
        var user = await users.FindByEmailAsync(email.Trim());
        if (user is { EmailConfirmed: false, IsEnabled: true }) await SendConfirmationAsync(user, cancellationToken);
    }

    private async Task SendConfirmationAsync(AppUser user, CancellationToken cancellationToken)
    {
        var code = Base64Url.EncodeToString(Encoding.UTF8.GetBytes(await users.GenerateEmailConfirmationTokenAsync(user)));
        var link = $"{options.Value.FrontendUrl.TrimEnd('/')}/confirmar?usuario={user.Id}&codigo={code}";
        var name = WebUtility.HtmlEncode(user.DisplayName);
        await email.SendAsync(new EmailMessage(user.Email!, "Confirme su cuenta de Pañol",
            $"Hola, {user.DisplayName}.\n\nPara activar su cuenta de Pañol, abra este enlace:\n{link}\n\nEl enlace vence en 24 horas. Si no creó una cuenta, ignore este correo.",
            $"<p>Hola, {name}.</p><p>Para activar su cuenta de Pañol, confirme su correo:</p><p><a href=\"{WebUtility.HtmlEncode(link)}\">Confirmar mi correo</a></p><p>El enlace vence en 24 horas. Si no creó una cuenta, ignore este correo.</p>"),
            cancellationToken);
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
        if (!user.IsEnabled) return new LoginResult(null);
        return user.EmailConfirmed ? new LoginResult(await ToAuthenticatedAsync(user)) : new LoginResult(null, EmailNotConfirmed: true);
    }

    public async Task<AuthenticatedUser?> FindActiveAsync(Guid id, string? securityStamp)
    {
        var user = await users.FindByIdAsync(id.ToString());
        return user is { IsEnabled: true } && user.SecurityStamp == securityStamp ? await ToAuthenticatedAsync(user) : null;
    }

    private async Task<AuthenticatedUser> ToAuthenticatedAsync(AppUser user) => new(
        new UserResponse(user.Id, user.Email!, user.DisplayName, user.UserName!, (await users.GetRolesAsync(user)).Order().ToArray()),
        user.SecurityStamp!);
}
