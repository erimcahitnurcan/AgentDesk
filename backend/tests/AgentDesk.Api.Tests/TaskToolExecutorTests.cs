using System.Net.Http.Json;
using System.Text.Json;
using AgentDesk.Api.Assistant;
using AgentDesk.Api.Tests.Infrastructure;
using Microsoft.Extensions.DependencyInjection;

namespace AgentDesk.Api.Tests;

/// <summary>
/// The read-only tools Claude can call. Tested directly (no model involved):
/// whatever input the model sends, the executor must validate it and only ever read.
/// </summary>
public sealed class TaskToolExecutorTests(AgentDeskApiFactory factory) : IClassFixture<AgentDeskApiFactory>
{
    private readonly string _tag = $"x{Guid.NewGuid():N}"[..13];

    [Fact]
    public async Task SearchTasks_AppliesFiltersAndReturnsCompactJson()
    {
        var id = await CreateTaskAsync($"{_tag} match", "Todo", "High");
        await CreateTaskAsync($"{_tag} other", "Done", "Low");

        var result = await ExecuteAsync("search_tasks", $$"""{"search":"{{_tag}}","status":["Todo"],"priority":["High"]}""");

        Assert.False(result.IsError);
        using var doc = JsonDocument.Parse(result.Content);
        var tasks = doc.RootElement.GetProperty("tasks");
        Assert.Equal(1, tasks.GetArrayLength());
        Assert.Equal(id, tasks[0].GetProperty("id").GetInt32());
        Assert.Equal("AD-" + id, tasks[0].GetProperty("key").GetString());
        Assert.Equal(1, doc.RootElement.GetProperty("total").GetInt32());
    }

    [Fact]
    public async Task SearchTasks_CapsTheLimit()
    {
        var result = await ExecuteAsync("search_tasks", """{"limit":5000}""");

        Assert.False(result.IsError);
        using var doc = JsonDocument.Parse(result.Content);
        Assert.True(doc.RootElement.GetProperty("tasks").GetArrayLength() <= TaskToolExecutor.MaxResults);
    }

    [Theory]
    [InlineData("""{"status":["Hacked"]}""")]
    [InlineData("""{"priority":"High"}""")]
    [InlineData("""{"due_from":"yesterday"}""")]
    [InlineData("""{"due_from":"2027-02-01","due_to":"2027-01-01"}""")]
    [InlineData("""{"sort_by":"Password"}""")]
    public async Task SearchTasks_WithInvalidInput_ReturnsToolError(string input)
    {
        var result = await ExecuteAsync("search_tasks", input);

        Assert.True(result.IsError);
    }

    [Fact]
    public async Task GetBoardStats_CountsTasksByStatus()
    {
        await CreateTaskAsync($"{_tag} stats", "InProgress", "None");

        var result = await ExecuteAsync("get_board_stats", "{}");

        Assert.False(result.IsError);
        using var doc = JsonDocument.Parse(result.Content);
        Assert.True(doc.RootElement.GetProperty("byStatus").GetProperty("InProgress").GetInt32() >= 1);
        Assert.True(doc.RootElement.TryGetProperty("overdue", out _));
    }

    [Fact]
    public async Task UnknownTool_ReturnsToolError()
    {
        var result = await ExecuteAsync("delete_all_tasks", "{}");

        Assert.True(result.IsError);
    }

    [Fact]
    public void Catalog_HasReadToolsAndProposalsButNoDirectWrites()
    {
        Assert.Equal(
            ["get_board_stats", "propose_create_task", "propose_delete_task", "propose_update_task", "search_tasks"],
            TaskToolExecutor.ToolNames.Order());
    }

