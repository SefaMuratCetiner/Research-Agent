using AgentExecution.Application.Roles;
using AgentExecution.Application.Steps;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using ResearchAgent.Application.Abstractions;
using ResearchAgent.Contracts;
using ResearchAgent.Messaging;
using ResearchAgent.SharedKernel;

namespace AgentExecution.EntryPoints;

/// <summary>Runs the role for one step command. On the last delivery, outages are reported as a failed step instead of retried.</summary>
public sealed class StepCommandHandler<TCommand>(StepExecutor executor, IAgentRole<TCommand> role, IOptions<MessagingOptions> messaging)
    : IMessageHandler<TCommand>
    where TCommand : IIntegrationMessage
{
    public Task<Result> HandleAsync(TCommand message, MessageContext context, CancellationToken cancellationToken) =>
        executor.ExecuteAsync(message, role, lastDelivery: context.DeliveryAttempt > messaging.Value.RetryDelaysSeconds.Length, cancellationToken);
}

public static class EntryPointsModule
{
    public static IServiceCollection AddAgentExecutionEntryPoints(this IServiceCollection services)
    {
        services.AddMessageHandler<ExecutePlannerV1, StepCommandHandler<ExecutePlannerV1>>();
        services.AddMessageHandler<ExecuteSubResearcherV1, StepCommandHandler<ExecuteSubResearcherV1>>();
        services.AddMessageHandler<ExecuteVerifierV1, StepCommandHandler<ExecuteVerifierV1>>();
        services.AddMessageHandler<ExecuteSynthesizerV1, StepCommandHandler<ExecuteSynthesizerV1>>();
        services.AddMessageHandler<ExecuteReportCheckV1, StepCommandHandler<ExecuteReportCheckV1>>();
        return services;
    }
}
