namespace AgentDesk.Api.Domain;

/// <summary>
/// A change the AI assistant suggests. Nothing happens to the board until the user approves it.
/// For Create/Update the proposed values are stored in full (the final state of the task);
/// Delete only needs <see cref="TaskId"/>.
/// </summary>
public sealed class TaskProposal
{
    public const int ReasonMaxLength = 500;

    public int Id { get; set; }
    public ProposalAction Action { get; set; }
    public ProposalState State { get; set; } = ProposalState.Pending;

    /// <summary>Target task for Update/Delete; for an approved Create, the task that was created.</summary>
    public int? TaskId { get; set; }

    /// <summary>The target task's UpdatedAtUtc when the proposal was made. If it changed since, the proposal is stale.</summary>
    public DateTime? BaseUpdatedAtUtc { get; set; }

    public string? Title { get; set; }
    public string? Description { get; set; }
    public TaskItemStatus? Status { get; set; }
    public TaskPriority? Priority { get; set; }
    public DateOnly? DueDate { get; set; }

    /// <summary>The assistant's explanation. Model output: shown as plain text, never trusted.</summary>
    public string? Reason { get; set; }

    /// <summary>Which assistant made it: "Mock" or "Claude".</summary>
    public required string Source { get; set; }

    public DateTime CreatedAtUtc { get; set; }
    public DateTime? DecidedAtUtc { get; set; }
}

public enum ProposalAction
{
    Create,
    Update,
    Delete,
}

public enum ProposalState
{
    Pending,
    Approved,
    Rejected,

    /// <summary>The task changed or was deleted after the proposal was made, so it was not applied.</summary>
    Stale,
}
