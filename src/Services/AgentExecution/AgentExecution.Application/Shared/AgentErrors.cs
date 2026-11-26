using ResearchAgent.SharedKernel;

namespace AgentExecution.Application.Shared;

/// <summary>The expected failures of this module. Codes start with "agent.".</summary>
public sealed class AgentErrors : IErrorCatalog
{
    public string Prefix => "agent";

    public IReadOnlyCollection<Error> Errors { get; } = ErrorCatalog.Collect(typeof(AgentErrors));

    public static readonly Error InvalidRequest = Error.Validation("agent.invalid_request", "The request is not valid.");
    public static readonly Error UnknownStep = Error.Unexpected("agent.unknown_step", "No agent role handles this step command.");
    public static readonly Error InvalidModelOutput = Error.Unexpected("agent.invalid_model_output", "The model output did not match the expected shape.");
    public static readonly Error EmptyPlan = Error.Unexpected("agent.empty_plan", "The planner produced no sub-questions.");
    public static readonly Error NoSources = Error.Unexpected("agent.no_sources", "No search result could be captured.");
    public static readonly Error EmptyReport = Error.Unexpected("agent.empty_report", "The synthesizer produced no cited sentences.");
    public static readonly Error ReportUnsupported = Error.Unexpected("agent.report_unsupported", "No sentence of the report passed the citation check.");
    public static readonly Error SourcesUnavailable = Error.Unexpected("agent.sources_unavailable", "The Sources service did not answer.");
    public static readonly Error KnowledgeUnavailable = Error.Unexpected("agent.knowledge_unavailable", "The Knowledge service did not answer.");
    public static readonly Error SnapshotNotFound = Error.NotFound("agent.snapshot_not_found", "The snapshot does not exist.");
    public static readonly Error StepStopped = Error.Conflict("agent.step_stopped", "Another attempt already finished the step, or its run ended.");
    public static readonly Error CaptureFailed = Error.Unexpected("agent.capture_failed", "The page could not be captured.");
}
