using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;

namespace Inventory.Api;

public sealed class ApiExceptionHandler(IProblemDetailsService problemDetails, ILogger<ApiExceptionHandler> logger) : IExceptionHandler
{
    private static readonly HashSet<int> UnavailableErrors = [-2, -1, 2, 53, 233, 1205, 4060, 18456, 40613];

    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        var cause = exception.GetBaseException();
        var unavailable = cause is TimeoutException || cause is SqlException sql && UnavailableErrors.Contains(sql.Number);
        if (unavailable)
        {
            logger.LogError("No se pudo acceder a SQL Server: {Error}", cause.Message);
        }
        else
        {
            logger.LogError(exception, "Error al procesar la solicitud");
        }

        httpContext.Response.StatusCode = unavailable ? StatusCodes.Status503ServiceUnavailable : StatusCodes.Status500InternalServerError;
        return await problemDetails.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            Exception = exception,
            ProblemDetails = new ProblemDetails
            {
                Status = httpContext.Response.StatusCode,
                Title = unavailable ? "Base de datos no disponible. Intente nuevamente" : "Error interno del servidor"
            }
        });
    }
}
