using System.Reflection;
using Dapper;
using Npgsql;
using Telemetry.Application;

namespace Telemetry.Adapters;

public sealed class TelemetryStore(NpgsqlDataSource dataSource) : ITelemetryStore
{
    public async Task SaveAsync(IReadOnlyList<HttpExchange> exchanges, IReadOnlyList<ErrorRecord> errors, CancellationToken cancellationToken)
    {
        if (exchanges.Count == 0 && errors.Count == 0)
        {
            return;
        }

        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        if (exchanges.Count > 0)
        {
            await connection.ExecuteAsync(new CommandDefinition(
                """
                INSERT INTO http_exchanges (trace_id, span_id, parent_span_id, service, direction, method, route, url, status_code,
                    duration_ms, started_at, is_error, error_type)
                VALUES (@TraceId, @SpanId, @ParentSpanId, @Service, @Direction, @Method, @Route, @Url, @StatusCode, @DurationMs,
                    @StartedAt, @IsError, @ErrorType)
                ON CONFLICT (trace_id, span_id) DO NOTHING
                """, exchanges, transaction, cancellationToken: cancellationToken));
        }

        if (errors.Count > 0)
        {
            await connection.ExecuteAsync(new CommandDefinition(
                """
                INSERT INTO error_log (service, trace_id, span_id, source, message, exception_type, stack_trace, occurred_at)
                VALUES (@Service, @TraceId, @SpanId, @Source, @Message, @ExceptionType, @StackTrace, @OccurredAt)
                """, errors, transaction, cancellationToken: cancellationToken));
        }

        await transaction.CommitAsync(cancellationToken);
    }
}

public static class AdaptersModule
{
    public static Assembly MigrationsAssembly => typeof(AdaptersModule).Assembly;
}
