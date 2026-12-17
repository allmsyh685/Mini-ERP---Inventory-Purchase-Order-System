using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MiniErp.Application.Common.Models;
using MiniErp.Application.Common.Security;
using MiniErp.Application.Features.AuditLogs;

namespace MiniErp.Api.Controllers;

[ApiController]
[Route("api/v1/audit-logs")]
[Authorize(Policy = Policies.AdminOnly)]
public sealed class AuditLogsController : ControllerBase
{
    private readonly IAuditLogService _auditLogService;

    public AuditLogsController(IAuditLogService auditLogService)
    {
        _auditLogService = auditLogService;
    }

    [HttpGet]
    [ProducesResponseType(typeof(PagedResponse<AuditLogDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<PagedResponse<AuditLogDto>>> GetAll(
        [FromQuery] AuditLogQuery query,
        CancellationToken cancellationToken)
    {
        var result = await _auditLogService.GetPagedAsync(query, cancellationToken);
        return Ok(result);
    }
}

