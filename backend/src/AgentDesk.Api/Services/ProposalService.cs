using AgentDesk.Api.Contracts;
using AgentDesk.Api.Data;
using AgentDesk.Api.Domain;
using Microsoft.EntityFrameworkCore;

namespace AgentDesk.Api.Services;

/// <summary>Fields an update proposal changes; anything not set keeps the task's current value.</summary>
public sealed record TaskPatch
{
    public string? Title { get; init; }
    public bool SetDescription { get; init; }
    public string? Description { get; init; }
    public TaskItemStatus? Status { get; init; }
    public TaskPriority? Priority { get; init; }
    public bool SetDueDate { get; init; }
    public DateOnly? DueDate { get; init; }
}

public enum DecisionOutcome
{
    Ok,
    NotFound,
    NotPending,
    Stale,
}

public sealed record DecisionResult(DecisionOutcome Outcome, ProposalResponse? Proposal = null);

/// <summary>Result of making a proposal: either the proposal or a message explaining why not.</summary>
public sealed record ProposalResult(ProposalResponse? Proposal, string? Error)
{
    public static ProposalResult Fail(string error) => new(null, error);
}

/// <summary>
/// AI proposals: stored as Pending and applied only through <see cref="ApproveAsync"/>, which the
/// user triggers from the UI. The assistant has no code path that applies a change itself.
/// </summary>
public sealed class ProposalService(AppDbContext db, TaskService tasks, TimeProvider clock)
{
    /// <summary>Caps how many undecided proposals can pile up (protects against a runaway assistant).</summary>
    public const int MaxPending = 50;

    public async Task<ProposalResult> ProposeCreateAsync(
        string? title, string? description, TaskItemStatus? status, TaskPriority? priority, DateOnly? dueDate,
        string? reason, string source, CancellationToken ct)
    {
        var proposed = new ProposedTask(
            title?.Trim() ?? "", NormalizeDescription(description),
            status ?? TaskItemStatus.Backlog, priority ?? TaskPriority.None, dueDate);

        return Validate(proposed) is { } error
            ? ProposalResult.Fail(error)
            : await SaveAsync(ProposalAction.Create, null, proposed, reason, source, ct);
    }

    public async Task<ProposalResult> ProposeUpdateAsync(
        int taskId, TaskPatch patch, string? reason, string source, CancellationToken ct)
    {
        var task = await db.Tasks.AsNoTracking().FirstOrDefaultAsync(t => t.Id == taskId, ct);
        if (task is null)
        {
            return ProposalResult.Fail($"Task AD-{taskId} does not exist.");
        }

        var proposed = new ProposedTask(
            patch.Title?.Trim() ?? task.Title,
            patch.SetDescription ? NormalizeDescription(patch.Description) : task.Description,
            patch.Status ?? task.Status,
            patch.Priority ?? task.Priority,
            patch.SetDueDate ? patch.DueDate : task.DueDate);

        if (Validate(proposed) is { } error)
        {
            return ProposalResult.Fail(error);
        }

        if (proposed == new ProposedTask(task.Title, task.Description, task.Status, task.Priority, task.DueDate))
        {
            return ProposalResult.Fail($"That would not change AD-{taskId}.");
        }

        return await SaveAsync(ProposalAction.Update, task, proposed, reason, source, ct);
    }

    public async Task<ProposalResult> ProposeDeleteAsync(int taskId, string? reason, string source, CancellationToken ct)
    {
        var task = await db.Tasks.AsNoTracking().FirstOrDefaultAsync(t => t.Id == taskId, ct);
        return task is null
            ? ProposalResult.Fail($"Task AD-{taskId} does not exist.")
            : await SaveAsync(ProposalAction.Delete, task, null, reason, source, ct);
    }

    public async Task<IReadOnlyList<ProposalResponse>> ListAsync(ProposalState state, CancellationToken ct)
    {
        var proposals = await db.Proposals.AsNoTracking()
            .Where(p => p.State == state)
            .OrderByDescending(p => p.Id)
            .Take(MaxPending)
            .ToListAsync(ct);
        return await ToResponsesAsync(proposals, ct);
    }

    public async Task<ProposalResponse?> GetAsync(int id, CancellationToken ct)
    {
        var proposal = await db.Proposals.AsNoTracking().FirstOrDefaultAsync(p => p.Id == id, ct);
        return proposal is null ? null : (await ToResponsesAsync([proposal], ct))[0];
    }

    /// <summary>
    /// Applies a pending proposal. The state check, the task change, its audit entry and the
    /// proposal's new state are committed in one transaction, so a proposal is applied at most once.
    /// </summary>
    public async Task<DecisionResult> ApproveAsync(int id, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);

        var proposal = await db.Proposals.FirstOrDefaultAsync(p => p.Id == id, ct);
        if (proposal is null) return new(DecisionOutcome.NotFound);
        if (proposal.State != ProposalState.Pending) return new(DecisionOutcome.NotPending, await ResponseAsync(proposal, ct));

        var audit = new AuditContext(AuditSource.AiProposal, proposal.Id);

