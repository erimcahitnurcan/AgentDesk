using System.Text.Json.Serialization;
using AgentDesk.Api.Configuration;
using AgentDesk.Api.Data;
using AgentDesk.Api.Services;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

// Task payloads are small; refuse oversized bodies early (Kestrel default is 30 MB).
builder.WebHost.ConfigureKestrel(kestrel => kestrel.Limits.MaxRequestBodySize = 1 * 1024 * 1024);

// ---- Configuration (validated at startup so misconfiguration fails fast) ----
builder.Services.AddOptions<AiOptions>()
    .Bind(builder.Configuration.GetSection(AiOptions.SectionName))
    .ValidateDataAnnotations()
    .ValidateOnStart();

// ---- Data ----
// The connection string is resolved when the DbContext is built (not at startup),
// so integration tests can point it at a throwaway database.
builder.Services.AddDbContext<AppDbContext>((services, options) =>
    options.UseSqlite(services.GetRequiredService<IConfiguration>().GetConnectionString("DefaultConnection")
        ?? throw new InvalidOperationException("Connection string 'DefaultConnection' is missing.")));

builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddScoped<TaskService>();

// ---- Web API ----
builder.Services.AddControllers()
    .AddJsonOptions(json =>
        // Enums travel as names ("InProgress"); numbers like 99 are rejected instead of silently stored.
        json.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter(allowIntegerValues: false)));
builder.Services.AddProblemDetails();   // RFC 7807 error responses, no stack traces leaked
builder.Services.AddOpenApi();

// ---- CORS: only explicitly listed origins may call the API from a browser ----
const string FrontendCorsPolicy = "Frontend";
var allowedOrigins = builder.Configuration
    .GetSection("Cors:AllowedOrigins")
    .Get<string[]>() ?? [];

builder.Services.AddCors(options =>
{
    options.AddPolicy(FrontendCorsPolicy, policy => policy
        .WithOrigins(allowedOrigins)
        .AllowAnyHeader()
        .AllowAnyMethod());
});

var app = builder.Build();

// ---- HTTP pipeline ----
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();   // GET /openapi/v1.json

    // Local convenience: create/upgrade the SQLite database on startup.
    // Production deployments run `dotnet ef database update` (or a migration bundle) instead.
    using var scope = app.Services.CreateScope();
    scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.Migrate();
}
else
{
    app.UseExceptionHandler();
    app.UseHsts();
    app.UseHttpsRedirection();
}

app.UseCors(FrontendCorsPolicy);
app.MapControllers();

app.Run();

// Makes Program visible to WebApplicationFactory<Program> in integration tests.
public partial class Program;
