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

/// <summary>
/// Query string for GET /api/tasks. Every field is optional; filters combine with AND,
/// multiple values of one filter (status=Todo&amp;status=Done) combine with OR.
/// </summary>
public sealed record ListTasksQuery : IValidatableObject
{
    public const int MaxPageSize = 100;
    public const int MaxSearchLength = 100;

    [Range(1, int.MaxValue)]
    public int Page { get; init; } = 1;

    [Range(1, MaxPageSize)]
    public int PageSize { get; init; } = 50;

    public TaskItemStatus[]? Status { get; init; }

    public TaskPriority[]? Priority { get; init; }

    /// <summary>Inclusive lower bound on due date.</summary>
    public DateOnly? DueFrom { get; init; }

    /// <summary>Inclusive upper bound on due date.</summary>
    public DateOnly? DueTo { get; init; }

    /// <summary>Only tasks past their due date that are not Done or Cancelled.</summary>
    public bool Overdue { get; init; }

    /// <summary>Case-insensitive text search in title and description.</summary>
    [StringLength(MaxSearchLength)]
    public string? Search { get; init; }

    /// <summary>Allowlisted sort fields; anything else is rejected by model binding.</summary>
    public TaskSortField SortBy { get; init; } = TaskSortField.CreatedAt;

    public SortDirection SortDir { get; init; } = SortDirection.Desc;

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (DueFrom is not null && DueTo is not null && DueFrom > DueTo)
        {
            yield return new ValidationResult(
                "dueFrom must be on or before dueTo.", [nameof(DueFrom), nameof(DueTo)]);
        }
    }
}

public enum TaskSortField
{
    CreatedAt,
    UpdatedAt,
    DueDate,
    Priority,
    Title,
}

public enum SortDirection
{
    Asc,
    Desc,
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

public sealed record BoardStats(
    int Total, IReadOnlyDictionary<string, int> ByStatus, int Overdue, int DueNext7Days, DateOnly Today);
