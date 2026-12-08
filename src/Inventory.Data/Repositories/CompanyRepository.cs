using System.Linq.Expressions;
using Inventory.Entities;
using Inventory.Entities.Contracts;
using Microsoft.EntityFrameworkCore;

namespace Inventory.Data.Repositories;

public interface ICompanyRepository
{
    Task<IReadOnlyList<CompanyResponse>> ListAsync(CancellationToken cancellationToken);
    Task<IReadOnlyList<BranchResponse>> ListAccessibleBranchesAsync(Guid userId, bool allBranches, CancellationToken cancellationToken);
    Task<Company?> GetCompanyAsync(int id, CancellationToken cancellationToken);
    Task<Branch?> GetBranchAsync(int id, CancellationToken cancellationToken);
    Task<BranchResponse> FindBranchAsync(int id, CancellationToken cancellationToken);
    Task AddCompanyAsync(Company company, CancellationToken cancellationToken);
    Task AddBranchAsync(Branch branch, CancellationToken cancellationToken);
    Task SaveChangesAsync(CancellationToken cancellationToken);
}

public sealed class CompanyRepository(InventoryDbContext db) : ICompanyRepository
{
    private static readonly Expression<Func<Branch, BranchResponse>> ToBranch = branch =>
        new BranchResponse(branch.Id, branch.CompanyId, branch.Company.Name, branch.Name, branch.Address, branch.IsEnabled);

    public async Task<IReadOnlyList<CompanyResponse>> ListAsync(CancellationToken cancellationToken)
    {
        var companies = await db.Companies.AsNoTracking().OrderBy(company => company.Name).ToListAsync(cancellationToken);
        var branches = await db.Branches.AsNoTracking().OrderBy(branch => branch.Name).Select(ToBranch).ToListAsync(cancellationToken);
        return companies.Select(company => new CompanyResponse(company.Id, company.Name, company.IsEnabled,
            branches.Where(branch => branch.CompanyId == company.Id).ToArray())).ToArray();
    }

    public async Task<IReadOnlyList<BranchResponse>> ListAccessibleBranchesAsync(Guid userId, bool allBranches, CancellationToken cancellationToken)
    {
        var query = db.Branches.AsNoTracking().Where(branch => branch.IsEnabled && branch.Company.IsEnabled);
        if (!allBranches) query = query.Where(branch => db.UserBranches.Any(link => link.UserId == userId && link.BranchId == branch.Id));
        return await query.OrderBy(branch => branch.Company.Name).ThenBy(branch => branch.Name).Select(ToBranch).ToListAsync(cancellationToken);
    }

    public Task<Company?> GetCompanyAsync(int id, CancellationToken cancellationToken) =>
        db.Companies.SingleOrDefaultAsync(company => company.Id == id, cancellationToken);

    public Task<Branch?> GetBranchAsync(int id, CancellationToken cancellationToken) =>
        db.Branches.SingleOrDefaultAsync(branch => branch.Id == id, cancellationToken);

    public Task<BranchResponse> FindBranchAsync(int id, CancellationToken cancellationToken) =>
        db.Branches.AsNoTracking().Where(branch => branch.Id == id).Select(ToBranch).SingleAsync(cancellationToken);

    public async Task AddCompanyAsync(Company company, CancellationToken cancellationToken)
    {
        db.Companies.Add(company);
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task AddBranchAsync(Branch branch, CancellationToken cancellationToken)
    {
        db.Branches.Add(branch);
        await db.SaveChangesAsync(cancellationToken);
    }

    public Task SaveChangesAsync(CancellationToken cancellationToken) => db.SaveChangesAsync(cancellationToken);
}
