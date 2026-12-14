namespace AgentDesk.Api.Domain;

/// <summary>
/// One change to a task. Written in the same database transaction as the change itself,
/// and never updated or deleted. TaskId has no foreign key so history survives deletion.
/// </summary>
public sealed class AuditLogEntry
{
    public long Id { get; set; }
    public int TaskId { get; set; }

    /// <summary>Title at the time of the change, so deleted tasks stay recognizable.</summary>
    public required string TaskTitle { get; set; }

    public AuditAction Action { get; set; }
    public AuditSource Source { get; set; }

    /// <summary>Set when the change came from an approved AI proposal.</summary>
    public int? ProposalId { get; set; }

    /// <summary>JSON array of { field, from, to }.</summary>
    public required string Changes { get; set; }

    public DateTime TimestampUtc { get; set; }
}

public enum AuditAction
{
    Created,
    Updated,
    Deleted,
}

public enum AuditSource
{
    /// <summary>The user changed the task directly (board, dialog, API).</summary>
    User,

    /// <summary>The user approved a change proposed by the AI assistant.</summary>
    AiProposal,
}
