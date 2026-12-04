using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using MongoDB.Bson;

namespace Inventory.Api.Auth;

public static class AuthConfiguration
{
    public static IServiceCollection AddInventoryAuth(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<JwtOptions>()
            .Bind(configuration.GetSection(JwtOptions.SectionName))
            .ValidateDataAnnotations()
            .Validate(options => !string.IsNullOrWhiteSpace(options.Key) && Encoding.UTF8.GetByteCount(options.Key) >= 32,
                "Jwt:Key debe contener al menos 32 bytes y proceder de una fuente secreta.")
            .ValidateOnStart();
        services.AddOptions<BootstrapAdminOptions>()
            .Bind(configuration.GetSection("BootstrapAdmin"))
            .ValidateDataAnnotations();
        services.AddSingleton<IUserStore, MongoUserStore>();
        services.AddSingleton<IPasswordHasher<User>, PasswordHasher<User>>();
        services.AddScoped<AuthService>();
        services.AddScoped<AdminInitializer>();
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
                    IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwt.Key)),
                    ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
                    ValidateIssuer = true,
                    ValidIssuer = jwt.Issuer,
                    ValidateAudience = true,
                    ValidAudience = jwt.Audience,
                    ValidateLifetime = true,
                    RequireExpirationTime = true,
                    RequireSignedTokens = true,
                    ClockSkew = TimeSpan.Zero,
                    NameClaimType = "name",
                    RoleClaimType = "role"
                };
                bearer.Events = new JwtBearerEvents
                {
                    OnTokenValidated = async context =>
                    {
                        var id = context.Principal?.FindFirst(JwtRegisteredClaimNames.Sub)?.Value;
                        if (!ObjectId.TryParse(id, out _))
                        {
                            context.Fail("Token inválido");
                            return;
                        }

                        var users = context.HttpContext.RequestServices.GetRequiredService<IUserStore>();
                        var user = await users.FindByIdAsync(id!, context.HttpContext.RequestAborted);
                        if (user is null || !user.IsEnabled)
                        {
                            context.Fail("Usuario no disponible");
                            return;
                        }

                        var roles = await users.ListRolesAsync(context.HttpContext.RequestAborted);
                        user.Roles = user.Roles.Where(name => roles.Any(role => role.Name == name)).ToArray();
                        context.Principal = new ClaimsPrincipal(AuthService.CreateIdentity(user));
                    }
                };
            });
        services.AddAuthorizationBuilder().AddPolicy("Administrator", policy => policy.RequireRole("Administrator"));
        return services;
    }
}
