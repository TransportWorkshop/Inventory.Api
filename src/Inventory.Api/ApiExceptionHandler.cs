using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using MongoDB.Driver;

namespace Inventory.Api;

public sealed class ApiExceptionHandler(IProblemDetailsService problemDetails, ILogger<ApiExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        var databaseUnavailable = exception is MongoException or TimeoutException;
        if (databaseUnavailable)
        {
            logger.LogError("No se pudo acceder a MongoDB. Revise conexión, permisos e índices.");
        }
        else
        {
            logger.LogError(exception, "Error al procesar la solicitud");
        }

        httpContext.Response.StatusCode = databaseUnavailable
            ? StatusCodes.Status503ServiceUnavailable
            : StatusCodes.Status500InternalServerError;

        return await problemDetails.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            ProblemDetails = new ProblemDetails
            {
                Status = httpContext.Response.StatusCode,
                Title = databaseUnavailable ? "Base de datos no disponible" : "Error interno del servidor"
            }
        });
    }
}
