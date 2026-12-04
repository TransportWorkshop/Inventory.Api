using System.ComponentModel.DataAnnotations;

namespace Inventory.Api.Auth;

public sealed class BootstrapAdminOptions
{
    [Required]
    [EmailAddress]
    [StringLength(254)]
    public string Email { get; init; } = string.Empty;

    [Required]
    [StringLength(256, MinimumLength = 12)]
    public string Password { get; init; } = string.Empty;

    [Required]
    [StringLength(100)]
    public string DisplayName { get; init; } = string.Empty;

    [Required]
    [StringLength(50, MinimumLength = 3)]
    [RegularExpression("^[A-Za-z0-9._-]+$")]
    public string UserName { get; init; } = string.Empty;
}
