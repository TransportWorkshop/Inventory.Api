using Microsoft.AspNetCore.Identity;

namespace Inventory.Entities;

public sealed class AppRole : IdentityRole<Guid>
{
    public const string Administrator = "Administrator";
    public const string User = "User";

    public string Description { get; set; } = string.Empty;
}
