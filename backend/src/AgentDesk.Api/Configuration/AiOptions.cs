using System.ComponentModel.DataAnnotations;

namespace AgentDesk.Api.Configuration;

/// <summary>
/// Non-secret AI settings, bound from the "Ai" section of appsettings.
/// The API key is NOT stored here: it comes from User Secrets (Anthropic:ApiKey)
/// or the environment variable Anthropic__ApiKey, and never leaves the backend.
/// </summary>
public sealed class AiOptions
{
    public const string SectionName = "Ai";
    public const string ApiKeyConfigKey = "Anthropic:ApiKey";

    /// <summary>"Mock" for local development without an API key, "Anthropic" for real calls.</summary>
    [Required]
    [RegularExpression("^(Mock|Anthropic)$", ErrorMessage = "Ai:Mode must be 'Mock' or 'Anthropic'.")]
    public string Mode { get; set; } = "Mock";

    public bool UseClaude => Mode == "Anthropic";

    [Required]
    public string Model { get; set; } = "claude-opus-5-5";

    /// <summary>Per-response output cap (thinking included).</summary>
    [Range(1024, 16000)]
    public int MaxTokens { get; set; } = 4096;

    /// <summary>Chat requests allowed per client IP per minute (protects the API bill).</summary>
    [Range(1, 1000)]
    public int RequestsPerMinute { get; set; } = 20;
}
