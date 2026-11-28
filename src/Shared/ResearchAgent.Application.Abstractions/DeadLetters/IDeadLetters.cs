namespace ResearchAgent.Application.Abstractions.DeadLetters;

/// <summary>The messages this service could not handle, parked after their last retry.</summary>
public interface IDeadLetters
{
    /// <summary>The service these dead letters belong to.</summary>
    string Service { get; }

    /// <summary>Moves up to <paramref name="maxMessages"/> dead letters back to the main queue and returns how many moved.</summary>
    Task<int> ReplayAsync(int maxMessages, CancellationToken cancellationToken);
}
