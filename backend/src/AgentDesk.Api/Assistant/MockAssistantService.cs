using System.Globalization;
using System.Text;
using AgentDesk.Api.Contracts;
using AgentDesk.Api.Domain;
using AgentDesk.Api.Services;

namespace AgentDesk.Api.Assistant;

/// <summary>
/// Keyword-based assistant for local development and tests: no API key, no network, no cost.
/// It answers a few common questions (English or Turkish) from the real task data, so the
/// UI behaves like it will with Claude.
/// </summary>
public sealed class MockAssistantService(TaskService tasks) : IAssistantService
{
    private const int MaxListed = 10;

    private static readonly string[] OverdueWords = ["overdue", "late", "behind", "gecik", "geç kal", "süresi geç"];
    private static readonly string[] UrgentWords = ["urgent", "high priority", "important", "acil", "öncelik", "önemli"];
    private static readonly string[] WeekWords = ["this week", "next 7", "upcoming", "due soon", "bu hafta", "yaklaşan"];
    private static readonly string[] InProgressWords = ["in progress", "working on", "doing", "devam eden", "üzerinde çalış"];

    public async Task<AssistantReply> ReplyAsync(IReadOnlyList<ChatMessageDto> messages, CancellationToken ct)
    {
        var question = messages[^1].Content.ToLower(CultureInfo.InvariantCulture);
        var open = new[] { TaskItemStatus.Backlog, TaskItemStatus.Todo, TaskItemStatus.InProgress };

        if (ContainsAny(question, OverdueWords))
        {
            return await ListAsync("overdue work items", new ListTasksQuery { Overdue = true }, ct);
        }

        if (ContainsAny(question, UrgentWords))
        {
            return await ListAsync("open urgent or high-priority work items",
                new ListTasksQuery { Status = open, Priority = [TaskPriority.Urgent, TaskPriority.High], SortBy = TaskSortField.Priority },
                ct);
        }

        if (ContainsAny(question, WeekWords))
        {
            var today = tasks.Today;
            return await ListAsync("open work items due in the next 7 days",
                new ListTasksQuery { Status = open, DueFrom = today, DueTo = today.AddDays(7) }, ct);
        }

        if (ContainsAny(question, InProgressWords))
        {
            return await ListAsync("work items in progress",
                new ListTasksQuery { Status = [TaskItemStatus.InProgress] }, ct);
        }

        return await SummaryAsync(ct);
    }

    private async Task<AssistantReply> ListAsync(string what, ListTasksQuery filter, CancellationToken ct)
    {
        var query = filter with
        {
            PageSize = MaxListed,
            SortBy = filter.SortBy == TaskSortField.Priority ? TaskSortField.Priority : TaskSortField.DueDate,
            SortDir = filter.SortBy == TaskSortField.Priority ? SortDirection.Desc : SortDirection.Asc,
        };
        var page = await tasks.ListAsync(query, ct);

        if (page.TotalCount == 0)
        {
            return new AssistantReply($"Good news: you have no {what}.", []);
        }

        var text = new StringBuilder($"You have {page.TotalCount} {what}:\n");
        foreach (var t in page.Items)
        {
            text.Append($"\n• AD-{t.Id} {t.Title} ({Describe(t)})");
        }

        if (page.TotalCount > page.Items.Count)
        {
            text.Append($"\n\n…and {page.TotalCount - page.Items.Count} more.");
        }

        text.Append("\n\n(Mock mode: rule-based answer. Set Ai:Mode to Anthropic to use Claude.)");
        return new AssistantReply(text.ToString(), page.Items.Select(t => t.Id).ToArray());
    }

    private async Task<AssistantReply> SummaryAsync(CancellationToken ct)
    {
        var stats = await tasks.GetStatsAsync(ct);
        var parts = stats.ByStatus.Where(kv => kv.Value > 0).Select(kv => $"{kv.Value} {kv.Key}");

        var text =
            $"You have {stats.Total} work items ({string.Join(", ", parts)}). " +
            $"{stats.Overdue} overdue, {stats.DueNext7Days} due in the next 7 days.\n\n" +
            "In mock mode I can answer questions like:\n" +
            "• Which tasks are overdue?\n• What is urgent?\n• What is due this week?\n• What is in progress?";

        return new AssistantReply(text, []);
    }

    private static string Describe(TaskResponse t)
    {
        var bits = new List<string> { t.Status.ToString() };
        if (t.Priority != TaskPriority.None) bits.Add(t.Priority.ToString());
        if (t.DueDate is { } due) bits.Add("due " + due.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
        return string.Join(", ", bits);
    }

    private static bool ContainsAny(string text, string[] words) =>
        words.Any(w => text.Contains(w, StringComparison.Ordinal));
}
