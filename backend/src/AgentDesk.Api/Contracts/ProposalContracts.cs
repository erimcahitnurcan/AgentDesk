using AgentDesk.Api.Domain;

namespace AgentDesk.Api.Contracts;

/// <summary>The task as it will look if the proposal is approved.</summary>
public sealed record ProposedTask(
    string Title,
    string? Description,
    TaskItemStatus Status,
    TaskPriority Priority,
    DateOnly? DueDate);

/// <summary>
/// A proposal as the UI shows it. <see cref="Current"/> is the task's live state read from the
/// database, so the user compares real values, not the model's description of them.
/// </summary>
public sealed record ProposalResponse(
    int Id,
    ProposalAction Action,
    ProposalState State,
    int? TaskId,
    ProposedTask? Proposed,
    TaskResponse? Current,
    string? Reason,
    string Source,
    DateTime CreatedAtUtc,
    DateTime? DecidedAtUtc);

/// <summary>
/// Body of approve/reject. It is empty, but requiring a JSON body means a plain cross-site
/// form post can't trigger a decision (browsers must preflight application/json).
/// </summary>
public sealed record ProposalDecisionRequest;
