namespace Orchestration.Application.Shared;

/// <summary>Appends progress events that the SSE stream replays in order.</summary>
public interface IRunEventLog
{
    Task AppendAsync(Guid runId, string type, object data, CancellationToken cancellationToken);
}
