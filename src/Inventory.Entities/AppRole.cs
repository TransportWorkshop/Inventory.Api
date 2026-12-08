using Microsoft.AspNetCore.Identity;

namespace Inventory.Entities;

public sealed class AppRole : IdentityRole<Guid>
{
    public const string Administrator = "Administrator";
    public const string Manager = "Manager";
    public const string StoreKeeper = "StoreKeeper";
    public const string WorkshopChief = "WorkshopChief";
    public const string Mechanic = "Mechanic";
    public const string User = "User";

    public string Description { get; set; } = string.Empty;
}
