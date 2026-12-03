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
        BsonDocument hello;

        try
        {
            hello = await database.RunCommandAsync<BsonDocument>(new BsonDocument("hello", 1), cancellationToken: cancellationToken);
        }
        catch (Exception exception) when (exception is MongoException or TimeoutException)
        {
            return Problem(
                title: "Base de datos no disponible",
                statusCode: StatusCodes.Status503ServiceUnavailable);
        }

        if (!hello.TryGetValue("setName", out var replicaSet))
        {
            return Problem(
                title: "MongoDB no está configurado como replica set",
                statusCode: StatusCodes.Status503ServiceUnavailable);
        }

        return Ok(new { status = "ready", database = database.DatabaseNamespace.DatabaseName, replicaSet = replicaSet.AsString });
    }
}
