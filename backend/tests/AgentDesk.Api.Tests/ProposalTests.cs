using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using AgentDesk.Api.Tests.Infrastructure;

namespace AgentDesk.Api.Tests;

/// <summary>
/// The assistant (Mock mode here) can only PROPOSE changes. They are applied only when the
/// user approves them, and the change is audit-logged with the proposal id.
/// </summary>
public sealed class ProposalTests(AgentDeskApiFactory factory) : IClassFixture<AgentDeskApiFactory>
{
    private readonly HttpClient _client = factory.CreateClient();
    private readonly string _tag = $"p{Guid.NewGuid():N}"[..13];

    [Fact]
    public async Task AskingToCreate_MakesAPendingProposal_AndChangesNothing()
    {
        var reply = await ChatAsync($"Create a task called {_tag} release notes");

        var proposal = Assert.Single(reply.GetProperty("proposals").EnumerateArray());
        Assert.Equal("Create", proposal.GetProperty("action").GetString());
        Assert.Equal("Pending", proposal.GetProperty("state").GetString());
        Assert.Equal($"{_tag} release notes", proposal.GetProperty("proposed").GetProperty("title").GetString());
        Assert.Equal(0, await CountTasksAsync(_tag));
    }

    [Fact]
    public async Task ApprovingACreate_CreatesTheTask_AndAuditsIt()
    {
        var proposalId = await ProposeAsync($"Create a task called {_tag} approved");

        var response = await DecideAsync(proposalId, "approve");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var approved = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Approved", approved.GetProperty("state").GetString());
        var taskId = approved.GetProperty("taskId").GetInt32();

        var audit = await _client.GetFromJsonAsync<JsonElement>($"/api/audit?taskId={taskId}");
        var entry = Assert.Single(audit.GetProperty("items").EnumerateArray());
        Assert.Equal("AiProposal", entry.GetProperty("source").GetString());
        Assert.Equal(proposalId, entry.GetProperty("proposalId").GetInt32());
    }

    [Fact]
    public async Task ApprovingTwice_Returns409()
    {
        var proposalId = await ProposeAsync($"Create a task called {_tag} twice");
        await DecideAsync(proposalId, "approve");

        var second = await DecideAsync(proposalId, "approve");

        Assert.Equal(HttpStatusCode.Conflict, second.StatusCode);
        Assert.Equal(1, await CountTasksAsync(_tag));
    }

