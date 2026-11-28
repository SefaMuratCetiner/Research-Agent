using AgentExecution.Application.ExecuteStep;
using AgentExecution.Application.StartStep;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using ResearchAgent.Application.Abstractions.Callers;
using ResearchAgent.Application.Abstractions.Correlation;
using ResearchAgent.Application.Abstractions.Mediator;
using ResearchAgent.Application.Abstractions.MessageHandling;
using ResearchAgent.Contracts.Common;
using ResearchAgent.Messaging;
using ResearchAgent.SharedKernel;

namespace AgentExecution.EntryPoints.ExecuteStep;

/// <summary>
/// A step command arrived. First the start notice, as its own use case in its own scope, so it commits now and the
/// orchestrator's lease runs from here; this delivery's inbox row stays with the step itself. Then the step, telling
/// the use case whether this is the last delivery.
/// </summary>
public sealed class StepCommandConsumer<TCommand>(ISender sender, IServiceScopeFactory scopes, IOptions<MessagingOptions> messaging)
    : IMessageHandler<TCommand>
    where TCommand : IIntegrationMessage
{
    public async Task<Result> HandleAsync(TCommand message, MessageContext context, CancellationToken cancellationToken)
    {
        await using (var scope = scopes.CreateAsyncScope())
        {
            scope.ServiceProvider.GetRequiredService<CorrelationContext>().Set(context.CorrelationId);
            scope.ServiceProvider.GetRequiredService<CallerContext>().Set(context.Actor);
            var started = await scope.ServiceProvider.GetRequiredService<ISender>().Send(new StartStepCommand(message), cancellationToken);
            if (started.IsFailure)
            {
                return started;
            }
        }

        return await sender.Send(new ExecuteStepCommand(message, LastDelivery: context.DeliveryAttempt > messaging.Value.RetryDelaysSeconds.Length), cancellationToken);
    }
}
