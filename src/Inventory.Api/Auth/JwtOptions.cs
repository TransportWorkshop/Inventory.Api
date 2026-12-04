using System.ComponentModel.DataAnnotations;

namespace Inventory.Api.Auth;

public sealed class JwtOptions
{
    public const string SectionName = "Jwt";

    [Required]
    public string Key { get; init; } = string.Empty;

    [Required]
    public string Issuer { get; init; } = string.Empty;

    [Required]
    public string Audience { get; init; } = string.Empty;

    [Range(1, 120)]
    public int DurationMinutes { get; init; } = 30;
}
