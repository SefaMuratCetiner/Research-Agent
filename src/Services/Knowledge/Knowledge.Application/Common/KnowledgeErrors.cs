using ResearchAgent.SharedKernel;

namespace Knowledge.Application.Common;

/// <summary>The expected failures of this module. Codes start with "knowledge.".</summary>
public sealed class KnowledgeErrors : IErrorCatalog
{
    public string Prefix => "knowledge";

    public IReadOnlyCollection<AppError> Errors { get; } = ErrorCatalog.Collect(typeof(KnowledgeErrors));

    public static readonly AppError InvalidRequest = AppError.Validation("knowledge.invalid_request", "The request is not valid.");
    public static readonly AppError QueryRequired = AppError.Validation("knowledge.query_required", "The query is required.");
    public static readonly AppError ReportNotFound = AppError.NotFound("knowledge.report_not_found", "No archived report exists for the run.");
}
