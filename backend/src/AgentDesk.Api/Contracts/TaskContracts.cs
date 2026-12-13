using System.ComponentModel.DataAnnotations;
using AgentDesk.Api.Domain;

namespace AgentDesk.Api.Contracts;

/// <summary>
/// Fields a client may set when creating a task. Id and timestamps are deliberately absent:
/// the server owns them, so a client cannot mass-assign them.
/// </summary>
public sealed record CreateTaskRequest
{
    [Required]
    [StringLength(TaskItem.TitleMaxLength)]
    public string Title { get; init; } = string.Empty;

    [StringLength(TaskItem.DescriptionMaxLength)]
    public string? Description { get; init; }

    public TaskItemStatus Status { get; init; } = TaskItemStatus.Backlog;

    public TaskPriority Priority { get; init; } = TaskPriority.None;

    public DateOnly? DueDate { get; init; }
}

/// <summary>Full replacement (PUT) of a task's editable fields.</summary>
public sealed record UpdateTaskRequest
{
    [Required]
    [StringLength(TaskItem.TitleMaxLength)]
    public string Title { get; init; } = string.Empty;

    [StringLength(TaskItem.DescriptionMaxLength)]
    public string? Description { get; init; }

    public TaskItemStatus Status { get; init; } = TaskItemStatus.Backlog;

    public TaskPriority Priority { get; init; } = TaskPriority.None;

    public DateOnly? DueDate { get; init; }
}

public sealed record ListTasksQuery
{
    public const int MaxPageSize = 100;

    [Range(1, int.MaxValue)]
    public int Page { get; init; } = 1;

    [Range(1, MaxPageSize)]
    public int PageSize { get; init; } = 50;
}

public sealed record TaskResponse(
    int Id,
    string Title,
    string? Description,
    TaskItemStatus Status,
    TaskPriority Priority,
    DateOnly? DueDate,
    DateTime CreatedAtUtc,
    DateTime UpdatedAtUtc)
{
    public static TaskResponse From(TaskItem task) => new(
        task.Id,
        task.Title,
        task.Description,
        task.Status,
        task.Priority,
        task.DueDate,
        task.CreatedAtUtc,
        task.UpdatedAtUtc);
}

public sealed record PagedResponse<T>(IReadOnlyList<T> Items, int Page, int PageSize, int TotalCount);
