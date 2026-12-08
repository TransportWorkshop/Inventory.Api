using Inventory.Entities;
using Inventory.Entities.Contracts;
using Microsoft.EntityFrameworkCore;

namespace Inventory.Data.Repositories;

public interface IAccountRepository
{
    Task<PageResponse<ManagedUserResponse>> ListUsersAsync(int page, int pageSize, CancellationToken cancellationToken);
    Task<string[]> FindRoleNamesAsync(IReadOnlyCollection<string> normalizedNames, CancellationToken cancellationToken);
    Task<bool> AnyAdministratorAsync(CancellationToken cancellationToken);
    Task<int> CountEnabledAdministratorsAsync(CancellationToken cancellationToken);
    Task LockAdministratorsAsync(CancellationToken cancellationToken);
    Task<IReadOnlyList<RoleResponse>> ListRolesAsync(CancellationToken cancellationToken);
    Task<RoleResponse?> FindRoleAsync(Guid id, CancellationToken cancellationToken);
    Task<int> UpdateRoleDescriptionAsync(Guid id, string description, CancellationToken cancellationToken);
    Task<int[]> FindUserBranchIdsAsync(Guid userId, CancellationToken cancellationToken);
    Task<int> CountBranchesAsync(IReadOnlyCollection<int> ids, CancellationToken cancellationToken);
    Task SetUserBranchesAsync(Guid userId, IReadOnlyCollection<int> branchIds, CancellationToken cancellationToken);
}

public sealed class AccountRepository(InventoryDbContext db) : IAccountRepository
{
    private static readonly string AdministratorRole = AppRole.Administrator.ToUpperInvariant();

    public async Task<PageResponse<ManagedUserResponse>> ListUsersAsync(int page, int pageSize, CancellationToken cancellationToken)
    {
        var accounts = await db.Users.AsNoTracking().OrderBy(user => user.NormalizedUserName)
            .Select(user => new
            {
                user.Id,
                user.Email,
                user.DisplayName,
                user.UserName,
                user.IsEnabled,
                user.ApprovalStatus,
                Roles = db.UserRoles.Where(link => link.UserId == user.Id)
                    .Join(db.Roles, link => link.RoleId, role => role.Id, (_, role) => role.Name!).ToList(),
                Branches = db.UserBranches.Where(link => link.UserId == user.Id).Select(link => link.BranchId).ToList()
            })
            .ToPageAsync(page, pageSize, cancellationToken);
        return new PageResponse<ManagedUserResponse>(
            accounts.Items.Select(user => new ManagedUserResponse(user.Id, user.Email!, user.DisplayName, user.UserName!, user.Roles.Order().ToArray(), user.IsEnabled, user.Branches.Order().ToArray(), user.ApprovalStatus)).ToArray(),
            accounts.Page, accounts.PageSize, accounts.Total);
    }

    public Task<string[]> FindRoleNamesAsync(IReadOnlyCollection<string> normalizedNames, CancellationToken cancellationToken) =>
        db.Roles.AsNoTracking().Where(role => normalizedNames.Contains(role.NormalizedName!)).Select(role => role.Name!).ToArrayAsync(cancellationToken);

    public Task<bool> AnyAdministratorAsync(CancellationToken cancellationToken) =>
        db.UserRoles.AnyAsync(link => db.Roles.Any(role => role.Id == link.RoleId && role.NormalizedName == AdministratorRole), cancellationToken);

    public Task<int> CountEnabledAdministratorsAsync(CancellationToken cancellationToken) =>
        db.Users.CountAsync(user => user.IsEnabled && db.UserRoles.Any(link => link.UserId == user.Id
            && db.Roles.Any(role => role.Id == link.RoleId && role.NormalizedName == AdministratorRole)), cancellationToken);

    public Task LockAdministratorsAsync(CancellationToken cancellationToken) =>
        db.Database.ExecuteSqlRawAsync(
            "DECLARE @result int; EXEC @result = sp_getapplock @Resource = N'AdministratorAccounts', @LockMode = N'Exclusive', @LockOwner = N'Transaction', @LockTimeout = 10000; IF @result < 0 THROW 50001, N'Administrator lock timeout', 1;",
            cancellationToken);

    public async Task<IReadOnlyList<RoleResponse>> ListRolesAsync(CancellationToken cancellationToken) =>
        await db.Roles.AsNoTracking().OrderBy(role => role.NormalizedName)
            .Select(role => new RoleResponse(role.Id, role.Name!, role.Description)).ToListAsync(cancellationToken);

    public Task<RoleResponse?> FindRoleAsync(Guid id, CancellationToken cancellationToken) =>
        db.Roles.AsNoTracking().Where(role => role.Id == id)
            .Select(role => new RoleResponse(role.Id, role.Name!, role.Description)).SingleOrDefaultAsync(cancellationToken);

    public Task<int> UpdateRoleDescriptionAsync(Guid id, string description, CancellationToken cancellationToken) =>
        db.Roles.Where(role => role.Id == id)
            .ExecuteUpdateAsync(setters => setters.SetProperty(role => role.Description, description), cancellationToken);

    public Task<int[]> FindUserBranchIdsAsync(Guid userId, CancellationToken cancellationToken) =>
        db.UserBranches.Where(link => link.UserId == userId).Select(link => link.BranchId).Order().ToArrayAsync(cancellationToken);

    public Task<int> CountBranchesAsync(IReadOnlyCollection<int> ids, CancellationToken cancellationToken) =>
        db.Branches.CountAsync(branch => ids.Contains(branch.Id), cancellationToken);

    public async Task SetUserBranchesAsync(Guid userId, IReadOnlyCollection<int> branchIds, CancellationToken cancellationToken)
    {
        await db.UserBranches.Where(link => link.UserId == userId && !branchIds.Contains(link.BranchId)).ExecuteDeleteAsync(cancellationToken);
        var current = await db.UserBranches.Where(link => link.UserId == userId).Select(link => link.BranchId).ToListAsync(cancellationToken);
        db.UserBranches.AddRange(branchIds.Except(current).Select(branchId => new UserBranch { UserId = userId, BranchId = branchId }));
        await db.SaveChangesAsync(cancellationToken);
    }
}
