using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace Inventory.Api.Auth;

public sealed class AuthService(IUserStore users, IPasswordHasher<User> passwordHasher, IOptions<JwtOptions> options)
{
    private static readonly User _dummyUser = new();
    private static readonly string _dummyHash = new PasswordHasher<User>().HashPassword(_dummyUser, Guid.NewGuid().ToString());

    public async Task<UserResponse?> RegisterAsync(RegisterRequest request, CancellationToken cancellationToken)
    {
        var user = new User
        {
            Email = request.Email.Trim(),
            NormalizedEmail = User.NormalizeEmail(request.Email),
            UserName = request.UserName,
            NormalizedUserName = User.NormalizeEmail(request.UserName),
            DisplayName = request.DisplayName.Trim(),
            Roles = ["User"]
        };
        user.PasswordHash = passwordHasher.HashPassword(user, request.Password);
        return await users.CreateAsync(user, cancellationToken) ? UserResponse.FromUser(user) : null;
    }

    public async Task<LoginResponse?> LoginAsync(LoginRequest request, CancellationToken cancellationToken)
    {
        var identifier = (request.Identifier ?? request.Email)!.Trim();
        var user = identifier.Contains('@')
            ? await users.FindByEmailAsync(User.NormalizeEmail(identifier), cancellationToken)
            : await users.FindByUserNameAsync(User.NormalizeEmail(identifier), cancellationToken);
        var result = passwordHasher.VerifyHashedPassword(user ?? _dummyUser, user?.PasswordHash ?? _dummyHash, request.Password);

        if (user is null || !user.IsEnabled || result == PasswordVerificationResult.Failed)
        {
            return null;
        }

        if (result == PasswordVerificationResult.SuccessRehashNeeded)
        {
            await users.UpdatePasswordHashAsync(user.Id, user.PasswordHash,
                passwordHasher.HashPassword(user, request.Password), cancellationToken);
        }

        var roles = await users.ListRolesAsync(cancellationToken);
        user.Roles = user.Roles.Where(name => roles.Any(role => role.Name == name)).ToArray();
        var jwt = options.Value;
        var now = DateTimeOffset.UtcNow;
        var expiresAt = DateTimeOffset.FromUnixTimeSeconds(now.AddMinutes(jwt.DurationMinutes).ToUnixTimeSeconds());
        var token = new JwtSecurityToken(jwt.Issuer, jwt.Audience, [new Claim(JwtRegisteredClaimNames.Sub, user.Id)],
            now.UtcDateTime, expiresAt.UtcDateTime,
            new SigningCredentials(new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwt.Key)), SecurityAlgorithms.HmacSha256));

        return new LoginResponse(new JwtSecurityTokenHandler().WriteToken(token), "Bearer", expiresAt, UserResponse.FromUser(user));
    }

    public static ClaimsIdentity CreateIdentity(User user)
    {
        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub, user.Id),
            new(JwtRegisteredClaimNames.Email, user.Email),
            new("name", user.DisplayName)
        };
        if (user.UserName is not null)
        {
            claims.Add(new Claim("userName", user.UserName));
        }
        claims.AddRange(user.Roles.Select(role => new Claim("role", role)));
        return new ClaimsIdentity(claims, "Bearer", "name", "role");
    }
}
