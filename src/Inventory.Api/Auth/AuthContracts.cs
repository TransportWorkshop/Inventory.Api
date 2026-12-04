using System.ComponentModel.DataAnnotations;

namespace Inventory.Api.Auth;

public sealed class LoginRequest : IValidatableObject
{
    [StringLength(254)]
    public string? Identifier { get; init; }

    [StringLength(254)]
    public string? Email { get; init; }

    [Required(ErrorMessage = "La contraseña es obligatoria.")]
    [StringLength(256, ErrorMessage = "La contraseña no puede superar los 256 caracteres.")]
    public string Password { get; init; } = string.Empty;

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (string.IsNullOrWhiteSpace(Identifier) == string.IsNullOrWhiteSpace(Email))
        {
            yield return new ValidationResult("Indique un único correo o nombre de usuario.", [nameof(Identifier)]);
        }
    }
}

public sealed record UserResponse(string Id, string Email, string DisplayName, string[] Roles, string? UserName = null)
{
    public static UserResponse FromUser(User user) => new(user.Id, user.Email, user.DisplayName, user.Roles, user.UserName);
}

public sealed record LoginResponse(string AccessToken, string TokenType, DateTimeOffset ExpiresAt, UserResponse User);
