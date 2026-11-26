using ResearchAgent.SharedKernel;

namespace Knowledge.Application.Shared;

/// <summary>The expected failures of this module. Codes start with "knowledge.".</summary>
public sealed class KnowledgeErrors : IErrorCatalog
{
    public string Prefix => "knowledge";

    public IReadOnlyCollection<Error> Errors { get; } = ErrorCatalog.Collect(typeof(KnowledgeErrors));

    public static readonly Error InvalidRequest = Error.Validation("knowledge.invalid_request", "The request is not valid.");
    public static readonly Error QueryRequired = Error.Validation("knowledge.query_required", "The query is required.");
    public static readonly Error ReportNotFound = Error.NotFound("knowledge.report_not_found", "No archived report exists for the run.");
}
