using System.ComponentModel.DataAnnotations;
using Inventory.Data;
using Inventory.Entities;
using Inventory.Entities.Contracts;
using Microsoft.EntityFrameworkCore;

namespace Inventory.Services.Accounts;

public sealed class BootstrapAdminOptions
{
    public const string SectionName = "BootstrapAdmin";

    [Required, StringLength(100)]
    public string DisplayName { get; init; } = string.Empty;

    [Required, StringLength(50, MinimumLength = 3), RegularExpression("^[A-Za-z0-9._-]+$")]
    public string UserName { get; init; } = string.Empty;

    [Required, EmailAddress, StringLength(254)]
    public string Email { get; init; } = string.Empty;

    [Required, StringLength(256, MinimumLength = 12)]
    public string Password { get; init; } = string.Empty;
}

public enum AdminInitializationResult
{
    Created,
    AdministratorExists,
    AccountConflict,
    Rejected
}

public sealed class AdminInitializer(InventoryDbContext db, IUserService accounts)
{
    public async Task<AdminInitializationResult> InitializeAsync(BootstrapAdminOptions options, CancellationToken cancellationToken)
    {
        var hasAdministrator = await db.UserRoles.AnyAsync(link =>
            db.Roles.Any(role => role.Id == link.RoleId && role.NormalizedName == "ADMINISTRATOR"), cancellationToken);
        if (hasAdministrator) return AdminInitializationResult.AdministratorExists;

        var created = await accounts.CreateAsync(new CreateUserRequest
        {
            DisplayName = options.DisplayName,
            UserName = options.UserName,
            Email = options.Email,
            Password = options.Password,
            Roles = [AppRole.Administrator]
        }, cancellationToken);
        return created.Status switch
        {
            ResultStatus.Success => AdminInitializationResult.Created,
            ResultStatus.Conflict => AdminInitializationResult.AccountConflict,
            _ => AdminInitializationResult.Rejected
        };
    }
}
