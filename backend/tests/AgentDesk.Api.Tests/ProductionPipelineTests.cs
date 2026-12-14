using System.Net;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace AgentDesk.Api.Tests;

/// <summary>
/// Outside Development, an unexpected error must come back as a generic RFC 7807 problem,
/// whichever AI mode is on. The production middleware depends on the environment, not the AI mode.
/// </summary>
public sealed class ProductionPipelineTests
{
    [Theory]
    [InlineData("Mock")]
    [InlineData("Anthropic")]
    public async Task UnhandledException_InProduction_ReturnsGenericProblemDetails(string aiMode)
    {
        await using var factory = new ProductionApiFactory(aiMode);
        var client = factory.CreateClient();

        var response = await client.GetAsync(ThrowingController.Route);

        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);

        var body = await response.Content.ReadAsStringAsync();
        Assert.DoesNotContain(ThrowingController.SecretDetail, body);
        Assert.DoesNotContain("at AgentDesk", body);   // no stack trace
    }

    private sealed class ProductionApiFactory(string aiMode) : WebApplicationFactory<Program>
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseEnvironment("Production");
            builder.UseSetting("ConnectionStrings:DefaultConnection", "Data Source=:memory:");
            builder.UseSetting("Ai:Mode", aiMode);
            // Placeholder so Anthropic mode can start; the test never calls the AI.
            builder.UseSetting("Anthropic:ApiKey", "test-placeholder-not-a-real-key");
            builder.ConfigureTestServices(services =>
                services.AddControllers().AddApplicationPart(typeof(ThrowingController).Assembly));
        }
    }
}

[ApiController]
public sealed class ThrowingController : ControllerBase
{
    public const string Route = "/test/throw";
    public const string SecretDetail = "internal detail that must not reach the client";

    [HttpGet(Route)]
    public IActionResult Throw() => throw new InvalidOperationException(SecretDetail);
}
