using Inventory.Api.Auth;
using Inventory.Entities.Contracts;
using Inventory.Services.Organization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Inventory.Api.Controllers;

[Route("api")]
[Authorize]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
public sealed class CompaniesController(ICompanyService companies) : ApiControllerBase
{
    [HttpGet("branches/mine")]
    [ProducesResponseType<MyBranchesResponse>(StatusCodes.Status200OK)]
    public ActionResult<MyBranchesResponse> MyBranches() => Ok(HttpContext.GetBranches());

    [HttpGet("companies")]
    [Authorize(Policy = AuthSetup.ManagementPolicy)]
    [ProducesResponseType<IReadOnlyList<CompanyResponse>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<CompanyResponse>>> List(CancellationToken cancellationToken) =>
        Ok(await companies.ListAsync(cancellationToken));

    [HttpPost("companies")]
    [Authorize(Policy = AuthSetup.AdministratorPolicy)]
    [ProducesResponseType<CompanyResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<CompanyResponse>> CreateCompany(CompanyRequest request, CancellationToken cancellationToken)
    {
        var result = await companies.CreateCompanyAsync(request, cancellationToken);
        return result.Succeeded ? StatusCode(StatusCodes.Status201Created, result.Value) : Failure(result);
    }

    [HttpPut("companies/{id:int}")]
    [Authorize(Policy = AuthSetup.AdministratorPolicy)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> UpdateCompany(int id, CompanyRequest request, CancellationToken cancellationToken) =>
        FromResult(await companies.UpdateCompanyAsync(id, request, cancellationToken));

    [HttpPost("companies/{id:int}/branches")]
    [Authorize(Policy = AuthSetup.AdministratorPolicy)]
    [ProducesResponseType<BranchResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<BranchResponse>> CreateBranch(int id, BranchRequest request, CancellationToken cancellationToken)
    {
        var result = await companies.CreateBranchAsync(id, request, cancellationToken);
        return result.Succeeded ? StatusCode(StatusCodes.Status201Created, result.Value) : Failure(result);
    }

    [HttpPut("branches/{id:int}")]
    [Authorize(Policy = AuthSetup.AdministratorPolicy)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> UpdateBranch(int id, BranchRequest request, CancellationToken cancellationToken) =>
        FromResult(await companies.UpdateBranchAsync(id, request, cancellationToken));
}
