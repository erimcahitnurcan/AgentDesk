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
public sealed partial class MockAssistantService(TaskService tasks, ProposalService proposals) : IAssistantService
{
    private const int MaxListed = 10;
    private const string Source = "Mock";

    private static readonly string[] OverdueWords = ["overdue", "late", "behind", "gecik", "geç kal", "süresi geç"];
    private static readonly string[] UrgentWords = ["urgent", "high priority", "important", "acil", "öncelik", "önemli"];
    private static readonly string[] WeekWords = ["this week", "next 7", "upcoming", "due soon", "bu hafta", "yaklaşan"];
    private static readonly string[] InProgressWords = ["in progress", "working on", "doing", "devam eden", "üzerinde çalış"];

    public async Task<AssistantReply> ReplyAsync(IReadOnlyList<ChatMessageDto> messages, CancellationToken ct)
    {
        var original = messages[^1].Content.Trim();
        if (await TryProposeAsync(original, ct) is { } proposalReply)
        {
            return proposalReply;
        }

        var question = original.ToLower(CultureInfo.InvariantCulture);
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

    // ---------- Write requests become proposals (never direct changes) ----------

    private async Task<AssistantReply?> TryProposeAsync(string text, CancellationToken ct)
    {
        ProposalResult result;

        var create = CreateEnglish().Match(text);
        if (!create.Success)
        {
            create = CreateTurkish().Match(text);
        }

        if (create.Success)
        {
            result = await proposals.ProposeCreateAsync(
                create.Groups["title"].Value, null, null, null, null, "You asked me to create it.", Source, ct);
        }
        else if (DeleteTask().Match(text) is { Success: true } delete)
        {
            result = await proposals.ProposeDeleteAsync(TaskId(delete), "You asked me to delete it.", Source, ct);
        }
        else if (MarkDone().Match(text) is { Success: true } done)
        {
            result = await proposals.ProposeUpdateAsync(
                TaskId(done), new TaskPatch { Status = TaskItemStatus.Done }, "You asked me to mark it as done.", Source, ct);
        }
        else if (SetPriority().Match(text) is { Success: true } priority)
        {
            result = await proposals.ProposeUpdateAsync(
                TaskId(priority), new TaskPatch { Priority = ParsePriority(priority.Groups["p"].Value) },
                "You asked me to change its priority.", Source, ct);
        }
        else
        {
            return null;
        }

        if (result.Proposal is not { } proposal)
        {
            return new AssistantReply($"I couldn't propose that: {result.Error}", []);
        }

        var text2 =
            $"I proposed {Describe(proposal)}.\n\n" +
            "Nothing has changed yet: review it below and approve or reject it.\n\n" +
            "(Mock mode: rule-based answer. Set Ai:Mode to Anthropic to use Claude.)";
        return new AssistantReply(text2, proposal.TaskId is { } id ? [id] : []) { Proposals = [proposal] };
    }

    private static string Describe(ProposalResponse p) => p.Action switch
    {
        ProposalAction.Create => $"creating \"{p.Proposed!.Title}\"",
        ProposalAction.Delete => $"deleting AD-{p.TaskId} {p.Current?.Title}",
        _ => $"changing AD-{p.TaskId} {p.Current?.Title}",
    };

    private static int TaskId(System.Text.RegularExpressions.Match match) =>
        int.TryParse(match.Groups["id"].Value, out var id) ? id : 0;

    private static TaskPriority ParsePriority(string word) => word.ToLower(CultureInfo.InvariantCulture) switch
    {
        "urgent" or "acil" => TaskPriority.Urgent,
        "high" or "yüksek" => TaskPriority.High,
        "medium" or "orta" => TaskPriority.Medium,
        "low" or "düşük" => TaskPriority.Low,
        _ => TaskPriority.None,
    };

    private const System.Text.RegularExpressions.RegexOptions Opts =
        System.Text.RegularExpressions.RegexOptions.IgnoreCase | System.Text.RegularExpressions.RegexOptions.CultureInvariant;

    // "Create a task called Write release notes", "add task: Fix login"
    [System.Text.RegularExpressions.GeneratedRegex(
        @"^(?:please\s+)?(?:create|add|make)\s+(?:a\s+|an\s+|new\s+)*(?:task|work item|todo)\b\s*(?:called|named|titled)?\s*[:\-]?\s*[""“]?(?<title>[^""”]+?)[""”]?\s*[.!]?$", Opts)]
    private static partial System.Text.RegularExpressions.Regex CreateEnglish();

    // "Yeni görev: Sunum hazırla", "görev ekle: Sunum hazırla"
    [System.Text.RegularExpressions.GeneratedRegex(
        @"^(?:yeni\s+görev|görev\s+(?:ekle|oluştur))\s*[:\-]\s*(?<title>.+?)\s*[.!]?$", Opts)]
    private static partial System.Text.RegularExpressions.Regex CreateTurkish();

    // "Delete AD-12", "AD-12'yi sil"
    [System.Text.RegularExpressions.GeneratedRegex(@"\b(?:delete|remove)\b.*?\bAD-(?<id>\d{1,9})\b|\bAD-(?<id>\d{1,9})\b.*\bsil", Opts)]
    private static partial System.Text.RegularExpressions.Regex DeleteTask();

    // "Mark AD-12 as done", "complete AD-12", "AD-12 tamamlandı"
    [System.Text.RegularExpressions.GeneratedRegex(
        @"\b(?:mark|set|move)\s+AD-(?<id>\d{1,9})\b.*\b(?:done|complete|completed|finished)\b|\b(?:complete|finish|close)\s+AD-(?<id>\d{1,9})\b|\bAD-(?<id>\d{1,9})\b.*(?:tamamla|bitti|bitir)", Opts)]
    private static partial System.Text.RegularExpressions.Regex MarkDone();

    // "Set AD-12 priority to high", "AD-12 önceliği acil olsun"
    [System.Text.RegularExpressions.GeneratedRegex(
        @"\bAD-(?<id>\d{1,9})\b.*\b(?:priority|önceli\w*)\b.*?\b(?<p>urgent|high|medium|low|acil|yüksek|orta|düşük)\b|\b(?:priority|önceli\w*)\b.*\bAD-(?<id>\d{1,9})\b.*?\b(?<p>urgent|high|medium|low|acil|yüksek|orta|düşük)\b", Opts)]
    private static partial System.Text.RegularExpressions.Regex SetPriority();
}
