using Microsoft.Extensions.Logging;
using ResearchAgent.Application.Abstractions.Pipeline;
using ResearchAgent.SharedKernel;

namespace ResearchAgent.ServiceDefaults;

/// <summary>The logging adapter behind <see cref="IUseCaseLog"/>: one structured warning per expected failure.</summary>
public sealed partial class UseCaseLog(ILogger<UseCaseLog> logger) : IUseCaseLog
{
    public void Failed(string request, AppError failure, TimeSpan elapsed, Guid? correlationId)
    {
        using var scope = logger.BeginScope(new Dictionary<string, object?> { ["CorrelationId"] = correlationId });
        LogFailure(logger, request, failure.Code, failure.Type, elapsed.TotalMilliseconds);
    }

    [LoggerMessage(EventId = 4000, Level = LogLevel.Warning,
        Message = "{Request} failed with {ErrorCode} ({ErrorType}) after {ElapsedMs:0.0} ms")]
    private static partial void LogFailure(ILogger logger, string request, string errorCode, ErrorType errorType, double elapsedMs);
}