        if (proposal.Action == ProposalAction.Create)
        {
            var created = await tasks.CreateAsync(new CreateTaskRequest
            {
                Title = proposal.Title!,
                Description = proposal.Description,
                Status = proposal.Status!.Value,
                Priority = proposal.Priority!.Value,
                DueDate = proposal.DueDate,
            }, ct, audit);
            proposal.TaskId = created.Id;
        }
        else
        {
            // Stale if the task was edited or deleted after the proposal was made:
            // the user approved a change to the version they saw, not to a newer one.
            var current = await db.Tasks.AsNoTracking().FirstOrDefaultAsync(t => t.Id == proposal.TaskId, ct);
            if (current is null || current.UpdatedAtUtc != proposal.BaseUpdatedAtUtc)
            {
                Decide(proposal, ProposalState.Stale);
                await db.SaveChangesAsync(ct);
                await transaction.CommitAsync(ct);
                return new(DecisionOutcome.Stale, await ResponseAsync(proposal, ct));
            }

            if (proposal.Action == ProposalAction.Update)
            {
                await tasks.UpdateAsync(current.Id, new UpdateTaskRequest
                {
                    Title = proposal.Title!,
                    Description = proposal.Description,
                    Status = proposal.Status!.Value,
                    Priority = proposal.Priority!.Value,
                    DueDate = proposal.DueDate,
                }, ct, audit);
            }
            else
            {
                await tasks.DeleteAsync(current.Id, ct, audit);
            }
        }

        Decide(proposal, ProposalState.Approved);
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return new(DecisionOutcome.Ok, await ResponseAsync(proposal, ct));
    }

    public async Task<DecisionResult> RejectAsync(int id, CancellationToken ct)
    {
        var proposal = await db.Proposals.FirstOrDefaultAsync(p => p.Id == id, ct);
        if (proposal is null) return new(DecisionOutcome.NotFound);
        if (proposal.State != ProposalState.Pending) return new(DecisionOutcome.NotPending, await ResponseAsync(proposal, ct));

        Decide(proposal, ProposalState.Rejected);
        await db.SaveChangesAsync(ct);
        return new(DecisionOutcome.Ok, await ResponseAsync(proposal, ct));
    }

    // ---------- Helpers ----------

    private async Task<ProposalResult> SaveAsync(
        ProposalAction action, TaskItem? target, ProposedTask? proposed, string? reason, string source, CancellationToken ct)
    {
        if (await db.Proposals.CountAsync(p => p.State == ProposalState.Pending, ct) >= MaxPending)
        {
            return ProposalResult.Fail("Too many proposals are waiting. Ask the user to review the pending ones first.");
        }

        var proposal = new TaskProposal
        {
            Action = action,
            TaskId = target?.Id,
            BaseUpdatedAtUtc = target?.UpdatedAtUtc,
            Title = proposed?.Title,
            Description = proposed?.Description,
            Status = proposed?.Status,
            Priority = proposed?.Priority,
            DueDate = proposed?.DueDate,
            Reason = Truncate(reason?.Trim(), TaskProposal.ReasonMaxLength),
            Source = source,
            CreatedAtUtc = clock.GetUtcNow().UtcDateTime,
        };

        db.Proposals.Add(proposal);
        await db.SaveChangesAsync(ct);
        return new ProposalResult(await ResponseAsync(proposal, ct), null);
    }

    private static string? Validate(ProposedTask t)
    {
        if (string.IsNullOrWhiteSpace(t.Title)) return "A title is required.";
        if (t.Title.Length > TaskItem.TitleMaxLength) return $"The title must be at most {TaskItem.TitleMaxLength} characters.";
        if (t.Description?.Length > TaskItem.DescriptionMaxLength) return $"The description must be at most {TaskItem.DescriptionMaxLength} characters.";
        return null;
    }

    private void Decide(TaskProposal proposal, ProposalState state)
    {
        proposal.State = state;
        proposal.DecidedAtUtc = clock.GetUtcNow().UtcDateTime;
    }

    private async Task<ProposalResponse> ResponseAsync(TaskProposal proposal, CancellationToken ct) =>
        (await ToResponsesAsync([proposal], ct))[0];

    private async Task<IReadOnlyList<ProposalResponse>> ToResponsesAsync(IReadOnlyList<TaskProposal> proposals, CancellationToken ct)
    {
        var ids = proposals.Where(p => p.TaskId is not null).Select(p => p.TaskId!.Value).Distinct().ToList();
        var current = await db.Tasks.AsNoTracking().Where(t => ids.Contains(t.Id)).ToDictionaryAsync(t => t.Id, ct);

        return proposals.Select(p => new ProposalResponse(
            p.Id,
            p.Action,
            p.State,
            p.TaskId,
            p.Action == ProposalAction.Delete
                ? null
                : new ProposedTask(p.Title!, p.Description, p.Status!.Value, p.Priority!.Value, p.DueDate),
            p.TaskId is { } id && current.TryGetValue(id, out var task) ? TaskResponse.From(task) : null,
            p.Reason,
            p.Source,
            AsUtc(p.CreatedAtUtc),
            p.DecidedAtUtc is { } decided ? AsUtc(decided) : null)).ToList();
    }

    private static DateTime AsUtc(DateTime value) => DateTime.SpecifyKind(value, DateTimeKind.Utc);

    private static string? NormalizeDescription(string? description) =>
        string.IsNullOrWhiteSpace(description) ? null : description.Trim();

    private static string? Truncate(string? value, int max) =>
        string.IsNullOrEmpty(value) || value.Length <= max ? value : value[..max];
}
