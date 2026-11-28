using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using ResearchAgent.Application.Abstractions.MessageHandling;
using ResearchAgent.Contracts.Common;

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
        services.TryAddSingleton<DeadLetterReplayer>();
        services.AddHostedService<OutboxRelay>();
        services.AddHostedService<MessageConsumer>();
        services.AddRetention(_ => { });
        services.AddHealthChecks().AddCheck<RabbitMqHealthCheck>(RabbitMqHealthCheck.Name, tags: ["ready"], timeout: TimeSpan.FromSeconds(2));
        return services;
    }

    /// <summary>
    /// Registers the retention job with the outbox and inbox rules. Call it again with more rules for a service's
    /// own tables; the job and the default rules are added once.
    /// </summary>
    public static IServiceCollection AddRetention(this IServiceCollection services, Action<RetentionOptions> configure, params RetentionRule[] extra)
    {
        if (!services.Any(d => d.ServiceType == typeof(RetentionJob)))
        {
            services.AddOptions<RetentionOptions>().BindConfiguration(RetentionOptions.SectionName).Configure(configure)
                .ValidateDataAnnotations().ValidateOnStart();
            services.AddSingleton<RetentionJob>();
            services.AddHostedService(sp => sp.GetRequiredService<RetentionJob>());
            services.AddSingleton(sp => new RetentionRule(
                "outbox", "published_at IS NOT NULL AND published_at < @Cutoff",
                TimeSpan.FromDays(sp.GetRequiredService<IOptions<RetentionOptions>>().Value.OutboxDays)));
            services.AddSingleton(sp => new RetentionRule(
                "inbox", "processed_at < @Cutoff",
                TimeSpan.FromDays(sp.GetRequiredService<IOptions<RetentionOptions>>().Value.InboxDays)));
        }

        foreach (var rule in extra)
        {
            services.AddSingleton(rule);
        }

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
