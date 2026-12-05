using Inventory.Services;
using Microsoft.AspNetCore.Mvc;

namespace Inventory.Api.Controllers;

[Route("api")]
public sealed class HealthController(IDatabaseStatusService databaseStatus) : ApiControllerBase
{
    [HttpGet("health")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public IActionResult Health() => Ok(new { status = "ok" });

    [HttpGet("ready")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> Ready(CancellationToken cancellationToken) => await databaseStatus.CheckAsync(cancellationToken) switch
    {
        DatabaseStatus.Unavailable => Problem(title: "Base de datos no disponible", statusCode: StatusCodes.Status503ServiceUnavailable),
        DatabaseStatus.PendingMigrations => Problem(title: "La base de datos tiene migraciones pendientes", statusCode: StatusCodes.Status503ServiceUnavailable),
        _ => Ok(new { status = "ready" })
    };
}
