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
    public async Task<PagedResponse<TaskResponse>> ListAsync(ListTasksQuery query, CancellationToken ct)
    {
        var tasks = db.Tasks.AsNoTracking();

        var totalCount = await tasks.CountAsync(ct);
        var items = await tasks
            .OrderBy(t => t.Id)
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

    private static string? NormalizeDescription(string? description) =>
        string.IsNullOrWhiteSpace(description) ? null : description.Trim();
}
