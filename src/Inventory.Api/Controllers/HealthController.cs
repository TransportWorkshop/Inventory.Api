using Microsoft.AspNetCore.Mvc;
using MongoDB.Bson;
using MongoDB.Driver;

namespace Inventory.Api.Controllers;

[ApiController]
[Route("api")]
public sealed class HealthController(IMongoDatabase database) : ControllerBase
{
    [HttpGet("health")]
    public IActionResult Health() => Ok(new { status = "ok" });

    [HttpGet("ready")]
    public async Task<IActionResult> Ready(CancellationToken cancellationToken)
    {
        try
        {
            await database.RunCommandAsync<BsonDocument>(new BsonDocument("ping", 1), cancellationToken: cancellationToken);
            return Ok(new { status = "ready", database = "ok" });
        }
        catch (Exception exception) when (exception is MongoException or TimeoutException)
        {
            return Problem(
                title: "Base de datos no disponible",
                statusCode: StatusCodes.Status503ServiceUnavailable);
        }
    }
}
