using ResearchAgent.SharedKernel;

namespace ResearchAgent.Ai.Abstractions.Common;

/// <summary>The expected failures of this module. Codes start with "ai.".</summary>
public sealed class AiErrors : IErrorCatalog
{
    public string Prefix => "ai";

    public IReadOnlyCollection<AppError> Errors { get; } = ErrorCatalog.Collect(typeof(AiErrors));

    public static readonly AppError BudgetExceeded = AppError.Conflict("ai.budget_exceeded", "The call would pass the step's budget cap.");
    public static readonly AppError Refused = AppError.Unexpected("ai.refused", "The model declined the request.");
    public static readonly AppError Truncated = AppError.Unexpected("ai.truncated", "The model hit its output limit before finishing.");
    public static readonly AppError EmptyResponse = AppError.Unexpected("ai.empty_response", "The model returned no text.");
    public static readonly AppError UnknownPurpose = AppError.Validation("ai.unknown_purpose", "No route is configured for this purpose.");
    public static readonly AppError InvalidJson = AppError.Unexpected("ai.invalid_json", "The model output was not valid JSON for the schema.");
}
