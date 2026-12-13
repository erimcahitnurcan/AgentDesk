using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using AgentDesk.Api.Tests.Infrastructure;

namespace AgentDesk.Api.Tests;

/// <summary>
/// Filtering, search and sorting on GET /api/tasks.
/// Every test tags its own tasks with a unique word and searches for it,
/// so tests sharing one database never see each other's data.
/// </summary>
public sealed class TasksQueryTests(AgentDeskApiFactory factory) : IClassFixture<AgentDeskApiFactory>
{
    private readonly HttpClient _client = factory.CreateClient();
    private readonly string _tag = $"t{Guid.NewGuid():N}"[..13];

    // ---------- Filters ----------

    [Fact]
    public async Task Filter_ByStatus_ReturnsOnlyMatchingTasks()
    {
        await CreateAsync("a", status: "Todo");
        await CreateAsync("b", status: "Done");

        var page = await ListAsync("status=Todo");

        Assert.Equal(["Todo"], page.Items.Select(t => t.Status));
        Assert.Equal(1, page.TotalCount);
    }

    [Fact]
    public async Task Filter_ByMultipleStatuses_ReturnsUnion()
    {
        await CreateAsync("a", status: "Todo");
        await CreateAsync("b", status: "InProgress");
        await CreateAsync("c", status: "Backlog");

        var page = await ListAsync("status=Todo&status=InProgress");

        Assert.Equal(["InProgress", "Todo"], page.Items.Select(t => t.Status).Order());
    }

    [Fact]
    public async Task Filter_ByPriority_ReturnsOnlyMatchingTasks()
    {
        await CreateAsync("a", priority: "High");
        await CreateAsync("b", priority: "Low");
        await CreateAsync("c", priority: "Urgent");

        var page = await ListAsync("priority=High&priority=Urgent");

        Assert.Equal(["High", "Urgent"], page.Items.Select(t => t.Priority).Order());
    }

    [Fact]
    public async Task Filter_ByDueDateRange_IsInclusiveAndExcludesTasksWithoutDueDate()
    {
        await CreateAsync("before", dueDate: "2027-03-09");
        await CreateAsync("start", dueDate: "2027-03-10");
        await CreateAsync("end", dueDate: "2027-03-20");
        await CreateAsync("after", dueDate: "2027-03-21");
        await CreateAsync("none");

        var page = await ListAsync("dueFrom=2027-03-10&dueTo=2027-03-20");

        Assert.Equal(["end", "start"], page.Items.Select(t => Suffix(t.Title)).Order());
    }

    [Fact]
    public async Task Filter_Overdue_ReturnsPastDueTasksThatAreStillOpen()
    {
        await CreateAsync("late-open", status: "Todo", dueDate: "2001-01-01");
        await CreateAsync("late-done", status: "Done", dueDate: "2001-01-01");
        await CreateAsync("late-cancelled", status: "Cancelled", dueDate: "2001-01-01");
        await CreateAsync("future", status: "Todo", dueDate: "2099-01-01");
        await CreateAsync("no-due", status: "Todo");

        var page = await ListAsync("overdue=true");

        Assert.Equal(["late-open"], page.Items.Select(t => Suffix(t.Title)));
    }

    [Fact]
    public async Task Filters_CombineWithAnd()
    {
        await CreateAsync("match", status: "Todo", priority: "High");
        await CreateAsync("wrong-priority", status: "Todo", priority: "Low");
        await CreateAsync("wrong-status", status: "Done", priority: "High");

        var page = await ListAsync("status=Todo&priority=High");

        Assert.Equal(["match"], page.Items.Select(t => Suffix(t.Title)));
    }

    // ---------- Search ----------

    [Fact]
    public async Task Search_IsCaseInsensitive()
    {
        await CreateAsync("Redesign Modal");

        var page = await _client.GetFromJsonAsync<PagedDto>(
            $"/api/tasks?search={_tag.ToUpperInvariant()}%20redesign", Json);

        Assert.NotNull(page);
        Assert.Single(page.Items);
    }

    [Fact]
    public async Task Search_MatchesDescription()
    {
        var needle = $"n{Guid.NewGuid():N}"[..13];
        await CreateAsync("has-needle", description: $"Mentions {needle} in the body");
        await CreateAsync("no-needle", description: "Nothing here");

        var page = await _client.GetFromJsonAsync<PagedDto>($"/api/tasks?search={needle}", Json);

        Assert.NotNull(page);
        Assert.Equal(["has-needle"], page.Items.Select(t => Suffix(t.Title)));
    }

