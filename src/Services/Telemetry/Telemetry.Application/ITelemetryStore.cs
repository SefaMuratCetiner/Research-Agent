namespace Telemetry.Application;

public interface ITelemetryStore
{
    Task SaveAsync(IReadOnlyList<HttpExchange> exchanges, IReadOnlyList<ErrorRecord> errors, CancellationToken cancellationToken);
}
