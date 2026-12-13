using AgentDesk.Api.Configuration;

var builder = WebApplication.CreateBuilder(args);

// ---- Configuration (validated at startup so misconfiguration fails fast) ----
builder.Services.AddOptions<AiOptions>()
    .Bind(builder.Configuration.GetSection(AiOptions.SectionName))
    .ValidateDataAnnotations()
    .ValidateOnStart();

// ---- Web API ----
builder.Services.AddControllers();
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
