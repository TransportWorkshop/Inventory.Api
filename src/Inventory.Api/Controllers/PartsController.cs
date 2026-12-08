using System.ComponentModel.DataAnnotations;
using Inventory.Api.Auth;
using Inventory.Entities;
using Inventory.Entities.Contracts;
using Inventory.Services.Catalog;
using Inventory.Services.Fleet;
using Inventory.Services.Stock;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Inventory.Api.Controllers;

[Route("api/parts")]
[Authorize]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
public sealed class PartsController(IPartService parts, IStockService stock, IWorkOrderService orders) : ApiControllerBase
{
    [HttpGet]
    [ProducesResponseType<PageResponse<PartResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<PageResponse<PartResponse>>> List([FromQuery, StringLength(100)] string? search = null,
        [FromQuery, Range(1, int.MaxValue)] int? categoryId = null, [FromQuery] bool? isEnabled = null, [FromQuery] bool lowStock = false,
        [FromQuery, Range(1, 100000)] int page = 1, [FromQuery, Range(1, 100)] int pageSize = 20, CancellationToken cancellationToken = default) =>
        Ok(await parts.ListAsync(search, categoryId, isEnabled, lowStock, page, pageSize, cancellationToken));

    [HttpGet("{id:int}")]
    [ProducesResponseType<PartResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<PartResponse>> Get(int id, CancellationToken cancellationToken) =>
        await parts.FindAsync(id, cancellationToken) is { } part ? Ok(part) : NotFoundProblem("Repuesto no encontrado");

    [HttpPost]
    [Authorize(Policy = AuthSetup.CatalogPolicy)]
    [ProducesResponseType<PartResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<PartResponse>> Create(PartRequest request, CancellationToken cancellationToken)
    {
        var result = await parts.CreateAsync(request, cancellationToken);
        return result.Succeeded ? CreatedAtAction(nameof(Get), new { id = result.Value!.Id }, result.Value) : Failure(result);
    }

    [HttpPut("{id:int}")]
    [Authorize(Policy = AuthSetup.CatalogPolicy)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Update(int id, PartRequest request, CancellationToken cancellationToken) =>
        FromResult(await parts.UpdateAsync(id, request, cancellationToken));

    [HttpDelete("{id:int}")]
    [Authorize(Policy = AuthSetup.CatalogPolicy)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Delete(int id, CancellationToken cancellationToken) =>
        FromResult(await parts.DeleteAsync(id, cancellationToken));

    [HttpPost("{id:int}/movements")]
    [Authorize(Policy = AuthSetup.StockExitPolicy)]
    [ProducesResponseType<MovementResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<MovementResponse>> RegisterMovement(int id, MovementRequest request, CancellationToken cancellationToken)
    {
        if (request.Type != MovementType.Exit && !User.IsInAnyRole(AuthSetup.CatalogRoles)) return Forbid();
        if (!User.IsInAnyRole(AuthSetup.AnyOrderExitRoles) && request.WorkOrderId is { } orderId
            && await orders.FindAsync(orderId, cancellationToken) is { } order && order.StartedById != User.GetUserId())
        {
            return Problem(title: "Solo puede registrar salidas en órdenes que usted inició", statusCode: StatusCodes.Status403Forbidden);
        }
        var result = await stock.RegisterAsync(id, request, User.GetUserId(), cancellationToken);
        return result.Succeeded ? StatusCode(StatusCodes.Status201Created, result.Value) : Failure(result);
    }
}
