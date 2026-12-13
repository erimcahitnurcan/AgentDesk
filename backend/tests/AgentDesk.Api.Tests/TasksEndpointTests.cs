using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using AgentDesk.Api.Tests.Infrastructure;

namespace AgentDesk.Api.Tests;

public sealed class TasksEndpointTests(AgentDeskApiFactory factory) : IClassFixture<AgentDeskApiFactory>
{
    private readonly HttpClient _client = factory.CreateClient();

    // ---------- Create ----------

    [Fact]
    public async Task Create_WithValidBody_Returns201WithLocationAndTask()
    {
        var response = await _client.PostAsJsonAsync("/api/tasks", new
        {
            title = "Design empty state illustrations",
            description = "For the dashboard",
            status = "Todo",
            priority = "High",
            dueDate = "2026-12-22",
        });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var task = await ReadTaskAsync(response);
        Assert.True(task.Id > 0);
        Assert.Equal("Design empty state illustrations", task.Title);
        Assert.Equal("For the dashboard", task.Description);
        Assert.Equal("Todo", task.Status);
        Assert.Equal("High", task.Priority);
        Assert.Equal(new DateOnly(2026, 12, 22), task.DueDate);
        Assert.Equal($"/api/tasks/{task.Id}", response.Headers.Location?.AbsolutePath);
    }

    [Fact]
    public async Task Create_WithOnlyTitle_DefaultsToBacklogAndNoPriority()
    {
        var response = await _client.PostAsJsonAsync("/api/tasks", new { title = "Product tour" });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var task = await ReadTaskAsync(response);
        Assert.Equal("Backlog", task.Status);
        Assert.Equal("None", task.Priority);
        Assert.Null(task.DueDate);
        Assert.Null(task.Description);
    }

