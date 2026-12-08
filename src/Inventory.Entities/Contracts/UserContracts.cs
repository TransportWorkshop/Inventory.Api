using System.ComponentModel.DataAnnotations;

namespace Inventory.Entities.Contracts;

public class UserDetailsRequest : AccountRequest
{
    [Required(ErrorMessage = "Asigne al menos un rol.")]
    [MinLength(1, ErrorMessage = "Asigne al menos un rol.")]
    [MaxLength(6, ErrorMessage = "No se pueden asignar más de 6 roles.")]
    public string[] Roles { get; init; } = [];

    [MaxLength(100, ErrorMessage = "No se pueden asignar más de 100 locales.")]
    public int[] BranchIds { get; init; } = [];
}

public sealed class CreateUserRequest : UserDetailsRequest
{
    [Required(ErrorMessage = "La contraseña es obligatoria.")]
    [StringLength(256, MinimumLength = 12, ErrorMessage = "La contraseña debe tener entre 12 y 256 caracteres.")]
    public string Password { get; init; } = string.Empty;
}

public sealed class ChangePasswordRequest
{
    [Required(ErrorMessage = "La contraseña es obligatoria.")]
    [StringLength(256, MinimumLength = 12, ErrorMessage = "La contraseña debe tener entre 12 y 256 caracteres.")]
    public string Password { get; init; } = string.Empty;
}

public sealed record ManagedUserResponse(Guid Id, string Email, string DisplayName, string UserName, IReadOnlyList<string> Roles, bool IsEnabled,
    IReadOnlyList<int> BranchIds, string ApprovalStatus);

public sealed class CreateRoleRequest
{
    [Required(ErrorMessage = "El nombre del rol es obligatorio.")]
    [StringLength(50, ErrorMessage = "El nombre del rol no puede superar los 50 caracteres.")]
    [RegularExpression("^[A-Za-z0-9_-]+$", ErrorMessage = "El nombre del rol solo admite letras, números, guiones y guiones bajos.")]
    public string Name { get; init; } = string.Empty;

    [Required(ErrorMessage = "La descripción es obligatoria.")]
    [StringLength(200, ErrorMessage = "La descripción no puede superar los 200 caracteres.")]
    public string Description { get; init; } = string.Empty;
}

public sealed class UpdateRoleRequest
{
    [Required(ErrorMessage = "La descripción es obligatoria.")]
    [StringLength(200, ErrorMessage = "La descripción no puede superar los 200 caracteres.")]
    public string Description { get; init; } = string.Empty;
}

public sealed record RoleResponse(Guid Id, string Name, string Description);
