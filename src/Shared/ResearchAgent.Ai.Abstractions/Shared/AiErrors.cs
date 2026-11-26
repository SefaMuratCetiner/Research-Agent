using ResearchAgent.SharedKernel;

namespace ResearchAgent.Ai.Abstractions.Shared;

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
