namespace ResearchAgent.Ai.Abstractions.TextGeneration;

/// <summary>
/// A request for text. <paramref name="CallKey"/> is deterministic for the same logical call (run, step, purpose,
/// item), so a repeated step reads the stored response instead of paying again.
/// <paramref name="JsonSchema"/>, when set, constrains the output to JSON matching it (strict: every object has
/// <c>additionalProperties: false</c> and lists all properties as required).
/// </summary>
public sealed record TextGenerationRequest(
    string CallKey,
    string Purpose,
    string SystemPrompt,
    IReadOnlyList<ChatMessage> Messages,
    int MaxOutputTokens,
    string? JsonSchema = null,
    string JsonSchemaName = "result",
    string? AvoidProvider = null);
