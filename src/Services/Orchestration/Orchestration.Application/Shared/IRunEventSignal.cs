namespace Orchestration.Application.Shared;

/// <summary>Wakes SSE streams when a run gets a new event, so they read the log instead of polling it.</summary>
public interface IRunEventSignal
{
    /// <summary>Completes when the run gets a new event or the timeout passes, whichever is first.</summary>
    Task WaitAsync(Guid runId, TimeSpan timeout, CancellationToken cancellationToken);
}
