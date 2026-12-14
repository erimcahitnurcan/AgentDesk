using System.Text.Json.Serialization;
using System.Threading.RateLimiting;
using AgentDesk.Api.Assistant;
using AgentDesk.Api.Configuration;
using Anthropic;
using Microsoft.Extensions.Options;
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
builder.Services.AddScoped<ProposalService>();
builder.Services.AddScoped<AuditService>();

// ---- AI assistant ----
// Mock mode needs no key and never touches the network. Anthropic mode reads the key from
// User Secrets / environment only, and fails fast at startup if it is missing.
builder.Services.AddScoped<TaskToolExecutor>();
builder.Services.AddScoped<MockAssistantService>();
builder.Services.AddScoped<ClaudeAssistantService>();
builder.Services.AddSingleton(services =>
{
    var apiKey = services.GetRequiredService<IConfiguration>()[AiOptions.ApiKeyConfigKey];
    if (string.IsNullOrWhiteSpace(apiKey))
    {
        throw new InvalidOperationException(
            $"Ai:Mode is 'Anthropic' but '{AiOptions.ApiKeyConfigKey}' is not set. " +
            "Add it with `dotnet user-secrets set \"Anthropic:ApiKey\" <key>` or the Anthropic__ApiKey environment variable.");
    }

    return new AnthropicClient { ApiKey = apiKey };
});
builder.Services.AddScoped<IAssistantService>(services =>
    services.GetRequiredService<IOptions<AiOptions>>().Value.UseClaude
        ? services.GetRequiredService<ClaudeAssistantService>()
        : services.GetRequiredService<MockAssistantService>());

// Each client IP gets Ai:RequestsPerMinute chat calls per minute; the rest get 429.
builder.Services.AddRateLimiter(limiter =>
{
    limiter.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    limiter.AddPolicy(AssistantController.RateLimitPolicy, http =>
        RateLimitPartition.GetFixedWindowLimiter(
            http.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = http.RequestServices.GetRequiredService<IOptions<AiOptions>>().Value.RequestsPerMinute,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0,
            }));
    limiter.OnRejected = (context, ct) =>
    {
        var problems = context.HttpContext.RequestServices.GetRequiredService<IProblemDetailsService>();
        return problems.WriteAsync(new ProblemDetailsContext
        {
            HttpContext = context.HttpContext,
            ProblemDetails = { Title = "Too many requests", Detail = "Please wait a minute before asking again." },
        });
    };
});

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
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    db.Database.Migrate();

    // Demo data for a fresh clone (Development only, empty database only; see appsettings.Development.json).
    if (app.Configuration.GetValue<bool>("Demo:SeedData"))
    {
        await DemoDataSeeder.SeedAsync(db, app.Services.GetRequiredService<TimeProvider>(), CancellationToken.None);
    }
}
else
{
    app.UseExceptionHandler();   // generic ProblemDetails, details only in the log
    app.UseHsts();
    app.UseHttpsRedirection();
}

// Fail fast: in Anthropic mode, building the client checks that the API key is configured.
if (app.Services.GetRequiredService<IOptions<AiOptions>>().Value.UseClaude)
{
    app.Services.GetRequiredService<AnthropicClient>();
}

app.UseCors(FrontendCorsPolicy);
app.UseRateLimiter();
app.MapControllers();

app.Run();

// Makes Program visible to WebApplicationFactory<Program> in integration tests.
public partial class Program;
