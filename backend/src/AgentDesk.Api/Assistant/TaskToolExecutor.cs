using System.ComponentModel.DataAnnotations;
using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using AgentDesk.Api.Contracts;
using AgentDesk.Api.Domain;
using AgentDesk.Api.Services;

namespace AgentDesk.Api.Assistant;

/// <summary>Definition of a tool the model may call (provider-neutral; the Claude service converts it).</summary>
public sealed record ToolSpec(string Name, string Description, Dictionary<string, JsonElement> Properties);

/// <summary>
/// Executes the assistant's tools. Security model: the model can READ tasks and can PROPOSE
/// changes, but nothing here changes a task. A proposal is applied only when the user approves
/// it (ProposalsController). Every input is validated in code (never trusted because "the model
/// sent it"), results are capped, and proposals per request are limited. Treat every input as
/// attacker-controlled: task titles can carry prompt injection.
/// One instance per HTTP request (scoped), so <see cref="Proposals"/> holds this request's proposals.
/// </summary>
public sealed class TaskToolExecutor(TaskService tasks, ProposalService proposalService)
{
    public const int MaxResults = 25;
    public const int MaxProposalsPerRequest = 5;
    public const string Source = "Claude";
    private const int DescriptionPreviewLength = 280;

    private readonly List<ProposalResponse> _proposals = [];

    /// <summary>Proposals made during this request, returned to the UI with the reply.</summary>
    public IReadOnlyList<ProposalResponse> Proposals => _proposals;

    public static readonly IReadOnlyList<ToolSpec> Tools =
    [
        new(
            "search_tasks",
            "Search the user's work items. All filters are optional and combine with AND. " +
            "Returns at most 25 tasks plus the total match count. Use it whenever the answer depends on task data.",
            new Dictionary<string, JsonElement>
            {
                ["search"] = Schema(new { type = "string", maxLength = ListTasksQuery.MaxSearchLength, description = "Text to find in title or description (case-insensitive)." }),
                ["status"] = Schema(new { type = "array", items = new { type = "string", @enum = Enum.GetNames<TaskItemStatus>() }, description = "Match any of these statuses." }),
                ["priority"] = Schema(new { type = "array", items = new { type = "string", @enum = Enum.GetNames<TaskPriority>() }, description = "Match any of these priorities." }),
                ["overdue"] = Schema(new { type = "boolean", description = "Only tasks past their due date that are not Done or Cancelled." }),
                ["due_from"] = Schema(new { type = "string", format = "date", description = "Inclusive lower bound on due date, YYYY-MM-DD." }),
                ["due_to"] = Schema(new { type = "string", format = "date", description = "Inclusive upper bound on due date, YYYY-MM-DD." }),
                ["sort_by"] = Schema(new { type = "string", @enum = Enum.GetNames<TaskSortField>() }),
                ["sort_dir"] = Schema(new { type = "string", @enum = Enum.GetNames<SortDirection>() }),
                ["limit"] = Schema(new { type = "integer", minimum = 1, maximum = MaxResults }),
            }),
        new(
            "get_board_stats",
            "Counts of work items by status, plus how many are overdue and how many open items are due in the next 7 days.",
            []),
        new(
            "propose_create_task",
            "Propose a new work item. This does NOT create it: the user sees the proposal and approves or rejects it. " +
            "Use it only when the user asks for a task to be created.",
            TaskFields(includeTaskId: false)),
        new(
            "propose_update_task",
            "Propose changes to an existing work item. Only send the fields that should change; the rest stay as they are. " +
            "Send due_date as null to clear it. This does NOT change the task: the user approves or rejects the proposal.",
            TaskFields(includeTaskId: true)),
        new(
            "propose_delete_task",
            "Propose deleting a work item. This does NOT delete it: the user approves or rejects the proposal.",
            new Dictionary<string, JsonElement>
            {
                ["task_id"] = Schema(new { type = "integer", description = "Numeric id, e.g. 12 for AD-12." }),
                ["reason"] = Schema(new { type = "string", maxLength = TaskProposal.ReasonMaxLength, description = "One sentence the user will see." }),
            }),
    ];

