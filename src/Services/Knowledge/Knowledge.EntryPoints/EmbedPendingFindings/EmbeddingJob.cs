using Knowledge.Application.EmbedPendingFindings;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using ResearchAgent.Application.Abstractions.Mediator;

namespace Knowledge.EntryPoints.EmbedPendingFindings;

/// <summary>
/// Embeds newly archived findings in batches every 10 seconds. Recall works on full text until they are embedded.
/// Expected failures are logged by the use-case pipeline; this job logs only crashes.
/// </summary>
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
                    var result = await scope.ServiceProvider.GetRequiredService<ISender>().Send(new EmbedPendingFindingsCommand(BatchSize), stoppingToken);
                    embedded = result.IsSuccess ? result.Value : 0;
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

    [LoggerMessage(Level = LogLevel.Warning, Message = "Embedding pending findings failed.")]
    private static partial void LogEmbeddingCrashed(ILogger logger, Exception exception);
}
