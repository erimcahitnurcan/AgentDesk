using System.Linq.Expressions;
using AgentDesk.Api.Contracts;
using AgentDesk.Api.Data;
using AgentDesk.Api.Domain;
using Microsoft.EntityFrameworkCore;

namespace AgentDesk.Api.Services;

/// <summary>
/// All task reads and writes go through here, so later phases (AI proposals, audit log)
/// have a single place to hook into instead of duplicating logic in controllers.
/// </summary>
public sealed class TaskService(AppDbContext db, TimeProvider clock)
{
    public DateOnly Today => DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime);

    public async Task<BoardStats> GetStatsAsync(CancellationToken ct)
    {
        var today = Today;
        var weekEnd = today.AddDays(7);

        var counts = await db.Tasks.AsNoTracking()
            .GroupBy(t => t.Status)
            .Select(g => new { Status = g.Key, Count = g.Count() })
            .ToListAsync(ct);

        var open = db.Tasks.AsNoTracking()
            .Where(t => t.Status != TaskItemStatus.Done && t.Status != TaskItemStatus.Cancelled);
        var overdue = await open.CountAsync(t => t.DueDate < today, ct);
        var dueThisWeek = await open.CountAsync(t => t.DueDate >= today && t.DueDate <= weekEnd, ct);

        var byStatus = Enum.GetValues<TaskItemStatus>().ToDictionary(
            s => s.ToString(),
            s => counts.FirstOrDefault(c => c.Status == s)?.Count ?? 0);

        return new BoardStats(byStatus.Values.Sum(), byStatus, overdue, dueThisWeek, today);
    }

    public async Task<PagedResponse<TaskResponse>> ListAsync(ListTasksQuery query, CancellationToken ct)
    {
        var tasks = ApplyFilters(db.Tasks.AsNoTracking(), query);

        var totalCount = await tasks.CountAsync(ct);
        var items = await ApplySort(tasks, query.SortBy, query.SortDir)
            .Skip((query.Page - 1) * query.PageSize)
            .Take(query.PageSize)
            .Select(t => TaskResponse.From(t))
            .ToListAsync(ct);

        return new PagedResponse<TaskResponse>(items, query.Page, query.PageSize, totalCount);
    }

    public async Task<TaskResponse?> GetAsync(int id, CancellationToken ct)
    {
        var task = await db.Tasks.AsNoTracking().FirstOrDefaultAsync(t => t.Id == id, ct);
        return task is null ? null : TaskResponse.From(task);
    }

    public async Task<TaskResponse> CreateAsync(CreateTaskRequest request, CancellationToken ct)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        var task = new TaskItem
        {
            Title = request.Title.Trim(),
            Description = NormalizeDescription(request.Description),
            Status = request.Status,
            Priority = request.Priority,
            DueDate = request.DueDate,
            CreatedAtUtc = now,
            UpdatedAtUtc = now,
        };

        db.Tasks.Add(task);
        await db.SaveChangesAsync(ct);
        return TaskResponse.From(task);
    }

    public async Task<TaskResponse?> UpdateAsync(int id, UpdateTaskRequest request, CancellationToken ct)
    {
        var task = await db.Tasks.FirstOrDefaultAsync(t => t.Id == id, ct);
        if (task is null)
        {
            return null;
        }

        task.Title = request.Title.Trim();
        task.Description = NormalizeDescription(request.Description);
        task.Status = request.Status;
        task.Priority = request.Priority;
        task.DueDate = request.DueDate;
        task.UpdatedAtUtc = clock.GetUtcNow().UtcDateTime;

        await db.SaveChangesAsync(ct);
        return TaskResponse.From(task);
    }

    public async Task<bool> DeleteAsync(int id, CancellationToken ct)
    {
        var deleted = await db.Tasks.Where(t => t.Id == id).ExecuteDeleteAsync(ct);
        return deleted > 0;
    }

    private IQueryable<TaskItem> ApplyFilters(IQueryable<TaskItem> tasks, ListTasksQuery query)
    {
        if (query.Status is { Length: > 0 } statuses)
        {
            tasks = tasks.Where(t => statuses.Contains(t.Status));
        }

        if (query.Priority is { Length: > 0 } priorities)
        {
            tasks = tasks.Where(t => priorities.Contains(t.Priority));
        }

        if (query.DueFrom is { } dueFrom)
        {
            tasks = tasks.Where(t => t.DueDate >= dueFrom);
        }

        if (query.DueTo is { } dueTo)
        {
            tasks = tasks.Where(t => t.DueDate <= dueTo);
        }

        if (query.Overdue)
        {
            var today = Today;
            tasks = tasks.Where(t =>
                t.DueDate < today &&
                t.Status != TaskItemStatus.Done &&
                t.Status != TaskItemStatus.Cancelled);
        }

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            // Parameterized LIKE with %, _ and \ escaped, so user input is matched literally.
            var pattern = $"%{EscapeLikePattern(query.Search.Trim())}%";
            tasks = tasks.Where(t =>
                EF.Functions.Like(t.Title, pattern, LikeEscape) ||
                (t.Description != null && EF.Functions.Like(t.Description, pattern, LikeEscape)));
        }

        return tasks;
    }

    private static IQueryable<TaskItem> ApplySort(
        IQueryable<TaskItem> tasks, TaskSortField sortBy, SortDirection direction)
    {
        var desc = direction == SortDirection.Desc;

        IOrderedQueryable<TaskItem> ordered = sortBy switch
        {
            TaskSortField.UpdatedAt => desc
                ? tasks.OrderByDescending(t => t.UpdatedAtUtc)
                : tasks.OrderBy(t => t.UpdatedAtUtc),

            // Tasks without a due date always go last, whatever the direction.
            TaskSortField.DueDate => desc
                ? tasks.OrderBy(t => t.DueDate == null).ThenByDescending(t => t.DueDate)
                : tasks.OrderBy(t => t.DueDate == null).ThenBy(t => t.DueDate),

            // Priority is stored as text, so rank it explicitly instead of sorting alphabetically.
            TaskSortField.Priority => desc
                ? tasks.OrderByDescending(PriorityRank)
                : tasks.OrderBy(PriorityRank),

            TaskSortField.Title => desc
                ? tasks.OrderByDescending(t => EF.Functions.Collate(t.Title, "NOCASE"))
                : tasks.OrderBy(t => EF.Functions.Collate(t.Title, "NOCASE")),

            _ => desc
                ? tasks.OrderByDescending(t => t.CreatedAtUtc)
                : tasks.OrderBy(t => t.CreatedAtUtc),
        };

        // Stable tie-breaker so paging never shows the same task twice.
        return desc ? ordered.ThenByDescending(t => t.Id) : ordered.ThenBy(t => t.Id);
    }

    private const string LikeEscape = "\\";

    private static string EscapeLikePattern(string value) => value
        .Replace(LikeEscape, LikeEscape + LikeEscape)
        .Replace("%", LikeEscape + "%")
        .Replace("_", LikeEscape + "_");

    // An expression (not a method) so EF Core can translate it into a SQL CASE.
    private static readonly Expression<Func<TaskItem, int>> PriorityRank = t =>
        t.Priority == TaskPriority.Urgent ? 4 :
        t.Priority == TaskPriority.High ? 3 :
        t.Priority == TaskPriority.Medium ? 2 :
        t.Priority == TaskPriority.Low ? 1 : 0;

    private static string? NormalizeDescription(string? description) =>
        string.IsNullOrWhiteSpace(description) ? null : description.Trim();
}
