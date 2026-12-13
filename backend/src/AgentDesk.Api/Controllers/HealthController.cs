using AgentDesk.Api.Configuration;
using AgentDesk.Api.Contracts;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;

namespace AgentDesk.Api.Controllers;

[ApiController]
[Route("api/health")]
public sealed class HealthController(IOptions<AiOptions> aiOptions, IHostEnvironment environment)
    : ControllerBase
{
    [HttpGet]
    [ProducesResponseType<HealthResponse>(StatusCodes.Status200OK)]
    public ActionResult<HealthResponse> Get()
    {
        var response = new HealthResponse(
            Status: "Healthy",
            Service: "AgentDesk.Api",
            Environment: environment.EnvironmentName,
            AiMode: aiOptions.Value.Mode,
            TimestampUtc: DateTime.UtcNow);

        return Ok(response);
    }
}
