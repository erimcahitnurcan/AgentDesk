using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using AgentDesk.Api.Tests.Infrastructure;

namespace AgentDesk.Api.Tests;

/// <summary>Every task change is audit-logged, whoever makes it.</summary>
public sealed class AuditLogTests(AgentDeskApiFactory factory) : IClassFixture<AgentDeskApiFactory>
{
    private readonly HttpClient _client = factory.CreateClient();

    [Fact]
    public async Task CreatingATask_WritesACreatedEntry()
    {
        var id = await CreateAsync("Audit me", "Todo", "High");

        var entries = await AuditForAsync(id);

        var entry = Assert.Single(entries);
        Assert.Equal("Created", entry.GetProperty("action").GetString());
        Assert.Equal("User", entry.GetProperty("source").GetString());
        Assert.Equal("Audit me", entry.GetProperty("taskTitle").GetString());
        Assert.Contains(Changes(entry), c => c.Field == "title" && c.To == "Audit me" && c.From is null);
        Assert.Contains(Changes(entry), c => c.Field == "priority" && c.To == "High");
    }

    [Fact]
    public async Task UpdatingATask_RecordsOnlyChangedFields()
    {
        var id = await CreateAsync("Before", "Todo", "Low");

        var response = await _client.PutAsJsonAsync($"/api/tasks/{id}",
            new { title = "After", status = "Todo", priority = "Low" });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var entries = await AuditForAsync(id);
        var update = entries.First(); // newest first
        Assert.Equal("Updated", update.GetProperty("action").GetString());
        var change = Assert.Single(Changes(update));
        Assert.Equal(("title", "Before", "After"), (change.Field, change.From, change.To));
    }

    [Fact]
    public async Task UpdatingWithoutChanges_WritesNoEntry()
    {
        var id = await CreateAsync("Same", "Todo", "Low");

        await _client.PutAsJsonAsync($"/api/tasks/{id}", new { title = "Same", status = "Todo", priority = "Low" });

        Assert.Single(await AuditForAsync(id));
    }

    [Fact]
    public async Task DeletingATask_KeepsItsHistory()
    {
        var id = await CreateAsync("Doomed", "Backlog", "None");

        var response = await _client.DeleteAsync($"/api/tasks/{id}");
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);

        var entries = await AuditForAsync(id);
        Assert.Equal(["Deleted", "Created"], entries.Select(e => e.GetProperty("action").GetString()));
        Assert.Equal("Doomed", entries[0].GetProperty("taskTitle").GetString());
    }

    [Fact]
    public async Task AuditLog_IsPagedAndNewestFirst()
    {
        await CreateAsync("Paging one", "Todo", "None");
        await CreateAsync("Paging two", "Todo", "None");

        var page = await _client.GetFromJsonAsync<JsonElement>("/api/audit?page=1&pageSize=1");

        Assert.Equal(1, page.GetProperty("items").GetArrayLength());
        Assert.True(page.GetProperty("totalCount").GetInt32() >= 2);
        Assert.Equal("Paging two", page.GetProperty("items")[0].GetProperty("taskTitle").GetString());
    }

    [Theory]
    [InlineData("/api/audit?pageSize=500")]
    [InlineData("/api/audit?page=0")]
    public async Task AuditLog_RejectsInvalidPaging(string url)
    {
        var response = await _client.GetAsync(url);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    // ---------- Helpers ----------

    private async Task<int> CreateAsync(string title, string status, string priority)
    {
        var response = await _client.PostAsJsonAsync("/api/tasks", new { title, status, priority });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt32();
    }

    private async Task<List<JsonElement>> AuditForAsync(int taskId)
    {
        var page = await _client.GetFromJsonAsync<JsonElement>($"/api/audit?taskId={taskId}");
        return page.GetProperty("items").EnumerateArray().ToList();
    }

    private static List<(string Field, string? From, string? To)> Changes(JsonElement entry) =>
        entry.GetProperty("changes").EnumerateArray()
            .Select(c => (
                c.GetProperty("field").GetString()!,
                c.GetProperty("from").ValueKind == JsonValueKind.Null ? null : c.GetProperty("from").GetString(),
                c.GetProperty("to").ValueKind == JsonValueKind.Null ? null : c.GetProperty("to").GetString()))
            .ToList();
}
