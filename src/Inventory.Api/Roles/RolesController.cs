using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Inventory.Api.Roles;

[ApiController]
[Route("api/roles")]
[Authorize(Policy = "Administrator")]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status503ServiceUnavailable)]
public sealed class RolesController(RoleService roles) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType<RoleResponse[]>(StatusCodes.Status200OK)]
    public async Task<ActionResult<RoleResponse[]>> List(CancellationToken cancellationToken) =>
        Ok(await roles.ListAsync(cancellationToken));

    [HttpGet("{id}")]
    [ProducesResponseType<RoleResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<RoleResponse>> Get(string id, CancellationToken cancellationToken)
    {
        var role = await roles.FindAsync(id, cancellationToken);
        return role is null ? Problem(title: "Rol no encontrado", statusCode: 404) : Ok(role);
    }

    [HttpPost]
    [ProducesResponseType<RoleResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<RoleResponse>> Create(CreateRoleRequest request, CancellationToken cancellationToken)
    {
        var role = await roles.CreateAsync(request, cancellationToken);
        return role is not null
            ? CreatedAtAction(nameof(Get), new { id = role.Id }, role)
            : Problem(title: "Ya existe un rol con ese nombre", statusCode: 409);
    }

    [HttpPut("{id}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Update(string id, UpdateRoleRequest request, CancellationToken cancellationToken) =>
        await roles.UpdateAsync(id, request, cancellationToken)
            ? NoContent() : Problem(title: "Rol no encontrado", statusCode: 404);
}
