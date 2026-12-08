using System.ComponentModel.DataAnnotations;

namespace Inventory.Entities.Contracts;

public class AccountRequest
{
    [Required(ErrorMessage = "El nombre es obligatorio.")]
    [StringLength(100, ErrorMessage = "El nombre no puede superar los 100 caracteres.")]
    public string DisplayName { get; init; } = string.Empty;

    [Required(ErrorMessage = "El nombre de usuario es obligatorio.")]
    [StringLength(50, MinimumLength = 3, ErrorMessage = "El nombre de usuario debe tener entre 3 y 50 caracteres.")]
    [RegularExpression("^[A-Za-z0-9._-]+$", ErrorMessage = "El nombre de usuario solo admite letras, números, puntos, guiones y guiones bajos.")]
    public string UserName { get; init; } = string.Empty;

    [Required(ErrorMessage = "El correo es obligatorio.")]
    [EmailAddress(ErrorMessage = "El correo no tiene un formato válido.")]
    [StringLength(254, ErrorMessage = "El correo no puede superar los 254 caracteres.")]
    public string Email { get; init; } = string.Empty;
}

public sealed class RegisterRequest : AccountRequest
{
    [Required(ErrorMessage = "La contraseña es obligatoria.")]
    [StringLength(256, MinimumLength = 12, ErrorMessage = "La contraseña debe tener entre 12 y 256 caracteres.")]
    public string Password { get; init; } = string.Empty;
}

public sealed class LoginRequest
{
    [Required(ErrorMessage = "Indique su correo o nombre de usuario.")]
    [StringLength(254, ErrorMessage = "El identificador no puede superar los 254 caracteres.")]
    public string Identifier { get; init; } = string.Empty;

    [Required(ErrorMessage = "La contraseña es obligatoria.")]
    [StringLength(256, ErrorMessage = "La contraseña no puede superar los 256 caracteres.")]
    public string Password { get; init; } = string.Empty;
}

public sealed record UserResponse(Guid Id, string Email, string DisplayName, string UserName, IReadOnlyList<string> Roles);

public sealed record LoginResponse(string AccessToken, string TokenType, DateTimeOffset ExpiresAt, UserResponse User);

public sealed class ConfirmEmailRequest
{
    [Required(ErrorMessage = "Falta el usuario.")]
    public Guid? UserId { get; init; }

    [Required(ErrorMessage = "Falta el código de confirmación.")]
    [StringLength(2000, ErrorMessage = "El código de confirmación no es válido.")]
    public string Code { get; init; } = string.Empty;
}

public sealed class ResendConfirmationRequest
{
    [Required(ErrorMessage = "El correo es obligatorio.")]
    [EmailAddress(ErrorMessage = "El correo no tiene un formato válido.")]
    [StringLength(254, ErrorMessage = "El correo no puede superar los 254 caracteres.")]
    public string Email { get; init; } = string.Empty;
}
