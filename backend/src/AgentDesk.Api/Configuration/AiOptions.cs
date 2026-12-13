using System.ComponentModel.DataAnnotations;

namespace AgentDesk.Api.Configuration;

/// <summary>
/// Non-secret AI settings, bound from the "Ai" section of appsettings.
/// The API key is NOT stored here. It is read from User Secrets or an
/// environment variable (Anthropic:ApiKey / Anthropic__ApiKey) in Phase 5.
/// </summary>
public sealed class AiOptions
{
    public const string SectionName = "Ai";

    /// <summary>"Mock" for local development without an API key, "Anthropic" for real calls.</summary>
    [Required]
    [RegularExpression("^(Mock|Anthropic)$", ErrorMessage = "Ai:Mode must be 'Mock' or 'Anthropic'.")]
    public string Mode { get; set; } = "Mock";

    [Required]
    public string Model { get; set; } = "claude-sonnet-5-5";

    [Range(256, 8192)]
    public int MaxTokens { get; set; } = 1024;
}
