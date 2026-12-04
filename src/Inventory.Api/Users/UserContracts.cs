using System.ComponentModel.DataAnnotations;
using Inventory.Api.Auth;

namespace Inventory.Api.Users;

public sealed class UserDetailsRequest : IValidatableObject
{
    [Required]
    [EmailAddress]
    [StringLength(254)]
    public string Email { get; init; } = string.Empty;

    [Required]
    [StringLength(100)]
    public string DisplayName { get; init; } = string.Empty;

    [Required]
    [StringLength(50, MinimumLength = 3)]
    [RegularExpression("^[A-Za-z0-9._-]+$")]
    public string UserName { get; init; } = string.Empty;

    [Required]
    [MinLength(1)]
    [MaxLength(5)]
    public string[] Roles { get; init; } = [];

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (Roles is null || Roles.Any(role => string.IsNullOrWhiteSpace(role) || role.Length > 50 || !role.All(character => char.IsAsciiLetterOrDigit(character) || character is '-' or '_'))
            || Roles.Distinct(StringComparer.OrdinalIgnoreCase).Count() != Roles.Length)
        {
            yield return new ValidationResult("Los roles deben ser únicos y contener solo letras ASCII, números, guiones o guiones bajos.", [nameof(Roles)]);
        }
    }
}

public sealed class CreateUserRequest
{
    [Required]
    public UserDetailsRequest Details { get; init; } = new();

    [Required]
    [StringLength(256, MinimumLength = 12)]
    public string Password { get; init; } = string.Empty;
}

public sealed class ChangePasswordRequest
{
    [Required]
    [StringLength(256, MinimumLength = 12)]
    public string Password { get; init; } = string.Empty;
}

public sealed class ChangeStatusRequest
{
    [Required]
    public bool? IsEnabled { get; init; }
}

public sealed record ManagedUserResponse(string Id, string Email, string DisplayName, string[] Roles, bool IsEnabled, string? UserName = null)
{
    public static ManagedUserResponse FromUser(User user) => new(user.Id, user.Email, user.DisplayName, user.Roles, user.IsEnabled, user.UserName);
}

public sealed record UserPageResponse(IReadOnlyList<ManagedUserResponse> Items, int Page, int PageSize, long Total);
