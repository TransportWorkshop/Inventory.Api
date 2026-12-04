using System.ComponentModel.DataAnnotations;
using System.IdentityModel.Tokens.Jwt;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Inventory.Api.Users;

[ApiController]
[Route("api/users")]
[Authorize(Policy = "Administrator")]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status503ServiceUnavailable)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status500InternalServerError)]
public sealed class UsersController(UserService users) : ControllerBase
{
    private string ActorId => User.FindFirst(JwtRegisteredClaimNames.Sub)!.Value;

    [HttpGet]
    [ProducesResponseType<UserPageResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<UserPageResponse>> List([FromQuery, Range(1, 100000)] int page = 1, [FromQuery, Range(1, 100)] int pageSize = 20, CancellationToken cancellationToken = default) =>
        Ok(await users.ListAsync(page, pageSize, cancellationToken));

    [HttpGet("{id}")]
    [ProducesResponseType<ManagedUserResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ManagedUserResponse>> Get(string id, CancellationToken cancellationToken)
    {
        var user = await users.FindAsync(id, cancellationToken);
        return user is null ? Problem(title: "Usuario no encontrado", statusCode: StatusCodes.Status404NotFound) : Ok(user);
    }

    [HttpPost]
    [ProducesResponseType<ManagedUserResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<ManagedUserResponse>> Create(CreateUserRequest request, CancellationToken cancellationToken)
    {
        try
        {
            var user = await users.CreateAsync(request, cancellationToken);
            return user is null
                ? Problem(title: "El correo o nombre de usuario ya existe", statusCode: StatusCodes.Status409Conflict)
                : CreatedAtAction(nameof(Get), new { id = user.Id }, user);
        }
        catch (InvalidRoleException)
        {
            return Problem(title: "Uno o más roles no existen", statusCode: StatusCodes.Status400BadRequest);
        }
    }

    [HttpPut("{id}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Update(string id, UserDetailsRequest request, CancellationToken cancellationToken) =>
        FromResult(await users.UpdateAsync(id, ActorId, request, cancellationToken));

    [HttpPut("{id}/status")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> SetStatus(string id, ChangeStatusRequest request, CancellationToken cancellationToken) =>
        FromResult(await users.SetEnabledAsync(id, ActorId, request.IsEnabled!.Value, cancellationToken));

    [HttpPut("{id}/password")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> ChangePassword(string id, ChangePasswordRequest request, CancellationToken cancellationToken) =>
        FromResult(await users.ChangePasswordAsync(id, request.Password, cancellationToken));

    private IActionResult FromResult(UserChangeResult result) => result switch
    {
        UserChangeResult.Success => NoContent(),
        UserChangeResult.NotFound => Problem(title: "Usuario no encontrado", statusCode: StatusCodes.Status404NotFound),
        UserChangeResult.DuplicateEmail => Problem(title: "El correo o nombre de usuario ya existe", statusCode: StatusCodes.Status409Conflict),
        UserChangeResult.InvalidRoles => Problem(title: "Uno o más roles no existen", statusCode: StatusCodes.Status400BadRequest),
        UserChangeResult.SelfRestricted => Problem(title: "No se puede deshabilitar una cuenta administradora ni quitarle ese rol", statusCode: StatusCodes.Status409Conflict),
        _ => throw new InvalidOperationException("Resultado de actualización no reconocido")
    };
}
