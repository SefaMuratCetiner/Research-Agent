using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.DependencyInjection;
using ResearchAgent.Application.Abstractions.DeadLetters;
using ResearchAgent.Application.Abstractions.MessageHandling;
using ResearchAgent.Contracts.Common;
using ResearchAgent.Persistence;

namespace ResearchAgent.Messaging;

public static class ServiceCollectionExtensions
{
    /// <summary>Registers the RabbitMQ connection, the outbox relay and the consumer. Options are validated at startup.</summary>
    public static IServiceCollection AddRabbitMessaging(this IServiceCollection services, Action<MessagingOptions> configure)
    {
        services.AddOptions<MessagingOptions>()
            .Configure(configure)
            .ValidateDataAnnotations()
            .ValidateOnStart();
        services.TryAddSingleton<RabbitConnection>();
        services.TryAddSingleton<ConsumerRegistry>();
        services.TryAddSingleton<IDeadLetters, RabbitDeadLetters>();
        services.AddHostedService<OutboxRelay>();
        services.AddHostedService<MessageConsumer>();
        services.AddRetention(_ => { });
        services.AddHealthChecks().AddCheck<RabbitMqHealthCheck>(RabbitMqHealthCheck.Name, tags: ["ready"], timeout: TimeSpan.FromSeconds(2));
        return services;
    }

    public static IServiceCollection AddMessageHandler<TMessage, THandler>(this IServiceCollection services)
        where TMessage : IIntegrationMessage
        where THandler : class, IMessageHandler<TMessage>
    {
        services.AddScoped<IMessageHandler<TMessage>, THandler>();
        services.TryAddSingleton<ConsumerRegistry>();
        var descriptor = services.First(d => d.ServiceType == typeof(ConsumerRegistry));
        if (descriptor.ImplementationInstance is ConsumerRegistry registry)
        {
            registry.Register<TMessage>();
        }
        else
        {
            var instance = new ConsumerRegistry();
            instance.Register<TMessage>();
            services.Remove(descriptor);
            services.AddSingleton(instance);
        }

        return services;
    }
}
