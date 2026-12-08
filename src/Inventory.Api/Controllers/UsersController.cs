using System.ComponentModel.DataAnnotations;
using Inventory.Api.Auth;
using Inventory.Entities;
using Inventory.Entities.Contracts;
using Inventory.Services.Accounts;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Inventory.Api.Controllers;

[Route("api/users")]
[Authorize(Policy = AuthSetup.ManagementPolicy)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
public sealed class UsersController(IUserService users) : ApiControllerBase
{
    [HttpGet]
    [ProducesResponseType<PageResponse<ManagedUserResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<PageResponse<ManagedUserResponse>>> List([FromQuery, Range(1, 100000)] int page = 1,
        [FromQuery, Range(1, 100)] int pageSize = 20, CancellationToken cancellationToken = default) =>
        Ok(await users.ListAsync(page, pageSize, cancellationToken));

    [HttpGet("{id:guid}")]
    [ProducesResponseType<ManagedUserResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ManagedUserResponse>> Get(Guid id, CancellationToken cancellationToken) =>
        await users.FindAsync(id, cancellationToken) is { } user ? Ok(user) : NotFoundProblem("Usuario no encontrado");

    [HttpPost]
    [ProducesResponseType<ManagedUserResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<ManagedUserResponse>> Create(CreateUserRequest request, CancellationToken cancellationToken)
    {
        if (DeniesRoles(request.Roles) is { } denied) return denied;
        var result = await users.CreateAsync(request, cancellationToken);
        return result.Succeeded ? CreatedAtAction(nameof(Get), new { id = result.Value!.Id }, result.Value) : Failure(result);
    }

    [HttpPut("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Update(Guid id, UserDetailsRequest request, CancellationToken cancellationToken) =>
        DeniesRoles(request.Roles) ?? await DeniesAccountAsync(id, cancellationToken) ?? FromResult(await users.UpdateAsync(id, User.GetUserId(), request, cancellationToken));

    [HttpPut("{id:guid}/status")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> SetStatus(Guid id, StatusRequest request, CancellationToken cancellationToken) =>
        await DeniesAccountAsync(id, cancellationToken) ?? FromResult(await users.SetEnabledAsync(id, User.GetUserId(), request.IsEnabled!.Value, cancellationToken));

    [HttpPut("{id:guid}/approval/{approve:bool}")]
    public async Task<IActionResult> ReviewRegistration(Guid id, bool approve, CancellationToken cancellationToken) =>
        await DeniesAccountAsync(id, cancellationToken) ?? FromResult(await users.ReviewRegistrationAsync(id, approve, cancellationToken));

    [HttpPut("{id:guid}/password")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> ChangePassword(Guid id, ChangePasswordRequest request, CancellationToken cancellationToken) =>
        await DeniesAccountAsync(id, cancellationToken) ?? FromResult(await users.ChangePasswordAsync(id, request.Password, cancellationToken));

    private bool IsAdministrator => User.IsInRole(AppRole.Administrator);

    private ObjectResult? DeniesRoles(IEnumerable<string> roles) =>
        !IsAdministrator && roles.Any(role => AuthSetup.ProtectedAccountRoles.Contains(role, StringComparer.OrdinalIgnoreCase))
            ? Problem(title: "Solo un administrador puede asignar los roles Administrador o Gerente", statusCode: StatusCodes.Status403Forbidden)
            : null;

    private async Task<ObjectResult?> DeniesAccountAsync(Guid id, CancellationToken cancellationToken) =>
        !IsAdministrator && await users.FindAsync(id, cancellationToken) is { } target && target.Roles.Any(AuthSetup.ProtectedAccountRoles.Contains)
            ? Problem(title: "Solo un administrador puede modificar cuentas de administradores o gerentes", statusCode: StatusCodes.Status403Forbidden)
            : null;
}
