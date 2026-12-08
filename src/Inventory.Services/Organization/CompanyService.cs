using Inventory.Data.Repositories;
using Inventory.Entities;
using Inventory.Entities.Contracts;
using Microsoft.EntityFrameworkCore;

namespace Inventory.Services.Organization;

public interface ICompanyService
{
    Task<IReadOnlyList<CompanyResponse>> ListAsync(CancellationToken cancellationToken);
    Task<MyBranchesResponse> ResolveAsync(Guid userId, bool allBranches, int? requestedBranchId, CancellationToken cancellationToken);
    Task<Result<CompanyResponse>> CreateCompanyAsync(CompanyRequest request, CancellationToken cancellationToken);
    Task<Result> UpdateCompanyAsync(int id, CompanyRequest request, CancellationToken cancellationToken);
    Task<Result<BranchResponse>> CreateBranchAsync(int companyId, BranchRequest request, CancellationToken cancellationToken);
    Task<Result> UpdateBranchAsync(int id, BranchRequest request, CancellationToken cancellationToken);
}

public sealed class CompanyService(ICompanyRepository companies, AuditLog audit) : ICompanyService
{
    private const string DuplicateCompany = "Ya existe una empresa con ese nombre";
    private const string DuplicateBranch = "La empresa ya tiene un local con ese nombre";

    public Task<IReadOnlyList<CompanyResponse>> ListAsync(CancellationToken cancellationToken) => companies.ListAsync(cancellationToken);

    public async Task<MyBranchesResponse> ResolveAsync(Guid userId, bool allBranches, int? requestedBranchId, CancellationToken cancellationToken)
    {
        var branches = await companies.ListAccessibleBranchesAsync(userId, allBranches, cancellationToken);
        var active = branches.FirstOrDefault(branch => branch.Id == requestedBranchId) ?? branches.FirstOrDefault();
        return new MyBranchesResponse(active?.Id, branches);
    }

    public async Task<Result<CompanyResponse>> CreateCompanyAsync(CompanyRequest request, CancellationToken cancellationToken)
    {
        var company = new Company { Name = request.Name.Trim(), IsEnabled = request.IsEnabled!.Value };
        if (await SaveAsync(() => companies.AddCompanyAsync(company, cancellationToken)) is false)
        {
            return Result<CompanyResponse>.Fail(Result.Conflict(DuplicateCompany));
        }
        await audit.WriteAsync("Company.Created", "Company", company.Id, $"Empresa {company.Name}", cancellationToken);
        return new CompanyResponse(company.Id, company.Name, company.IsEnabled, []);
    }

    public async Task<Result> UpdateCompanyAsync(int id, CompanyRequest request, CancellationToken cancellationToken)
    {
        var company = await companies.GetCompanyAsync(id, cancellationToken);
        if (company is null) return Result.NotFound("Empresa no encontrada");
        company.Name = request.Name.Trim();
        company.IsEnabled = request.IsEnabled!.Value;
        if (await SaveAsync(() => companies.SaveChangesAsync(cancellationToken)) is false) return Result.Conflict(DuplicateCompany);
        await audit.WriteAsync("Company.Updated", "Company", id, $"Empresa {company.Name}, {(company.IsEnabled ? "habilitada" : "deshabilitada")}", cancellationToken);
        return Result.Ok();
    }

    public async Task<Result<BranchResponse>> CreateBranchAsync(int companyId, BranchRequest request, CancellationToken cancellationToken)
    {
        if (await companies.GetCompanyAsync(companyId, cancellationToken) is null) return Result<BranchResponse>.Fail(Result.NotFound("Empresa no encontrada"));
        var branch = new Branch { CompanyId = companyId };
        Apply(branch, request);
        if (await SaveAsync(() => companies.AddBranchAsync(branch, cancellationToken)) is false)
        {
            return Result<BranchResponse>.Fail(Result.Conflict(DuplicateBranch));
        }
        await audit.WriteAsync("Branch.Created", "Branch", branch.Id, $"Local {branch.Name}", cancellationToken);
        return await companies.FindBranchAsync(branch.Id, cancellationToken);
    }

    public async Task<Result> UpdateBranchAsync(int id, BranchRequest request, CancellationToken cancellationToken)
    {
        var branch = await companies.GetBranchAsync(id, cancellationToken);
        if (branch is null) return Result.NotFound("Local no encontrado");
        Apply(branch, request);
        if (await SaveAsync(() => companies.SaveChangesAsync(cancellationToken)) is false) return Result.Conflict(DuplicateBranch);
        await audit.WriteAsync("Branch.Updated", "Branch", id, $"Local {branch.Name}, {(branch.IsEnabled ? "habilitado" : "deshabilitado")}", cancellationToken);
        return Result.Ok();
    }

    private static void Apply(Branch branch, BranchRequest request)
    {
        branch.Name = request.Name.Trim();
        branch.Address = request.Address?.Trim() ?? string.Empty;
        branch.IsEnabled = request.IsEnabled!.Value;
    }

    private static async Task<bool> SaveAsync(Func<Task> save)
    {
        try
        {
            await save();
            return true;
        }
        catch (DbUpdateException exception) when (exception.IsUniqueViolation())
        {
            return false;
        }
    }
}
