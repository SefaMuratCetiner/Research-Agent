using Orchestration.Application.Behaviors;
using Orchestration.Application.Features.CancelRun;
using Orchestration.Application.Features.GetReport;
using Orchestration.Application.Features.GetRunEvents;
using Orchestration.Application.Features.GetRunStatus;
using Orchestration.Application.Features.RecordStepCompleted;
using Orchestration.Application.Features.RecordStepFailed;
using Orchestration.Application.Features.RecoverExpiredLeases;
using Orchestration.Application.Features.StartResearchRun;
using Orchestration.Application.Abstractions;
using Orchestration.Application.Runs;
using Orchestration.Domain;
using ResearchAgent.Application.Abstractions;
using ResearchAgent.SharedKernel;

namespace Orchestration.Application;

/// <summary>Registration entry point of the application ring. Takes a plain registration callback so the ring stays free of DI packages.</summary>
public static class ApplicationModule
{
    public static IEnumerable<(Type Service, Type Implementation)> Handlers() =>
    [
        (typeof(IRequestHandler<StartResearchRunCommand, Result<StartResearchRunResponse>>), typeof(StartResearchRunHandler)),
        (typeof(IRequestHandler<CancelRunCommand, Result>), typeof(CancelRunHandler)),
        (typeof(IRequestHandler<GetRunStatusQuery, Result<RunStatusView>>), typeof(GetRunStatusHandler)),
        (typeof(IRequestHandler<GetReportQuery, Result<RunReportView>>), typeof(GetReportHandler)),
        (typeof(IRequestHandler<GetRunEventsQuery, Result<RunEventsPage>>), typeof(GetRunEventsHandler)),
        (typeof(IRequestHandler<RecordStepCompletedCommand, Result>), typeof(RecordStepCompletedHandler)),
        (typeof(IRequestHandler<RecordStepFailedCommand, Result>), typeof(RecordStepFailedHandler)),
        (typeof(IRequestHandler<RecoverRunLeasesCommand, Result<int>>), typeof(RecoverRunLeasesHandler)),
        (typeof(IRequestHandler<FindRunsWithExpiredLeasesQuery, Result<IReadOnlyList<Guid>>>), typeof(FindRunsWithExpiredLeasesHandler)),
        (typeof(IValidator<StartResearchRunCommand>), typeof(StartResearchRunValidator)),
        (typeof(RunProgression), typeof(RunProgression)),
    ];

    /// <summary>Pipeline behaviours, outer to inner: telemetry, validation, transaction.</summary>
    public static IEnumerable<Type> OpenBehaviors() =>
    [
        typeof(TelemetryBehavior<,>),
        typeof(ValidationBehavior<,>),
        typeof(TransactionBehavior<,>),
    ];

    public static RunPolicies Policies(OrchestrationOptions options) => options.ToPolicies();
}
