using System.Reflection;
using ResearchAgent.Application.Abstractions.Mediator;

namespace ResearchAgent.Application.Abstractions.Pipeline;

/// <summary>
/// Finds the request handlers, validators and domain event handlers of an application assembly, and lists the
/// pipeline behaviours. Returns plain type pairs so application rings need no DI package.
/// </summary>
public static class UseCaseScanner
{
    private static readonly Type[] _scannedOpenInterfaces =
    [
        typeof(IRequestHandler<,>),
        typeof(IValidator<>),
        typeof(IDomainEventHandler<>),
    ];

    /// <summary>Pipeline behaviours, outer to inner: telemetry, logging, validation, transaction.</summary>
    public static IReadOnlyList<Type> OpenBehaviors { get; } =
    [
        typeof(TelemetryBehavior<,>),
        typeof(LoggingBehavior<,>),
        typeof(ValidationBehavior<,>),
        typeof(TransactionBehavior<,>),
    ];

    public static IReadOnlyList<(Type Service, Type Implementation)> Scan(Assembly assembly) =>
        assembly.DefinedTypes
            .Where(t => t is { IsAbstract: false, IsInterface: false, IsGenericTypeDefinition: false })
            .SelectMany(t => t.ImplementedInterfaces
                .Where(i => i.IsGenericType && _scannedOpenInterfaces.Contains(i.GetGenericTypeDefinition()))
                .Select(i => (Service: i, Implementation: t.AsType())))
            .ToList();
}