    [Fact]
    public async Task ProposeCreate_StoresAPendingProposal_AndCreatesNoTask()
    {
        var result = await ExecuteAsync("propose_create_task",
            $$"""{"title":"{{_tag}} proposed","priority":"High","due_date":"2027-03-01","reason":"You asked for it"}""");

        Assert.False(result.IsError, result.Content);
        using var doc = JsonDocument.Parse(result.Content);
        var proposalId = doc.RootElement.GetProperty("proposal_id").GetInt32();

        var client = factory.CreateClient();
        var proposal = await client.GetFromJsonAsync<JsonElement>($"/api/proposals/{proposalId}");
        Assert.Equal("Pending", proposal.GetProperty("state").GetString());
        Assert.Equal("Claude", proposal.GetProperty("source").GetString());
        Assert.Equal("High", proposal.GetProperty("proposed").GetProperty("priority").GetString());
        Assert.Equal("Backlog", proposal.GetProperty("proposed").GetProperty("status").GetString());

        var tasks = await client.GetFromJsonAsync<JsonElement>($"/api/tasks?search={_tag}");
        Assert.Equal(0, tasks.GetProperty("totalCount").GetInt32());
    }

    [Fact]
    public async Task ProposeUpdate_KeepsFieldsTheModelDidNotMention()
    {
        var id = await CreateTaskAsync($"{_tag} partial", "Todo", "Low");

        var result = await ExecuteAsync("propose_update_task", $$"""{"task_id":{{id}},"priority":"Urgent"}""");

        Assert.False(result.IsError, result.Content);
        var proposalId = JsonDocument.Parse(result.Content).RootElement.GetProperty("proposal_id").GetInt32();
        var proposed = (await factory.CreateClient().GetFromJsonAsync<JsonElement>($"/api/proposals/{proposalId}"))
            .GetProperty("proposed");
        Assert.Equal($"{_tag} partial", proposed.GetProperty("title").GetString());
        Assert.Equal("Todo", proposed.GetProperty("status").GetString());
        Assert.Equal("Urgent", proposed.GetProperty("priority").GetString());
    }

    [Theory]
    [InlineData("propose_create_task", """{"reason":"no title"}""")]
    [InlineData("propose_create_task", """{"title":"   "}""")]
    [InlineData("propose_create_task", """{"title":"ok","status":"Hacked"}""")]
    [InlineData("propose_update_task", """{"task_id":999999,"status":"Done"}""")]
    [InlineData("propose_update_task", """{"status":"Done"}""")]
    [InlineData("propose_update_task", """{"task_id":"1; DROP TABLE Tasks","status":"Done"}""")]
    [InlineData("propose_delete_task", """{"task_id":999999}""")]
    public async Task ProposeTools_RejectInvalidInput(string tool, string input)
    {
        var result = await ExecuteAsync(tool, input);

        Assert.True(result.IsError);
    }

    [Fact]
    public async Task ProposeCreate_RejectsOverlongTitle()
    {
        var result = await ExecuteAsync("propose_create_task", $$"""{"title":"{{new string('x', 201)}}"}""");

        Assert.True(result.IsError);
    }

    [Fact]
    public async Task ProposalsPerRequest_AreCapped()
    {
        using var scope = factory.Services.CreateScope();
        var executor = scope.ServiceProvider.GetRequiredService<TaskToolExecutor>();
        var input = JsonSerializer.Deserialize<Dictionary<string, JsonElement>>($$"""{"title":"{{_tag}} cap"}""")!;

        var results = new List<ToolResult>();
        for (var i = 0; i <= TaskToolExecutor.MaxProposalsPerRequest; i++)
        {
            results.Add(await executor.ExecuteAsync("propose_create_task", input, CancellationToken.None));
        }

        Assert.All(results.SkipLast(1), r => Assert.False(r.IsError));
        Assert.True(results[^1].IsError);
        Assert.Equal(TaskToolExecutor.MaxProposalsPerRequest, executor.Proposals.Count);
    }

    // ---------- Helpers ----------

    private async Task<ToolResult> ExecuteAsync(string tool, string inputJson)
    {
        using var scope = factory.Services.CreateScope();
        var executor = scope.ServiceProvider.GetRequiredService<TaskToolExecutor>();
        var input = JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(inputJson)!;
        return await executor.ExecuteAsync(tool, input, CancellationToken.None);
    }

    private async Task<int> CreateTaskAsync(string title, string status, string priority)
    {
        var client = factory.CreateClient();
        var response = await client.PostAsJsonAsync("/api/tasks", new { title, status, priority });
        var created = await response.Content.ReadFromJsonAsync<JsonElement>();
        return created.GetProperty("id").GetInt32();
    }
}
