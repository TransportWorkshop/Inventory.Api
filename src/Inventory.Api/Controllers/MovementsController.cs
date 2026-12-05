using System.ComponentModel.DataAnnotations;
using Inventory.Api.Auth;
using Inventory.Entities;
using Inventory.Entities.Contracts;
using Inventory.Services.Stock;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Inventory.Api.Controllers;

[Route("api/movements")]
[Authorize]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
public sealed class MovementsController(IStockService stock) : ApiControllerBase
{
    [HttpGet]
    [ProducesResponseType<PageResponse<MovementResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<PageResponse<MovementResponse>>> List([FromQuery, Range(1, int.MaxValue)] int? partId = null,
        [FromQuery] MovementType? type = null, [FromQuery, Range(1, int.MaxValue)] int? workOrderId = null,
        [FromQuery, Range(1, 100000)] int page = 1, [FromQuery, Range(1, 100)] int pageSize = 20, CancellationToken cancellationToken = default) =>
        Ok(await stock.HistoryAsync(partId, type, workOrderId, page, pageSize, cancellationToken));

    [HttpPost("{id:int}/reversal")]
    [Authorize(Policy = AuthSetup.AdministratorPolicy)]
    [ProducesResponseType<MovementResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<MovementResponse>> Reverse(int id, ReversalRequest request, CancellationToken cancellationToken)
    {
        var result = await stock.ReverseAsync(id, request.Reason, User.GetUserId(), cancellationToken);
        return result.Succeeded ? StatusCode(StatusCodes.Status201Created, result.Value) : Failure(result);
    }
}
