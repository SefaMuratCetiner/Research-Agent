using ResearchAgent.SharedKernel;

namespace Knowledge.Application;

public static class KnowledgeErrors
{
    public static readonly Error QueryRequired = Error.Validation("knowledge.query_required", "The query is required.");
    public static readonly Error ReportNotFound = Error.NotFound("knowledge.report_not_found", "No archived report exists for the run.");
}
