using System.ComponentModel.DataAnnotations;
using Inventory.Api.Auth;
using Inventory.Entities.Contracts;
using Inventory.Services.Catalog;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Inventory.Api.Controllers;

[Route("api/categories")]
[Authorize]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
public sealed class CategoriesController(ICategoryService categories) : ApiControllerBase
{
    [HttpGet]
    [ProducesResponseType<PageResponse<CategoryResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<PageResponse<CategoryResponse>>> List([FromQuery, StringLength(100)] string? search = null,
        [FromQuery] bool? isEnabled = null, [FromQuery, Range(1, 100000)] int page = 1, [FromQuery, Range(1, 100)] int pageSize = 20,
        CancellationToken cancellationToken = default) =>
        Ok(await categories.ListAsync(search, isEnabled, page, pageSize, cancellationToken));

    [HttpGet("{id:int}")]
    [ProducesResponseType<CategoryResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<CategoryResponse>> Get(int id, CancellationToken cancellationToken) =>
        await categories.FindAsync(id, cancellationToken) is { } category ? Ok(category) : NotFoundProblem("Categoría no encontrada");

    [HttpPost]
    [Authorize(Policy = AuthSetup.AdministratorPolicy)]
    [ProducesResponseType<CategoryResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<CategoryResponse>> Create(CategoryRequest request, CancellationToken cancellationToken)
    {
        var result = await categories.CreateAsync(request, cancellationToken);
        return result.Succeeded ? CreatedAtAction(nameof(Get), new { id = result.Value!.Id }, result.Value) : Failure(result);
    }

    [HttpPut("{id:int}")]
    [Authorize(Policy = AuthSetup.AdministratorPolicy)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Update(int id, CategoryRequest request, CancellationToken cancellationToken) =>
        FromResult(await categories.UpdateAsync(id, request, cancellationToken));

    [HttpPut("{id:int}/status")]
    [Authorize(Policy = AuthSetup.AdministratorPolicy)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> SetStatus(int id, StatusRequest request, CancellationToken cancellationToken) =>
        FromResult(await categories.SetEnabledAsync(id, request.IsEnabled!.Value, cancellationToken));
}
