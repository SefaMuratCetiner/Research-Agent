using ResearchAgent.SharedKernel;

namespace Orchestration.Domain.Shared;

/// <summary>The expected failures of this module. Codes start with "orchestration.".</summary>
public sealed class OrchestrationErrors : IErrorCatalog
{
    public string Prefix => "orchestration";

    public IReadOnlyCollection<Error> Errors { get; } = ErrorCatalog.Collect(typeof(OrchestrationErrors));

    public static readonly Error InvalidRequest = Error.Validation("orchestration.invalid_request", "The request is not valid.");
    public static readonly Error QuestionRequired = Error.Validation("orchestration.question_required", "The question is required.");
    public static readonly Error QuestionTooLong = Error.Validation("orchestration.question_too_long", "The question is longer than 2000 characters.");
    public static readonly Error BudgetOutOfRange = Error.Validation("orchestration.budget_out_of_range", "The budget must be above zero and at most the configured maximum.");
    public static readonly Error BudgetTooSmall = Error.Validation("orchestration.budget_too_small", "The budget is below the configured minimum for a run.");
    public static readonly Error RunNotFound = Error.NotFound("orchestration.run_not_found", "The research run does not exist.");
    public static readonly Error ReportNotReady = Error.NotFound("orchestration.report_not_ready", "The run has no report yet.");
    public static readonly Error RunFinished = Error.Conflict("orchestration.run_finished", "The run has already finished.");
    public static readonly Error StaleStepResult = Error.Conflict("orchestration.stale_step_result", "The result belongs to a step or attempt that is no longer waiting.");
    public static readonly Error UnknownStep = Error.NotFound("orchestration.unknown_step", "The run has no such step.");
    public static readonly Error WrongRole = Error.Validation("orchestration.wrong_role", "The result does not match the step's role.");
    // Unexpected rather than Conflict, so a consumer retries instead of dropping the message.
    public static readonly Error ConcurrencyConflict = Error.Unexpected("orchestration.concurrency_conflict", "The run was changed by someone else. Retry.");

    // Failure codes recorded on runs that end unsuccessfully.
    public static readonly Error NoPlan = Error.Unexpected("orchestration.no_plan", "The planner returned no sub-questions.");
    public static readonly Error NoFindings = Error.Unexpected("orchestration.no_findings", "Research found nothing to verify.");
    public static readonly Error NoVerifiedFindings = Error.Unexpected("orchestration.no_verified_findings", "No finding passed verification.");
    public static readonly Error BudgetExhausted = Error.Conflict("orchestration.budget_exhausted", "The run's budget cannot cover the next step.");
    public static readonly Error LeaseExpired = Error.Unexpected("orchestration.lease_expired", "The step did not finish within its lease after every attempt.");
    public static readonly Error StepFailed = Error.Unexpected("orchestration.step_failed", "A required step failed.");
}
