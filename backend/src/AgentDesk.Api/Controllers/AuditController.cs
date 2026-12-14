using AgentDesk.Api.Contracts;
using AgentDesk.Api.Services;
using Microsoft.AspNetCore.Mvc;

namespace AgentDesk.Api.Controllers;

/// <summary>Read-only audit log. There are deliberately no write, update or delete endpoints.</summary>
[ApiController]
[Route("api/audit")]
public sealed class AuditController(AuditService audit) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<PagedResponse<AuditEntryResponse>>> List(
        [FromQuery] ListAuditQuery query, CancellationToken ct) =>
        Ok(await audit.ListAsync(query, ct));
}