    private static Dictionary<string, JsonElement> TaskFields(bool includeTaskId)
    {
        var fields = new Dictionary<string, JsonElement>();
        if (includeTaskId)
        {
            fields["task_id"] = Schema(new { type = "integer", description = "Numeric id, e.g. 12 for AD-12." });
        }

        fields["title"] = Schema(new { type = "string", maxLength = TaskItem.TitleMaxLength });
        fields["description"] = Schema(new { type = "string", maxLength = TaskItem.DescriptionMaxLength });
        fields["status"] = Schema(new { type = "string", @enum = Enum.GetNames<TaskItemStatus>() });
        fields["priority"] = Schema(new { type = "string", @enum = Enum.GetNames<TaskPriority>() });
        fields["due_date"] = Schema(new { type = new[] { "string", "null" }, format = "date", description = "YYYY-MM-DD" });
        fields["reason"] = Schema(new { type = "string", maxLength = TaskProposal.ReasonMaxLength, description = "One sentence the user will see." });
        return fields;
    }

    public static IReadOnlyList<string> ToolNames { get; } = Tools.Select(t => t.Name).ToArray();

    private static readonly JsonSerializerOptions ResultJson = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
    };

    public async Task<ToolResult> ExecuteAsync(
        string name, IReadOnlyDictionary<string, JsonElement> input, CancellationToken ct)
    {
        try
        {
            return name switch
            {
                "search_tasks" => await SearchTasksAsync(input, ct),
                "get_board_stats" => await GetBoardStatsAsync(ct),
                "propose_create_task" or "propose_update_task" or "propose_delete_task" => await ProposeAsync(name, input, ct),
                _ => ToolResult.Error($"Unknown tool '{name}'."),
            };
        }
        catch (InvalidToolInputException ex)
        {
            return ToolResult.Error(ex.Message);
        }
    }

    private async Task<ToolResult> ProposeAsync(string name, IReadOnlyDictionary<string, JsonElement> input, CancellationToken ct)
    {
        if (_proposals.Count >= MaxProposalsPerRequest)
        {
            return ToolResult.Error($"At most {MaxProposalsPerRequest} proposals per message. Tell the user to review these first.");
        }

        var reason = GetString(input, "reason");
        var result = name switch
        {
            "propose_create_task" => await proposalService.ProposeCreateAsync(
                GetString(input, "title"), GetString(input, "description"),
                GetEnum<TaskItemStatus>(input, "status"), GetEnum<TaskPriority>(input, "priority"),
                GetDate(input, "due_date"), reason, Source, ct),

            "propose_update_task" => await proposalService.ProposeUpdateAsync(
                RequireTaskId(input),
                new TaskPatch
                {
                    Title = GetString(input, "title"),
                    SetDescription = input.ContainsKey("description"),
                    Description = GetString(input, "description"),
                    Status = GetEnum<TaskItemStatus>(input, "status"),
                    Priority = GetEnum<TaskPriority>(input, "priority"),
                    SetDueDate = input.ContainsKey("due_date"),
                    DueDate = GetDate(input, "due_date"),
                },
                reason, Source, ct),

            _ => await proposalService.ProposeDeleteAsync(RequireTaskId(input), reason, Source, ct),
        };

        if (result.Proposal is not { } proposal)
        {
            return ToolResult.Error(result.Error!);
        }

        _proposals.Add(proposal);
        var json = JsonSerializer.Serialize(new
        {
            proposal_id = proposal.Id,
            state = "Pending",
            note = "Not applied. The user must approve it in the assistant panel; tell them it is waiting for review.",
        });
        return new ToolResult(json, false, proposal.TaskId is { } id ? [id] : []);
    }

    private static int RequireTaskId(IReadOnlyDictionary<string, JsonElement> input) =>
        GetInt(input, "task_id") ?? throw Invalid("task_id", "the numeric id of an existing task");

    private async Task<ToolResult> SearchTasksAsync(IReadOnlyDictionary<string, JsonElement> input, CancellationToken ct)
    {
        var limit = Math.Clamp(GetInt(input, "limit") ?? 10, 1, MaxResults);
        var query = new ListTasksQuery
        {
            Page = 1,
            PageSize = limit,
            Search = GetString(input, "search"),
            Status = GetEnumArray<TaskItemStatus>(input, "status"),
            Priority = GetEnumArray<TaskPriority>(input, "priority"),
            Overdue = GetBool(input, "overdue") ?? false,
            DueFrom = GetDate(input, "due_from"),
            DueTo = GetDate(input, "due_to"),
            SortBy = GetEnum<TaskSortField>(input, "sort_by") ?? TaskSortField.DueDate,
            SortDir = GetEnum<SortDirection>(input, "sort_dir") ?? SortDirection.Asc,
        };

        // Same validation as the HTTP endpoint (search length, date range, page bounds).
        var errors = new List<ValidationResult>();
        if (!Validator.TryValidateObject(query, new ValidationContext(query), errors, validateAllProperties: true))
        {
            return ToolResult.Error(string.Join(" ", errors.Select(e => e.ErrorMessage)));
        }

        var page = await tasks.ListAsync(query, ct);
        var today = tasks.Today;
        var items = page.Items.Select(t => new
        {
            id = t.Id,
            key = $"AD-{t.Id}",
            title = t.Title,
            status = t.Status,
            priority = t.Priority,
            dueDate = t.DueDate,
            overdue = t.DueDate < today && t.Status is not (TaskItemStatus.Done or TaskItemStatus.Cancelled),
            description = Preview(t.Description),
        }).ToList();

        var json = JsonSerializer.Serialize(new { total = page.TotalCount, tasks = items }, ResultJson);
        return new ToolResult(json, false, items.Select(i => i.id).ToArray());
    }

    private async Task<ToolResult> GetBoardStatsAsync(CancellationToken ct)
    {
        var stats = await tasks.GetStatsAsync(ct);
        return new ToolResult(JsonSerializer.Serialize(stats, ResultJson), false, []);
    }

    // ---------- Input parsing: strict, typed, never trusting the model ----------

    private static string? GetString(IReadOnlyDictionary<string, JsonElement> input, string key) =>
        input.TryGetValue(key, out var v) && v.ValueKind != JsonValueKind.Null
            ? v.ValueKind == JsonValueKind.String ? v.GetString() : throw Invalid(key, "a string")
            : null;

    private static bool? GetBool(IReadOnlyDictionary<string, JsonElement> input, string key) =>
        input.TryGetValue(key, out var v) && v.ValueKind != JsonValueKind.Null
            ? v.ValueKind is JsonValueKind.True or JsonValueKind.False ? v.GetBoolean() : throw Invalid(key, "a boolean")
            : null;

    private static int? GetInt(IReadOnlyDictionary<string, JsonElement> input, string key) =>
        input.TryGetValue(key, out var v) && v.ValueKind != JsonValueKind.Null
            ? v.ValueKind == JsonValueKind.Number && v.TryGetInt32(out var i) ? i : throw Invalid(key, "an integer")
            : null;

    private static DateOnly? GetDate(IReadOnlyDictionary<string, JsonElement> input, string key)
    {
        var text = GetString(input, key);
        if (text is null) return null;
        return DateOnly.TryParseExact(text, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date)
            ? date
            : throw Invalid(key, "a date in YYYY-MM-DD format");
    }

    private static T? GetEnum<T>(IReadOnlyDictionary<string, JsonElement> input, string key) where T : struct, Enum
    {
        var text = GetString(input, key);
        return text is null ? null : ParseEnum<T>(text, key);
    }

    private static T[]? GetEnumArray<T>(IReadOnlyDictionary<string, JsonElement> input, string key) where T : struct, Enum
    {
        if (!input.TryGetValue(key, out var v) || v.ValueKind == JsonValueKind.Null) return null;
        if (v.ValueKind != JsonValueKind.Array) throw Invalid(key, "an array of strings");

        return v.EnumerateArray()
            .Select(e => e.ValueKind == JsonValueKind.String ? ParseEnum<T>(e.GetString()!, key) : throw Invalid(key, "an array of strings"))
            .Distinct()
            .ToArray();
    }

    /// <summary>Names only: rejects numbers ("99") and unknown names.</summary>
    private static T ParseEnum<T>(string text, string key) where T : struct, Enum =>
        Enum.GetNames<T>().FirstOrDefault(n => string.Equals(n, text, StringComparison.OrdinalIgnoreCase)) is { } name
            ? Enum.Parse<T>(name)
            : throw Invalid(key, $"one of {string.Join(", ", Enum.GetNames<T>())}");

    private static InvalidToolInputException Invalid(string key, string expected) =>
        new($"Invalid '{key}': expected {expected}.");

    private static string? Preview(string? description) =>
        description is null || description.Length <= DescriptionPreviewLength
            ? description
            : description[..DescriptionPreviewLength] + "…";

    private static JsonElement Schema(object value) => JsonSerializer.SerializeToElement(value);

    private sealed class InvalidToolInputException(string message) : Exception(message);
}
