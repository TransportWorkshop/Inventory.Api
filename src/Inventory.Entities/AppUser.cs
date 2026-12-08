using Microsoft.AspNetCore.Identity;

namespace Inventory.Entities;

public sealed class AppUser : IdentityUser<Guid>
{
    public string DisplayName { get; set; } = string.Empty;
    public bool IsEnabled { get; set; } = true;
    public string ApprovalStatus { get; set; } = "Approved";
}
