using System.ComponentModel.DataAnnotations;
using AgentDesk.Api.Contracts;

namespace AgentDesk.Api.Assistant;

/// <summary>One turn of the conversation. Only "user" and "assistant" are accepted; clients can't inject system turns.</summary>
public sealed record ChatMessageDto
{
    public const int MaxContentLength = 2000;

    [Required]
    [RegularExpression("^(user|assistant)$", ErrorMessage = "Role must be 'user' or 'assistant'.")]
    public string Role { get; init; } = string.Empty;

    [Required]
    [StringLength(MaxContentLength)]
    public string Content { get; init; } = string.Empty;
}

/// <summary>
/// The client keeps the conversation and sends it with each request (the server stores no chat state).
/// </summary>
public sealed record ChatRequest : IValidatableObject
{
    public const int MaxMessages = 20;

    [Required]
    [MinLength(1)]
    [MaxLength(MaxMessages)]
    public List<ChatMessageDto> Messages { get; init; } = [];

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (Messages.Count > 0 && Messages[^1].Role != "user")
        {
            yield return new ValidationResult("The last message must come from the user.", [nameof(Messages)]);
        }
    }
}

public sealed record ChatResponse(
    string Reply, string Mode, IReadOnlyList<int> ReferencedTaskIds, IReadOnlyList<ProposalResponse> Proposals);

public sealed record AssistantReply(string Text, IReadOnlyList<int> ReferencedTaskIds)
{
    /// <summary>Proposals made while answering; pending until the user approves them.</summary>
    public IReadOnlyList<ProposalResponse> Proposals { get; init; } = [];
}

/// <summary>Result of one tool call, sent back to the model as a tool_result block.</summary>
public sealed record ToolResult(string Content, bool IsError, IReadOnlyList<int> TaskIds)
{
    public static ToolResult Error(string message) => new(message, true, []);
}

public interface IAssistantService
{
    Task<AssistantReply> ReplyAsync(IReadOnlyList<ChatMessageDto> messages, CancellationToken ct);
}

/// <summary>The AI provider failed or isn't configured. Details are logged, never returned to the client.</summary>
public sealed class AssistantUnavailableException(string message, Exception? inner = null)
    : Exception(message, inner);
