using AgentDesk.Api.Configuration;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;

namespace AgentDesk.Api.Assistant;

[ApiController]
[Route("api/assistant")]
public sealed class AssistantController(
    IAssistantService assistant,
    IOptions<AiOptions> options,
    ILogger<AssistantController> logger) : ControllerBase
{
    public const string RateLimitPolicy = "assistant";

    /// <summary>Ask the assistant a question about your tasks. Read-only in this phase.</summary>
    [HttpPost("chat")]
    [EnableRateLimiting(RateLimitPolicy)]
    public async Task<ActionResult<ChatResponse>> Chat(ChatRequest request, CancellationToken ct)
    {
        try
        {
            var reply = await assistant.ReplyAsync(request.Messages, ct);
            return new ChatResponse(reply.Text, options.Value.Mode, reply.ReferencedTaskIds, reply.Proposals);
        }
        catch (AssistantUnavailableException ex)
        {
            // Full details go to the log; the client gets a generic message.
            logger.LogError(ex, "Assistant unavailable");
            return Problem(
                title: "The AI assistant is unavailable",
                detail: "The AI provider could not be reached. Please try again later.",
                statusCode: StatusCodes.Status503ServiceUnavailable);
        }
    }
}
