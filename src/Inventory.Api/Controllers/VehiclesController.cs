using System.ComponentModel.DataAnnotations;
using Inventory.Api.Auth;
using Inventory.Entities.Contracts;
using Inventory.Services.Fleet;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Inventory.Api.Controllers;

[Route("api/vehicles")]
[Authorize]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
public sealed class VehiclesController(IVehicleService vehicles) : ApiControllerBase
{
    [HttpGet]
    [ProducesResponseType<PageResponse<VehicleResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<PageResponse<VehicleResponse>>> List([FromQuery, StringLength(100)] string? search = null,
        [FromQuery] bool? isEnabled = null, [FromQuery, Range(1, int.MaxValue)] int? clientId = null, [FromQuery, Range(1, 100000)] int page = 1, [FromQuery, Range(1, 100)] int pageSize = 20,
        CancellationToken cancellationToken = default) =>
        Ok(await vehicles.ListAsync(search, isEnabled, clientId, page, pageSize, cancellationToken));

    [HttpGet("{id:int}")]
    [ProducesResponseType<VehicleResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<VehicleResponse>> Get(int id, CancellationToken cancellationToken) =>
        await vehicles.FindAsync(id, cancellationToken) is { } vehicle ? Ok(vehicle) : NotFoundProblem("Vehículo no encontrado");

    [HttpPost]
    [Authorize(Policy = AuthSetup.FleetPolicy)]
    [ProducesResponseType<VehicleResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<VehicleResponse>> Create(VehicleRequest request, CancellationToken cancellationToken)
    {
        var result = await vehicles.CreateAsync(request, cancellationToken);
        return result.Succeeded ? CreatedAtAction(nameof(Get), new { id = result.Value!.Id }, result.Value) : Failure(result);
    }

    [HttpPut("{id:int}")]
    [Authorize(Policy = AuthSetup.FleetPolicy)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Update(int id, VehicleRequest request, CancellationToken cancellationToken) =>
        FromResult(await vehicles.UpdateAsync(id, request, cancellationToken));
}
