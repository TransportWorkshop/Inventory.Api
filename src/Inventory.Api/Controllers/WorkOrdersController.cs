using System.ComponentModel.DataAnnotations;
using Inventory.Api.Auth;
using Inventory.Entities;
using Inventory.Entities.Contracts;
using Inventory.Services.Fleet;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Inventory.Api.Controllers;

[Route("api/work-orders")]
[Authorize]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
public sealed class WorkOrdersController(IWorkOrderService orders) : ApiControllerBase
{
    [HttpGet]
    [ProducesResponseType<PageResponse<WorkOrderResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<PageResponse<WorkOrderResponse>>> List([FromQuery, Range(1, int.MaxValue)] int? vehicleId = null,
        [FromQuery, Range(1, int.MaxValue)] int? clientId = null, [FromQuery] WorkOrderStatus? status = null, [FromQuery, Range(1, 100000)] int page = 1, [FromQuery, Range(1, 100)] int pageSize = 20,
        CancellationToken cancellationToken = default) =>
        Ok(await orders.ListAsync(vehicleId, clientId, status, page, pageSize, cancellationToken));

    [HttpGet("{id:int}")]
    [ProducesResponseType<WorkOrderResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<WorkOrderResponse>> Get(int id, CancellationToken cancellationToken) =>
        await orders.FindAsync(id, cancellationToken) is { } order ? Ok(order) : NotFoundProblem("Orden de trabajo no encontrada");

    [HttpPost]
    [Authorize(Policy = AuthSetup.FleetPolicy)]
    [ProducesResponseType<WorkOrderResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<WorkOrderResponse>> Create(CreateWorkOrderRequest request, CancellationToken cancellationToken)
    {
        var result = await orders.CreateAsync(request, User.GetUserId(), cancellationToken);
        return result.Succeeded ? CreatedAtAction(nameof(Get), new { id = result.Value!.Id }, result.Value) : Failure(result);
    }

    [HttpPut("{id:int}")]
    [Authorize(Policy = AuthSetup.FleetPolicy)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Update(int id, UpdateWorkOrderRequest request, CancellationToken cancellationToken) =>
        FromResult(await orders.UpdateAsync(id, request, cancellationToken));

    [HttpPut("{id:int}/status")]
    [Authorize(Policy = AuthSetup.WorkProgressPolicy)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> ChangeStatus(int id, ChangeWorkOrderStatusRequest request, CancellationToken cancellationToken)
    {
        if (request.Status is not (WorkOrderStatus.InProgress or WorkOrderStatus.Closed) && !User.IsInAnyRole(AuthSetup.FleetRoles)) return Forbid();
        return FromResult(await orders.ChangeStatusAsync(id, request.Status!.Value, User.GetUserId(), cancellationToken));
    }
}
