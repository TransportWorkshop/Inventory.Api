using System.ComponentModel.DataAnnotations;
using Inventory.Api.Auth;
using Inventory.Entities.Contracts;
using Inventory.Services.Organization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Inventory.Api.Controllers;

[Route("api/clients")]
[Authorize]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
public sealed class ClientsController(IClientService clients) : ApiControllerBase
{
    [HttpGet]
    [ProducesResponseType<PageResponse<ClientResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<PageResponse<ClientResponse>>> List([FromQuery, StringLength(100)] string? search = null,
        [FromQuery] bool? isEnabled = null, [FromQuery, Range(1, 100000)] int page = 1, [FromQuery, Range(1, 100)] int pageSize = 20,
        CancellationToken cancellationToken = default) =>
        Ok(await clients.ListAsync(search, isEnabled, page, pageSize, cancellationToken));

    [HttpGet("{id:int}")]
    [ProducesResponseType<ClientResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ClientResponse>> Get(int id, CancellationToken cancellationToken) =>
        await clients.FindAsync(id, cancellationToken) is { } client ? Ok(client) : NotFoundProblem("Cliente no encontrado");

    [HttpPost]
    [Authorize(Policy = AuthSetup.FleetPolicy)]
    [ProducesResponseType<ClientResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<ClientResponse>> Create(ClientRequest request, CancellationToken cancellationToken)
    {
        var result = await clients.CreateAsync(request, cancellationToken);
        return result.Succeeded ? CreatedAtAction(nameof(Get), new { id = result.Value!.Id }, result.Value) : Failure(result);
    }

    [HttpPut("{id:int}")]
    [Authorize(Policy = AuthSetup.FleetPolicy)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Update(int id, ClientRequest request, CancellationToken cancellationToken) =>
        FromResult(await clients.UpdateAsync(id, request, cancellationToken));
}
