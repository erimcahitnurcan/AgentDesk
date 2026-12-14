using System.Net.Http.Json;
using System.Text.Json;
using AgentDesk.Api.Data;
using AgentDesk.Api.Tests.Infrastructure;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace AgentDesk.Api.Tests;

/// <summary>Demo data for a fresh local database, so the board and the assistant have something to show.</summary>
public sealed class DemoDataTests
{
    [Fact]
    public async Task SeedEnabled_FillsAnEmptyDatabaseWithDemoTasks()
    {
        using var factory = new AgentDeskApiFactory().WithWebHostBuilder(b => b.UseSetting("Demo:SeedData", "true"));
        var client = factory.CreateClient();

        var all = await client.GetFromJsonAsync<JsonElement>("/api/tasks?pageSize=100");
        var overdue = await client.GetFromJsonAsync<JsonElement>("/api/tasks?overdue=true");
        var audit = await client.GetFromJsonAsync<JsonElement>("/api/audit");

        Assert.Equal(DemoDataSeeder.Tasks.Count, all.GetProperty("totalCount").GetInt32());
        Assert.True(overdue.GetProperty("totalCount").GetInt32() > 0, "Demo data should include overdue work.");
        Assert.Equal(0, audit.GetProperty("totalCount").GetInt32());
    }

    [Fact]
    public async Task Seeding_NeverAddsToADatabaseThatHasTasks()
    {
        using var factory = new AgentDeskApiFactory().WithWebHostBuilder(b => b.UseSetting("Demo:SeedData", "true"));
        _ = factory.CreateClient();   // starts the app, which seeds once

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await DemoDataSeeder.SeedAsync(db, TimeProvider.System, CancellationToken.None);

        Assert.Equal(DemoDataSeeder.Tasks.Count, await db.Tasks.CountAsync());
    }

    [Fact]
    public async Task SeedDisabledByDefault_LeavesTheDatabaseEmpty()
    {
        using var factory = new AgentDeskApiFactory();
        var client = factory.CreateClient();

        var all = await client.GetFromJsonAsync<JsonElement>("/api/tasks");

        Assert.Equal(0, all.GetProperty("totalCount").GetInt32());
    }
}
