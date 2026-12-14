using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;

namespace AgentDesk.Api.Tests.Infrastructure;

/// <summary>
/// Boots the real API in memory, backed by a throwaway SQLite file per test class,
/// so tests never touch the developer's agentdesk.db and never call the real AI API.
/// </summary>
public sealed class AgentDeskApiFactory : WebApplicationFactory<Program>
{
    private readonly string _databasePath =
        Path.Combine(Path.GetTempPath(), $"agentdesk-test-{Guid.NewGuid():N}.db");

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        builder.UseSetting("ConnectionStrings:DefaultConnection", $"Data Source={_databasePath}");
        builder.UseSetting("Ai:Mode", "Mock");
        builder.UseSetting("Demo:SeedData", "false");   // tests create their own data
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);

        if (disposing)
        {
            SqliteConnection.ClearAllPools();   // release the file handle before deleting
            if (File.Exists(_databasePath))
            {
                File.Delete(_databasePath);
            }
        }
    }
}
