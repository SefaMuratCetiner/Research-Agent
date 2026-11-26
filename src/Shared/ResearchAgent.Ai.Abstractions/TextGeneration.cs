using ResearchAgent.SharedKernel;

namespace ResearchAgent.Ai;

public enum ChatRole
{
    User,
    Assistant,
}

public sealed record ChatMessage(ChatRole Role, string Content);

/// <summary>Purposes map to a provider and model in configuration (<c>Ai:Routes</c>).</summary>
public static class Purposes
{
    public const string Plan = "plan";
    public const string Extract = "extract";
    public const string Judge = "judge";
    public const string Synthesize = "synthesize";
}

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

public sealed record TextGenerationResult(
    string Text,
    string Provider,
    string Model,
    long InputTokens,
    long OutputTokens,
    Money Cost,
    bool CacheHit);

/// <summary>Generates text with whichever provider and model the purpose is routed to.</summary>
public interface ITextGenerator
{
    Task<Result<TextGenerationResult>> GenerateAsync(TextGenerationRequest request, CancellationToken cancellationToken);
}

public sealed record EmbeddingResult(IReadOnlyList<float[]> Vectors, string Model, long InputTokens, Money Cost);

public interface ITextEmbedder
{
    int Dimensions { get; }
    Task<Result<EmbeddingResult>> EmbedAsync(IReadOnlyList<string> texts, CancellationToken cancellationToken);
}

/// <summary>The expected failures of this module. Codes start with "ai.".</summary>
public sealed class AiErrors : IErrorCatalog
{
    public string Prefix => "ai";

    public IReadOnlyCollection<Error> Errors { get; } = ErrorCatalog.Collect(typeof(AiErrors));

    public static readonly Error BudgetExceeded = Error.Conflict("ai.budget_exceeded", "The call would pass the step's budget cap.");
    public static readonly Error Refused = Error.Unexpected("ai.refused", "The model declined the request.");
    public static readonly Error Truncated = Error.Unexpected("ai.truncated", "The model hit its output limit before finishing.");
    public static readonly Error EmptyResponse = Error.Unexpected("ai.empty_response", "The model returned no text.");
    public static readonly Error UnknownPurpose = Error.Validation("ai.unknown_purpose", "No route is configured for this purpose.");
    public static readonly Error InvalidJson = Error.Unexpected("ai.invalid_json", "The model output was not valid JSON for the schema.");
}
