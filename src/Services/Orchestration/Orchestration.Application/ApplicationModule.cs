using System.Diagnostics;
using Orchestration.Application.RunProgress;
using Orchestration.Application.Shared;
using Orchestration.Domain.ResearchRuns;
using Orchestration.Domain.Shared;
using ResearchAgent.Application.Abstractions.Pipeline;

namespace Orchestration.Application;

/// <summary>Registration entry point of the application ring. Returns plain values so the ring stays free of DI packages.</summary>
public static class ApplicationModule
{
    /// <summary>Use-case pipeline settings: the span source and the error a failed validation returns.</summary>
    public static UseCaseOptions UseCases { get; } = new(new ActivitySource("Orchestration"), OrchestrationErrors.InvalidRequest);

    /// <summary>Scoped services that are not use cases. Handlers, validators and event handlers are found by scanning.</summary>
    public static IEnumerable<(Type Service, Type Implementation)> ScopedServices() =>
    [
        (typeof(RunProgression), typeof(RunProgression)),
    ];

    public static RunPolicies Policies(OrchestrationOptions options) => options.ToPolicies();
}
