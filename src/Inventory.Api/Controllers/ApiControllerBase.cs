using Inventory.Services;
using Microsoft.AspNetCore.Mvc;

namespace Inventory.Api.Controllers;

[ApiController]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status503ServiceUnavailable)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status500InternalServerError)]
public abstract class ApiControllerBase : ControllerBase
{
    protected IActionResult FromResult(Result result) => result.Succeeded ? NoContent() : Failure(result);

    protected ObjectResult Failure(Result result) => Problem(title: result.Error, statusCode: result.Status switch
    {
        ResultStatus.NotFound => StatusCodes.Status404NotFound,
        ResultStatus.Conflict => StatusCodes.Status409Conflict,
        ResultStatus.Invalid => StatusCodes.Status400BadRequest,
        _ => StatusCodes.Status500InternalServerError
    });

    protected ObjectResult NotFoundProblem(string title) => Problem(title: title, statusCode: StatusCodes.Status404NotFound);
}
