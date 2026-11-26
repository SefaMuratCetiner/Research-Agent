using System.Text.Json;
using Dapper;
using Orchestration.Application.Abstractions;
using ResearchAgent.Persistence;
using ResearchAgent.SharedKernel;

namespace Orchestration.Adapters;

/// <summary>Appends progress events in the unit of work; a trigger notifies SSE listeners on commit.</summary>
public sealed class RunEventLog(IDbSession session, IClock clock) : IRunEventLog
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public async Task AppendAsync(Guid runId, string type, object data, CancellationToken cancellationToken)
    {
        var (connection, transaction) = await session.GetAsync(cancellationToken);
        await connection.ExecuteAsync(new CommandDefinition(
            "INSERT INTO run_events (run_id, type, data, occurred_at) VALUES (@RunId, @Type, @Data::jsonb, @Now)",
            new { RunId = runId, Type = type, Data = JsonSerializer.Serialize(data, Json), Now = clock.UtcNow },
            transaction, cancellationToken: cancellationToken));
    }
}