    [Fact]
    public async Task Create_TrimsTitle()
    {
        var response = await _client.PostAsJsonAsync("/api/tasks", new { title = "  Trim me  " });

        var task = await ReadTaskAsync(response);
        Assert.Equal("Trim me", task.Title);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task Create_WithBlankTitle_Returns400(string title)
    {
        var response = await _client.PostAsJsonAsync("/api/tasks", new { title });

        await AssertValidationProblemAsync(response);
    }

    [Fact]
    public async Task Create_WithTooLongTitle_Returns400()
    {
        var response = await _client.PostAsJsonAsync("/api/tasks", new { title = new string('x', 201) });

        await AssertValidationProblemAsync(response);
    }

    [Fact]
    public async Task Create_WithUnknownStatus_Returns400()
    {
        var response = await _client.PostAsJsonAsync("/api/tasks", new { title = "x", status = "Whatever" });

        await AssertValidationProblemAsync(response);
    }

    [Fact]
    public async Task Create_WithNumericPriority_Returns400()
    {
        var response = await _client.PostAsJsonAsync("/api/tasks", new { title = "x", priority = 99 });

        await AssertValidationProblemAsync(response);
    }

    [Fact]
    public async Task Create_IgnoresClientSuppliedIdAndTimestamps()
    {
        var response = await _client.PostAsJsonAsync("/api/tasks", new
        {
            id = 999_999,
            title = "Mass assignment attempt",
            createdAtUtc = "2000-01-01T00:00:00Z",
        });

        var task = await ReadTaskAsync(response);
        Assert.NotEqual(999_999, task.Id);
        Assert.True(task.CreatedAtUtc > new DateTime(2020, 1, 1, 0, 0, 0, DateTimeKind.Utc));
    }

    // ---------- Read ----------

    [Fact]
    public async Task GetById_WhenExists_ReturnsTask()
    {
        var created = await CreateTaskAsync("Improve epic detail view");

        var response = await _client.GetAsync($"/api/tasks/{created.Id}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var task = await ReadTaskAsync(response);
        Assert.Equal(created.Id, task.Id);
        Assert.Equal("Improve epic detail view", task.Title);
    }

    [Fact]
    public async Task GetById_WhenMissing_Returns404ProblemDetails()
    {
        var response = await _client.GetAsync("/api/tasks/987654");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task List_ReturnsPagedResultContainingCreatedTasks()
    {
        var a = await CreateTaskAsync("List item A");
        var b = await CreateTaskAsync("List item B");

        var response = await _client.GetAsync("/api/tasks?page=1&pageSize=100");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var page = await response.Content.ReadFromJsonAsync<PagedDto>(Json);
        Assert.NotNull(page);
        Assert.Equal(1, page.Page);
        Assert.Equal(100, page.PageSize);
        Assert.True(page.TotalCount >= 2);
        Assert.Contains(page.Items, t => t.Id == a.Id);
        Assert.Contains(page.Items, t => t.Id == b.Id);
    }

    [Fact]
    public async Task List_RespectsPageSize()
    {
        await CreateTaskAsync("Paging 1");
        await CreateTaskAsync("Paging 2");

        var page = await _client.GetFromJsonAsync<PagedDto>("/api/tasks?page=1&pageSize=1", Json);

        Assert.NotNull(page);
        Assert.Single(page.Items);
        Assert.True(page.TotalCount >= 2);
    }

    [Theory]
    [InlineData("/api/tasks?pageSize=101")]
    [InlineData("/api/tasks?pageSize=0")]
    [InlineData("/api/tasks?page=0")]
    public async Task List_WithOutOfRangePaging_Returns400(string url)
    {
        var response = await _client.GetAsync(url);

        await AssertValidationProblemAsync(response);
    }

    // ---------- Update ----------

    [Fact]
    public async Task Update_WhenExists_ReplacesFieldsAndBumpsUpdatedAt()
    {
        var created = await CreateTaskAsync("Workflow approvals UX");

        var response = await _client.PutAsJsonAsync($"/api/tasks/{created.Id}", new
        {
            title = "Workflow approvals UX v2",
            description = "Updated",
            status = "InProgress",
            priority = "Urgent",
            dueDate = "2027-01-14",
        });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var task = await ReadTaskAsync(response);
        Assert.Equal(created.Id, task.Id);
        Assert.Equal("Workflow approvals UX v2", task.Title);
        Assert.Equal("Updated", task.Description);
        Assert.Equal("InProgress", task.Status);
        Assert.Equal("Urgent", task.Priority);
        Assert.Equal(new DateOnly(2027, 1, 14), task.DueDate);
        Assert.Equal(created.CreatedAtUtc, task.CreatedAtUtc);
        Assert.True(task.UpdatedAtUtc >= created.UpdatedAtUtc);
    }

    [Fact]
    public async Task Update_WhenMissing_Returns404()
    {
        var response = await _client.PutAsJsonAsync("/api/tasks/987654", new { title = "Nope" });

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Update_WithBlankTitle_Returns400()
    {
        var created = await CreateTaskAsync("Keep my title");

        var response = await _client.PutAsJsonAsync($"/api/tasks/{created.Id}", new { title = " " });

        await AssertValidationProblemAsync(response);
    }

    // ---------- Delete ----------

    [Fact]
    public async Task Delete_WhenExists_Returns204AndTaskIsGone()
    {
        var created = await CreateTaskAsync("Audit log");

        var deleteResponse = await _client.DeleteAsync($"/api/tasks/{created.Id}");
        var getResponse = await _client.GetAsync($"/api/tasks/{created.Id}");

        Assert.Equal(HttpStatusCode.NoContent, deleteResponse.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, getResponse.StatusCode);
    }

    [Fact]
    public async Task Delete_WhenMissing_Returns404()
    {
        var response = await _client.DeleteAsync("/api/tasks/987654");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    // ---------- Helpers ----------

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private async Task<TaskDto> CreateTaskAsync(string title)
    {
        var response = await _client.PostAsJsonAsync("/api/tasks", new { title });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return await ReadTaskAsync(response);
    }

    private static async Task<TaskDto> ReadTaskAsync(HttpResponseMessage response)
    {
        var task = await response.Content.ReadFromJsonAsync<TaskDto>(Json);
        Assert.NotNull(task);
        return task;
    }

    private static async Task AssertValidationProblemAsync(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        var body = await response.Content.ReadAsStringAsync();
        Assert.Contains("\"errors\"", body);
    }

    // Test-side copies of the API contract (statuses/priorities as strings on purpose).
    private sealed record TaskDto(
        int Id,
        string Title,
        string? Description,
        string Status,
        string Priority,
        DateOnly? DueDate,
        DateTime CreatedAtUtc,
        DateTime UpdatedAtUtc);

    private sealed record PagedDto(IReadOnlyList<TaskDto> Items, int Page, int PageSize, int TotalCount);
}
