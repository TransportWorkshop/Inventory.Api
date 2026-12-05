using System.Security.Claims;
using System.Text;
using Inventory.Entities;
using Inventory.Entities.Contracts;
using Inventory.Services.Accounts;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace Inventory.Api.Auth;

public static class AuthSetup
{
    public const string AdministratorPolicy = "Administrator";
    private const string RoleClaim = "role";
    private const string NameClaim = "name";
    private const string UserNameClaim = "preferred_username";

    public static IServiceCollection AddInventoryAuthentication(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<JwtOptions>()
            .Bind(configuration.GetSection(JwtOptions.SectionName))
            .ValidateDataAnnotations()
            .Validate(options => Encoding.UTF8.GetByteCount(options.Key) >= 32, "Jwt:Key debe contener al menos 32 bytes y proceder de una fuente secreta.")
            .ValidateOnStart();
        services.AddSingleton<TokenService>();
        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer();
        services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
            .Configure<IOptions<JwtOptions>>((bearer, settings) =>
            {
                var jwt = settings.Value;
                bearer.MapInboundClaims = false;
                bearer.IncludeErrorDetails = false;
                bearer.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuerSigningKey = true,
                    IssuerSigningKey = TokenService.SigningKey(jwt.Key),
                    ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
                    ValidateIssuer = true,
                    ValidIssuer = jwt.Issuer,
                    ValidateAudience = true,
                    ValidAudience = jwt.Audience,
                    ValidateLifetime = true,
                    RequireExpirationTime = true,
                    RequireSignedTokens = true,
                    ClockSkew = TimeSpan.Zero,
                    NameClaimType = NameClaim,
                    RoleClaimType = RoleClaim
                };
                bearer.Events = new JwtBearerEvents { OnTokenValidated = ValidateCurrentUserAsync };
            });
        services.AddAuthorizationBuilder().AddPolicy(AdministratorPolicy, policy => policy.RequireRole(AppRole.Administrator));
        return services;
    }

    public static Guid GetUserId(this ClaimsPrincipal principal) => Guid.Parse(principal.FindFirstValue(JwtRegisteredClaimNames.Sub)!);

    public static UserResponse ToUserResponse(this ClaimsPrincipal principal) => new(
        principal.GetUserId(),
        principal.FindFirstValue(JwtRegisteredClaimNames.Email)!,
        principal.FindFirstValue(NameClaim)!,
        principal.FindFirstValue(UserNameClaim)!,
        principal.FindAll(RoleClaim).Select(claim => claim.Value).ToArray());

    private static async Task ValidateCurrentUserAsync(TokenValidatedContext context)
    {
        var principal = context.Principal;
        if (!Guid.TryParse(principal?.FindFirstValue(JwtRegisteredClaimNames.Sub), out var id))
        {
            context.Fail("Token inválido");
            return;
        }

        var auth = context.HttpContext.RequestServices.GetRequiredService<IAuthService>();
        var account = await auth.FindActiveAsync(id, principal.FindFirstValue(TokenService.StampClaim));
        if (account is null)
        {
            context.Fail("Usuario no disponible");
            return;
        }

        var user = account.User;
        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub, user.Id.ToString()),
            new(JwtRegisteredClaimNames.Email, user.Email),
            new(NameClaim, user.DisplayName),
            new(UserNameClaim, user.UserName)
        };
        claims.AddRange(user.Roles.Select(role => new Claim(RoleClaim, role)));
        context.Principal = new ClaimsPrincipal(new ClaimsIdentity(claims, JwtBearerDefaults.AuthenticationScheme, NameClaim, RoleClaim));
    }
}
