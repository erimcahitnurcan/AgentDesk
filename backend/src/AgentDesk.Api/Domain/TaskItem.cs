namespace AgentDesk.Api.Domain;

/// <summary>A unit of work on the board ("work item"). Named TaskItem to avoid clashing with System.Threading.Tasks.Task.</summary>
public sealed class TaskItem
{
    public const int TitleMaxLength = 200;
    public const int DescriptionMaxLength = 4000;

    public int Id { get; set; }
    public required string Title { get; set; }
    public string? Description { get; set; }
    public TaskItemStatus Status { get; set; } = TaskItemStatus.Backlog;
    public TaskPriority Priority { get; set; } = TaskPriority.None;
    public DateOnly? DueDate { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public DateTime UpdatedAtUtc { get; set; }
}

public enum TaskItemStatus
{
    Backlog,
    Todo,
    InProgress,
    Done,
    Cancelled,
}

public enum TaskPriority
{
    None,
    Low,
    Medium,
    High,
    Urgent,
}
