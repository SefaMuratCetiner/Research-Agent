using ResearchAgent.SharedKernel;

namespace AgentExecution.Application.Common;

/// <summary>The expected failures of this module. Codes start with "agent.".</summary>
public sealed class AgentErrors : IErrorCatalog
{
    public string Prefix => "agent";

    public IReadOnlyCollection<AppError> Errors { get; } = ErrorCatalog.Collect(typeof(AgentErrors));

    public static readonly AppError InvalidRequest = AppError.Validation("agent.invalid_request", "The request is not valid.");
    public static readonly AppError UnknownStep = AppError.Unexpected("agent.unknown_step", "No agent role handles this step command.");
    public static readonly AppError InvalidModelOutput = AppError.Unexpected("agent.invalid_model_output", "The model output did not match the expected shape.");
    public static readonly AppError EmptyPlan = AppError.Unexpected("agent.empty_plan", "The planner produced no sub-questions.");
    public static readonly AppError NoSources = AppError.Unexpected("agent.no_sources", "No search result could be captured.");
    public static readonly AppError EmptyReport = AppError.Unexpected("agent.empty_report", "The synthesizer produced no cited sentences.");
    public static readonly AppError ReportUnsupported = AppError.Unexpected("agent.report_unsupported", "No sentence of the report passed the citation check.");
    public static readonly AppError SourcesUnavailable = AppError.Unexpected("agent.sources_unavailable", "The Sources service did not answer.");
    public static readonly AppError KnowledgeUnavailable = AppError.Unexpected("agent.knowledge_unavailable", "The Knowledge service did not answer.");
    public static readonly AppError SnapshotNotFound = AppError.NotFound("agent.snapshot_not_found", "The snapshot does not exist.");
    public static readonly AppError StepStopped = AppError.Conflict("agent.step_stopped", "Another attempt already finished the step, or its run ended.");
    public static readonly AppError CaptureFailed = AppError.Unexpected("agent.capture_failed", "The page could not be captured.");
}
