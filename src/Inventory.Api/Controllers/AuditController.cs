using System.ComponentModel.DataAnnotations;
using Inventory.Api.Auth;
using Inventory.Entities.Contracts;
using Inventory.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Inventory.Api.Controllers;

[Route("api/audit")]
[Authorize(Policy = AuthSetup.ManagementPolicy)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
public sealed class AuditController(IAuditService audit) : ApiControllerBase
{
    [HttpGet]
    [ProducesResponseType<PageResponse<AuditEntryResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<PageResponse<AuditEntryResponse>>> List([FromQuery, StringLength(50)] string? entityType = null,
        [FromQuery, StringLength(50)] string? entityId = null, [FromQuery, Range(1, 100000)] int page = 1,
        [FromQuery, Range(1, 100)] int pageSize = 20, CancellationToken cancellationToken = default) =>
        Ok(await audit.ListAsync(entityType, entityId, page, pageSize, cancellationToken));
}