    [Fact]
    public async Task Search_TreatsWildcardCharactersLiterally()
    {
        await CreateAsync("100% done");
        await CreateAsync("100 items");

        // %25 = "%", which must not act as a LIKE wildcard.
        var page = await _client.GetFromJsonAsync<PagedDto>($"/api/tasks?search={_tag}%20100%25", Json);

        Assert.NotNull(page);
        Assert.Equal(["100% done"], page.Items.Select(t => Suffix(t.Title)));
    }

    // ---------- Sorting ----------

    [Fact]
    public async Task Sort_ByPriorityDescending_UsesBusinessOrderNotAlphabetical()
    {
        await CreateAsync("low", priority: "Low");
        await CreateAsync("urgent", priority: "Urgent");
        await CreateAsync("none", priority: "None");
        await CreateAsync("high", priority: "High");
        await CreateAsync("medium", priority: "Medium");

        var page = await ListAsync("sortBy=Priority&sortDir=Desc");

        Assert.Equal(["Urgent", "High", "Medium", "Low", "None"], page.Items.Select(t => t.Priority));
    }

    [Fact]
    public async Task Sort_ByDueDateAscending_PutsTasksWithoutDueDateLast()
    {
        await CreateAsync("none");
        await CreateAsync("later", dueDate: "2027-05-02");
        await CreateAsync("sooner", dueDate: "2027-05-01");

        var page = await ListAsync("sortBy=DueDate&sortDir=Asc");

        Assert.Equal(["sooner", "later", "none"], page.Items.Select(t => Suffix(t.Title)));
    }

    [Fact]
    public async Task Sort_ByTitleDescending()
    {
        await CreateAsync("apple");
        await CreateAsync("cherry");
        await CreateAsync("banana");

        var page = await ListAsync("sortBy=Title&sortDir=Desc");

        Assert.Equal(["cherry", "banana", "apple"], page.Items.Select(t => Suffix(t.Title)));
    }

    [Fact]
    public async Task Sort_DefaultsToNewestFirst()
    {
        await CreateAsync("first");
        await CreateAsync("second");

        var page = await ListAsync("");

        Assert.Equal(["second", "first"], page.Items.Select(t => Suffix(t.Title)));
    }

    // ---------- Invalid input ----------

    [Theory]
    [InlineData("status=Whatever")]
    [InlineData("priority=99")]
    [InlineData("sortBy=Password")]
    [InlineData("sortDir=Sideways")]
    [InlineData("dueFrom=2027-03-20&dueTo=2027-03-10")]
    [InlineData("dueFrom=not-a-date")]
    public async Task List_WithInvalidQuery_Returns400(string query)
    {
        var response = await _client.GetAsync($"/api/tasks?{query}");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task List_WithTooLongSearch_Returns400()
    {
        var response = await _client.GetAsync($"/api/tasks?search={new string('x', 101)}");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    // ---------- Helpers ----------

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private async Task CreateAsync(
        string name, string? status = null, string? priority = null, string? dueDate = null, string? description = null)
    {
        var body = new Dictionary<string, object?> { ["title"] = $"{_tag} {name}" };
        if (status is not null) body["status"] = status;
        if (priority is not null) body["priority"] = priority;
        if (dueDate is not null) body["dueDate"] = dueDate;
        if (description is not null) body["description"] = description;

        var response = await _client.PostAsJsonAsync("/api/tasks", body);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    /// <summary>Lists only this test's tasks (search = tag) plus the given extra query.</summary>
    private async Task<PagedDto> ListAsync(string extraQuery)
    {
        var url = $"/api/tasks?search={_tag}&pageSize=100" + (extraQuery.Length > 0 ? "&" + extraQuery : "");
        var response = await _client.GetAsync(url);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var page = await response.Content.ReadFromJsonAsync<PagedDto>(Json);
        Assert.NotNull(page);
        return page;
    }

    private string Suffix(string title) => title[(_tag.Length + 1)..];

    private sealed record TaskDto(int Id, string Title, string? Description, string Status, string Priority, DateOnly? DueDate);

    private sealed record PagedDto(IReadOnlyList<TaskDto> Items, int Page, int PageSize, int TotalCount);
}
