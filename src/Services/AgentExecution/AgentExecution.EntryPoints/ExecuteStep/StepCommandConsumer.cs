using AgentExecution.Application.ExecuteStep;
using Microsoft.Extensions.Options;
using ResearchAgent.Application.Abstractions.Mediator;
using ResearchAgent.Application.Abstractions.MessageHandling;
using ResearchAgent.Contracts.Shared;
using ResearchAgent.Messaging;
using ResearchAgent.SharedKernel;

namespace AgentExecution.EntryPoints.ExecuteStep;

/// <summary>A step command arrived: run it, telling the use case whether this is the last delivery.</summary>
public sealed class StepCommandConsumer<TCommand>(ISender sender, IOptions<MessagingOptions> messaging) : IMessageHandler<TCommand>
    where TCommand : IIntegrationMessage
{
    public Task<Result> HandleAsync(TCommand message, MessageContext context, CancellationToken cancellationToken) =>
        sender.Send(new ExecuteStepCommand(message, LastDelivery: context.DeliveryAttempt > messaging.Value.RetryDelaysSeconds.Length), cancellationToken);
}
