using System.Reflection;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using ResearchAgent.Application.Abstractions.Callers;
using ResearchAgent.Application.Abstractions.Correlation;
using ResearchAgent.Application.Abstractions.DeadLetters;
using ResearchAgent.Application.Abstractions.Mediator;
using ResearchAgent.Application.Abstractions.Pipeline;
using ResearchAgent.SharedKernel;

namespace ResearchAgent.ServiceDefaults;

public static class UseCaseRegistration
{
    /// <summary>
    /// Registers the mediator, the four pipeline behaviours and every handler, validator and domain event handler
    /// found in the application assembly and in the shared application abstractions, and traces the service's use-case spans.
    /// </summary>
    public static IServiceCollection AddUseCases(this IServiceCollection services, Assembly applicationAssembly, UseCaseOptions options)
    {
        services.AddSingleton(options);
        services.TryAddSingleton<IUseCaseLog, UseCaseLog>();
        services.TryAddScoped<CorrelationContext>();
        services.TryAddScoped<ICorrelationContext>(sp => sp.GetRequiredService<CorrelationContext>());
        services.TryAddScoped<CallerContext>();
        services.TryAddScoped<ICurrentCaller>(sp => sp.GetRequiredService<CallerContext>());
        services.AddScoped<Sender>();
        services.AddScoped<ISender>(sp => sp.GetRequiredService<Sender>());
        services.AddScoped<IPublisher>(sp => sp.GetRequiredService<Sender>());
        // The service's own use cases, plus the shared operator ones (dead-letter replay).
        foreach (var (service, implementation) in UseCaseScanner.Scan(applicationAssembly).Concat(UseCaseScanner.Scan(typeof(ReplayDeadLettersCommand).Assembly)))
        {
            services.AddScoped(service, implementation);
        }

        foreach (var behavior in UseCaseScanner.OpenBehaviors)
        {
            services.AddScoped(typeof(IPipelineBehavior<,>), behavior);
        }

        services.AddOpenTelemetry().WithTracing(t => t.AddSource(options.ActivitySource.Name));
        return services;
    }
}
