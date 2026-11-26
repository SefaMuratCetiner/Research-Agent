using Knowledge.Application.Features;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using ResearchAgent.Contracts;
using ResearchAgent.Contracts.Http;
using ResearchAgent.Messaging;
using ResearchAgent.Web;

namespace Knowledge.EntryPoints;

public static class KnowledgeEntryPoints
{
    public static IServiceCollection AddKnowledgeEntryPoints(this IServiceCollection services)
    {
        services.AddScoped<SearchKnowledgeHandler>();
        services.AddScoped<ReportQueriesHandler>();
        services.AddScoped<EmbedPendingFindingsHandler>();
        services.AddMessageHandler<ResearchRunCompletedV1, ArchiveRunHandler>();
        services.AddHostedService<EmbeddingJob>();
        return services;
    }

    public static IEndpointRouteBuilder MapKnowledgeEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapPost("/knowledge/search", async (KnowledgeSearchRequest request, SearchKnowledgeHandler handler, CancellationToken ct) =>
            (await handler.Handle(request, ct)).ToHttp(r => TypedResults.Ok(r))).WithTags("Knowledge");
        app.MapGet("/reports", async (int? limit, ReportQueriesHandler handler, CancellationToken ct) =>
            (await handler.ListAsync(limit ?? 50, ct)).ToHttp(r => TypedResults.Ok(r))).WithTags("Reports");
        app.MapGet("/reports/{runId:guid}", async (Guid runId, ReportQueriesHandler handler, CancellationToken ct) =>
            (await handler.GetAsync(runId, ct)).ToHttp(r => TypedResults.Ok(r))).WithTags("Reports");
        return app;
    }
}

/// <summary>Embeds newly archived findings in batches. Recall works on full text until they are embedded.</summary>
public sealed partial class EmbeddingJob(IServiceScopeFactory scopes, ILogger<EmbeddingJob> logger) : BackgroundService
{
    private const int BatchSize = 64;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(10));
        do
        {
            try
            {
                int embedded;
                do
                {
                    await using var scope = scopes.CreateAsyncScope();
                    var result = await scope.ServiceProvider.GetRequiredService<EmbedPendingFindingsHandler>().Handle(BatchSize, stoppingToken);
                    embedded = result.IsSuccess ? result.Value : 0;
                    if (result.IsFailure)
                    {
                        LogEmbeddingFailed(logger, result.Error.Code, result.Error.Message);
                    }
                }
                while (embedded == BatchSize && !stoppingToken.IsCancellationRequested);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception ex)
            {
                LogEmbeddingCrashed(logger, ex);
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Embedding pending findings failed with {ErrorCode}: {Reason}")]
    private static partial void LogEmbeddingFailed(ILogger logger, string errorCode, string reason);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Embedding pending findings failed.")]
    private static partial void LogEmbeddingCrashed(ILogger logger, Exception exception);
}
