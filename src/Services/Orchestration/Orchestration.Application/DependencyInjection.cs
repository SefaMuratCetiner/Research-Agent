using System.Reflection;
using Orchestration.Application.Behaviors;
using Orchestration.Application.Runs;
using Orchestration.Domain;
using ResearchAgent.Application.Abstractions;

namespace Orchestration.Application;

/// <summary>Registration entry point of the application ring. Returns plain type pairs so the ring stays free of DI packages.</summary>
public static class ApplicationModule
{
    private static readonly Type[] ScannedOpenInterfaces =
    [
        typeof(IRequestHandler<,>),
        typeof(IValidator<>),
        typeof(IDomainEventHandler<>),
    ];

    /// <summary>
    /// Every request handler, validator and domain event handler in this assembly, found by scanning, plus the
    /// run progression service. A new feature file needs no registration line.
    /// </summary>
    public static IEnumerable<(Type Service, Type Implementation)> Handlers()
    {
        var scanned = typeof(ApplicationModule).Assembly.DefinedTypes
            .Where(t => t is { IsAbstract: false, IsInterface: false, IsGenericTypeDefinition: false })
            .SelectMany(t => t.ImplementedInterfaces
                .Where(i => i.IsGenericType && ScannedOpenInterfaces.Contains(i.GetGenericTypeDefinition()))
                .Select(i => (Service: i, Implementation: t.AsType())));
        return scanned.Append((typeof(RunProgression), typeof(RunProgression))).ToList();
    }

    /// <summary>Pipeline behaviours, outer to inner: telemetry, logging, validation, transaction.</summary>
    public static IEnumerable<Type> OpenBehaviors() =>
    [
        typeof(TelemetryBehavior<,>),
        typeof(LoggingBehavior<,>),
        typeof(ValidationBehavior<,>),
        typeof(TransactionBehavior<,>),
    ];

    public static RunPolicies Policies(OrchestrationOptions options) => options.ToPolicies();
}
