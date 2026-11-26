using Knowledge.EntryPoints.ArchiveRun;
using Knowledge.EntryPoints.EmbedPendingFindings;
using Microsoft.Extensions.DependencyInjection;
using ResearchAgent.Contracts.Runs;
using ResearchAgent.Messaging;
using ResearchAgent.Web;

namespace Knowledge.EntryPoints;

/// <summary>Registration entry point of the entry-point ring: endpoints, the consumer and the embedding job.</summary>
public static class KnowledgeEntryPoints
{
    public static IServiceCollection AddKnowledgeEntryPoints(this IServiceCollection services)
    {
        services.AddMessageHandler<ResearchRunCompletedV1, ResearchRunCompletedConsumer>();
        services.AddHostedService<EmbeddingJob>();
        services.AddEndpoints(typeof(KnowledgeEntryPoints).Assembly);
        return services;
    }
}
