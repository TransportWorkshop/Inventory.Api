using Inventory.Api.Auth;
using Inventory.Entities.Contracts;
using Inventory.Services.Accounts;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace Inventory.Api.Controllers;

[Route("api/auth")]
public sealed class AuthController(IAuthService auth, TokenService tokens) : ApiControllerBase
{
    [AllowAnonymous]
    [EnableRateLimiting(RateLimits.Authentication)]
    [HttpPost("register")]
    [ProducesResponseType<UserResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status429TooManyRequests)]
    public async Task<ActionResult<UserResponse>> Register(RegisterRequest request, CancellationToken cancellationToken)
    {
        var result = await auth.RegisterAsync(request, cancellationToken);
        return result.Succeeded ? StatusCode(StatusCodes.Status201Created, result.Value) : Failure(result);
    }

    [AllowAnonymous]
    [EnableRateLimiting(RateLimits.Authentication)]
    [HttpPost("login")]
    [ProducesResponseType<LoginResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status429TooManyRequests)]
    public async Task<ActionResult<LoginResponse>> Login(LoginRequest request)
    {
        var result = await auth.LoginAsync(request);
        if (result.EmailNotConfirmed)
        {
            return Problem(title: "Confirme su correo antes de ingresar. Revise su bandeja de entrada o pida un enlace nuevo.", statusCode: StatusCodes.Status403Forbidden);
        }
        return result.Account is null
            ? Problem(title: "Credenciales incorrectas", statusCode: StatusCodes.Status401Unauthorized)
            : Ok(tokens.Create(result.Account));
    }

    [AllowAnonymous]
    [EnableRateLimiting(RateLimits.Authentication)]
    [HttpPost("confirm-email")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status429TooManyRequests)]
    public async Task<IActionResult> ConfirmEmail(ConfirmEmailRequest request, CancellationToken cancellationToken) =>
        await auth.ConfirmEmailAsync(request.UserId!.Value, request.Code, cancellationToken)
            ? NoContent()
            : Problem(title: "El enlace de confirmación no es válido o venció. Pida uno nuevo.", statusCode: StatusCodes.Status400BadRequest);

    [AllowAnonymous]
    [EnableRateLimiting(RateLimits.Authentication)]
    [HttpPost("resend-confirmation")]
    [ProducesResponseType(StatusCodes.Status202Accepted)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status429TooManyRequests)]
    public async Task<IActionResult> ResendConfirmation(ResendConfirmationRequest request, CancellationToken cancellationToken)
    {
        await auth.ResendConfirmationAsync(request.Email, cancellationToken);
        return Accepted();
    }

    [Authorize]
    [HttpGet("me")]
    [ProducesResponseType<UserResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    public ActionResult<UserResponse> Me() => Ok(User.ToUserResponse());
}
