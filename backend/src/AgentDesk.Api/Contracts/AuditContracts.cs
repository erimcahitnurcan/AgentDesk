using System.ComponentModel.DataAnnotations;
using System.Text.Json;
using AgentDesk.Api.Domain;

namespace AgentDesk.Api.Contracts;

/// <summary>Who caused a change; passed to TaskService so the audit entry is written in the same transaction.</summary>
public sealed record AuditContext(AuditSource Source, int? ProposalId = null)
{
    public static readonly AuditContext User = new(AuditSource.User);
}

public sealed record FieldChange(string Field, string? From, string? To);

public sealed record AuditEntryResponse(
    long Id,
    int TaskId,
    string TaskTitle,
    AuditAction Action,
    AuditSource Source,
    int? ProposalId,
    IReadOnlyList<FieldChange> Changes,
    DateTime TimestampUtc)
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public static AuditEntryResponse From(AuditLogEntry e) => new(
        e.Id, e.TaskId, e.TaskTitle, e.Action, e.Source, e.ProposalId,
        JsonSerializer.Deserialize<List<FieldChange>>(e.Changes, Json) ?? [],
        DateTime.SpecifyKind(e.TimestampUtc, DateTimeKind.Utc));

    public static string Serialize(IReadOnlyList<FieldChange> changes) => JsonSerializer.Serialize(changes, Json);
}

/// <summary>Query string for GET /api/audit.</summary>
public sealed record ListAuditQuery
{
    [Range(1, int.MaxValue)]
    public int Page { get; init; } = 1;

    [Range(1, ListTasksQuery.MaxPageSize)]
    public int PageSize { get; init; } = 50;

    /// <summary>Only entries for this task.</summary>
    public int? TaskId { get; init; }
}
