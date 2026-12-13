namespace AgentDesk.Api.Contracts;

public sealed record HealthResponse(
    string Status,
    string Service,
    string Environment,
    string AiMode,
    DateTime TimestampUtc);