    [Fact]
    public async Task RejectingAProposal_AppliesNothing()
    {
        var proposalId = await ProposeAsync($"Create a task called {_tag} rejected");

        var response = await DecideAsync(proposalId, "reject");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("Rejected", (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("state").GetString());
        Assert.Equal(0, await CountTasksAsync(_tag));
        Assert.Equal(HttpStatusCode.Conflict, (await DecideAsync(proposalId, "approve")).StatusCode);
    }

    [Fact]
    public async Task ApprovingMarkDone_UpdatesOnlyTheStatus()
    {
        var taskId = await CreateTaskAsync($"{_tag} finish me", "InProgress", "High");

        var proposalId = await ProposeAsync($"Mark AD-{taskId} as done");
        var pending = await GetProposalAsync(proposalId);
        Assert.Equal("Update", pending.GetProperty("action").GetString());
        Assert.Equal("InProgress", pending.GetProperty("current").GetProperty("status").GetString());
        Assert.Equal("Done", pending.GetProperty("proposed").GetProperty("status").GetString());

        Assert.Equal(HttpStatusCode.OK, (await DecideAsync(proposalId, "approve")).StatusCode);

        var task = await _client.GetFromJsonAsync<JsonElement>($"/api/tasks/{taskId}");
        Assert.Equal("Done", task.GetProperty("status").GetString());
        Assert.Equal("High", task.GetProperty("priority").GetString());
        Assert.Equal($"{_tag} finish me", task.GetProperty("title").GetString());
    }

    [Fact]
    public async Task ApprovingDelete_DeletesTheTask()
    {
        var taskId = await CreateTaskAsync($"{_tag} remove me", "Backlog", "None");
        var proposalId = await ProposeAsync($"Delete AD-{taskId}");

        Assert.Equal(HttpStatusCode.OK, (await DecideAsync(proposalId, "approve")).StatusCode);

        Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync($"/api/tasks/{taskId}")).StatusCode);
    }

    [Fact]
    public async Task ApprovingAfterTheTaskChanged_IsRejectedAsStale()
    {
        var taskId = await CreateTaskAsync($"{_tag} moving target", "Todo", "Low");
        var proposalId = await ProposeAsync($"Delete AD-{taskId}");

        // The user edits the task after the proposal was made.
        await _client.PutAsJsonAsync($"/api/tasks/{taskId}", new { title = $"{_tag} edited", status = "Todo", priority = "Low" });

        var response = await DecideAsync(proposalId, "approve");

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await _client.GetAsync($"/api/tasks/{taskId}")).StatusCode);
        Assert.Equal("Stale", (await GetProposalAsync(proposalId)).GetProperty("state").GetString());
    }

    [Fact]
    public async Task TurkishCommands_BecomeProposals()
    {
        var taskId = await CreateTaskAsync($"{_tag} türkçe", "Todo", "Low");

        var create = await GetProposalAsync(await ProposeAsync($"Yeni görev: {_tag} sunum hazırla"));
        var priority = await GetProposalAsync(await ProposeAsync($"AD-{taskId} önceliği acil olsun"));

        Assert.Equal($"{_tag} sunum hazırla", create.GetProperty("proposed").GetProperty("title").GetString());
        Assert.Equal("Urgent", priority.GetProperty("proposed").GetProperty("priority").GetString());
    }

    [Fact]
    public async Task ProposingForAMissingTask_MakesNoProposal()
    {
        var reply = await ChatAsync("Delete AD-999999");

        Assert.Empty(reply.GetProperty("proposals").EnumerateArray());
    }

    [Fact]
    public async Task PendingList_ContainsNewProposals()
    {
        var proposalId = await ProposeAsync($"Create a task called {_tag} listed");

        var pending = await _client.GetFromJsonAsync<JsonElement>("/api/proposals");

        Assert.Contains(pending.EnumerateArray(), p => p.GetProperty("id").GetInt32() == proposalId);
        Assert.All(pending.EnumerateArray(), p => Assert.Equal("Pending", p.GetProperty("state").GetString()));
    }

    [Fact]
    public async Task UnknownProposal_Returns404()
    {
        Assert.Equal(HttpStatusCode.NotFound, (await DecideAsync(999999, "approve")).StatusCode);
    }

    [Fact]
    public async Task Approve_RequiresJson_SoAPlainFormPostCantTriggerIt()
    {
        var proposalId = await ProposeAsync($"Create a task called {_tag} csrf");
        using var form = new FormUrlEncodedContent([]);

        var response = await _client.PostAsync($"/api/proposals/{proposalId}/approve", form);

        Assert.Equal(HttpStatusCode.UnsupportedMediaType, response.StatusCode);
        Assert.Equal(0, await CountTasksAsync(_tag));
    }

    // ---------- Helpers ----------

    private async Task<JsonElement> ChatAsync(string question)
    {
        var response = await _client.PostAsJsonAsync("/api/assistant/chat",
            new { messages = new[] { new { role = "user", content = question } } });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }

    private async Task<int> ProposeAsync(string question)
    {
        var reply = await ChatAsync(question);
        return Assert.Single(reply.GetProperty("proposals").EnumerateArray()).GetProperty("id").GetInt32();
    }

    private Task<HttpResponseMessage> DecideAsync(int proposalId, string decision) =>
        _client.PostAsync($"/api/proposals/{proposalId}/{decision}",
            new StringContent("{}", Encoding.UTF8, "application/json"));

    private Task<JsonElement> GetProposalAsync(int id) =>
        _client.GetFromJsonAsync<JsonElement>($"/api/proposals/{id}");

    private async Task<int> CreateTaskAsync(string title, string status, string priority)
    {
        var response = await _client.PostAsJsonAsync("/api/tasks", new { title, status, priority });
        return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt32();
    }

    private async Task<int> CountTasksAsync(string search)
    {
        var page = await _client.GetFromJsonAsync<JsonElement>($"/api/tasks?search={search}");
        return page.GetProperty("totalCount").GetInt32();
    }
}
