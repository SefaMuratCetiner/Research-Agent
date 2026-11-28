using Dapper;
using Npgsql;
using ResearchAgent.Ai.Abstractions.ModelCalls;
using ResearchAgent.SharedKernel;

namespace AgentExecution.Adapters;

/// <summary>
/// Stores responses outside the step's transaction, one autocommit statement each, so a crash mid-step keeps every
/// call already paid for.
/// </summary>
public sealed class ModelCallStore(NpgsqlDataSource dataSource) : IModelCallStore
{
    public async Task<StoredModelCall?> FindAsync(string callKey, CancellationToken cancellationToken)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        var row = await connection.QuerySingleOrDefaultAsync<Row>(new CommandDefinition(
            """
            SELECT call_key AS CallKey, purpose AS Purpose, provider AS Provider, model AS Model, response_text AS ResponseText,
                   input_tokens AS InputTokens, output_tokens AS OutputTokens, cost_usd AS CostUsd, latency_ms AS LatencyMs,
                   created_at AS CreatedAt
            FROM model_calls WHERE call_key = @CallKey
            """, new { CallKey = callKey }, cancellationToken: cancellationToken));
        return row is null
            ? null
            : new StoredModelCall(row.CallKey, row.Purpose, row.Provider, row.Model, row.ResponseText, row.InputTokens, row.OutputTokens,
                Money.FromUsd(row.CostUsd), row.LatencyMs, row.CreatedAt);
    }

    public async Task SaveAsync(StoredModelCall modelCall, CancellationToken cancellationToken)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        await connection.ExecuteAsync(new CommandDefinition(
            """
            INSERT INTO model_calls (call_key, purpose, provider, model, response_text, input_tokens, output_tokens, cost_usd, latency_ms, created_at)
            VALUES (@CallKey, @Purpose, @Provider, @Model, @ResponseText, @InputTokens, @OutputTokens, @CostUsd, @LatencyMs, @CreatedAt)
            ON CONFLICT (call_key) DO NOTHING
            """,
            new
            {
                modelCall.CallKey,
                modelCall.Purpose,
                modelCall.Provider,
                modelCall.Model,
                modelCall.ResponseText,
                modelCall.InputTokens,
                modelCall.OutputTokens,
                CostUsd = modelCall.Cost.Usd,
                LatencyMs = modelCall.LatencyMilliseconds,
                modelCall.CreatedAt,
            }, cancellationToken: cancellationToken));
    }

    private sealed class Row
    {
        public string CallKey { get; init; } = default!;
        public string Purpose { get; init; } = default!;
        public string Provider { get; init; } = default!;
        public string Model { get; init; } = default!;
        public string ResponseText { get; init; } = default!;
        public long InputTokens { get; init; }
        public long OutputTokens { get; init; }
        public decimal CostUsd { get; init; }
        public long LatencyMs { get; init; }
        public DateTimeOffset CreatedAt { get; init; }
    }
}
