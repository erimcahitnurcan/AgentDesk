using AgentDesk.Api.Contracts;
using AgentDesk.Api.Data;
using Microsoft.EntityFrameworkCore;

namespace AgentDesk.Api.Services;

/// <summary>Read-only access to the audit log. Entries are only ever written by TaskService.</summary>
public sealed class AuditService(AppDbContext db)
{
    public async Task<PagedResponse<AuditEntryResponse>> ListAsync(ListAuditQuery query, CancellationToken ct)
    {
        var entries = db.AuditLog.AsNoTracking();
        if (query.TaskId is { } taskId)
        {
            entries = entries.Where(e => e.TaskId == taskId);
        }

        var total = await entries.CountAsync(ct);
        var page = await entries
            .OrderByDescending(e => e.Id)   // ids are monotonic, so this is newest first
            .Skip((query.Page - 1) * query.PageSize)
            .Take(query.PageSize)
            .ToListAsync(ct);

        return new PagedResponse<AuditEntryResponse>(
            page.Select(AuditEntryResponse.From).ToList(), query.Page, query.PageSize, total);
    }
}
