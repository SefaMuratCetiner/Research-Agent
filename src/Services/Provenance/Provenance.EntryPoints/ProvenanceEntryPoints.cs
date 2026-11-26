using Microsoft.Extensions.DependencyInjection;
using Provenance.EntryPoints.RecordMessage;
using ResearchAgent.Contracts.Operations;
using ResearchAgent.Contracts.Runs;
using ResearchAgent.Contracts.Sources;
using ResearchAgent.Contracts.Steps;
using ResearchAgent.Contracts.Usage;
using ResearchAgent.Messaging;
using ResearchAgent.Web;

namespace Provenance.EntryPoints;

public static class ProvenanceEntryPoints
{
    /// <summary>Every event that matters for audit: run lifecycle, step results, captured sources, each priced call and operator replays.</summary>
    public static IServiceCollection AddProvenanceEntryPoints(this IServiceCollection services) => services
        .AddEndpoints(typeof(ProvenanceEntryPoints).Assembly)
        .AddMessageHandler<ResearchRunStartedV1, LedgerConsumer<ResearchRunStartedV1>>()
        .AddMessageHandler<ResearchRunCompletedV1, LedgerConsumer<ResearchRunCompletedV1>>()
        .AddMessageHandler<AgentStepCompletedV1, LedgerConsumer<AgentStepCompletedV1>>()
        .AddMessageHandler<AgentStepFailedV1, LedgerConsumer<AgentStepFailedV1>>()
        .AddMessageHandler<SourcesCapturedV1, LedgerConsumer<SourcesCapturedV1>>()
        .AddMessageHandler<TokenUsageRecordedV1, LedgerConsumer<TokenUsageRecordedV1>>()
        .AddMessageHandler<DeadLettersReplayedV1, LedgerConsumer<DeadLettersReplayedV1>>();
}
