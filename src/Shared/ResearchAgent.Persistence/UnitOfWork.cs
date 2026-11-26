using System.Data;
using System.Diagnostics;
using Dapper;
using Npgsql;
using ResearchAgent.Application.Abstractions;
using ResearchAgent.Contracts;
using ResearchAgent.SharedKernel;

namespace ResearchAgent.Persistence;

/// <summary>Gives repositories the connection and transaction of the current unit of work.</summary>
public interface IDbSession
{
    Task<(NpgsqlConnection Connection, NpgsqlTransaction Transaction)> GetAsync(CancellationToken cancellationToken);
}

/// <summary>Set by the message consumer so the inbox row is written in the same transaction as the handler's work.</summary>
public interface IInboxRecorder
{
    void RecordProcessed(Guid messageId, string consumer);
}

/// <summary>
/// Scoped per HTTP request or message. Opens its transaction lazily, writes queued outbox rows and the inbox row on
/// commit, and commits once.
/// </summary>
public sealed class UnitOfWork(NpgsqlDataSource dataSource, IClock clock, ICorrelationContext correlation)
    : IUnitOfWork, IOutbox, IDbSession, IInboxRecorder, IAsyncDisposable
{
    private readonly List<(IIntegrationMessage Message, Guid? CorrelationId)> _pending = [];
    private NpgsqlConnection? _connection;
    private NpgsqlTransaction? _transaction;
    private (Guid MessageId, string Consumer)? _inbox;

    public bool HasCommitted { get; private set; }

    public async Task<(NpgsqlConnection Connection, NpgsqlTransaction Transaction)> GetAsync(CancellationToken cancellationToken)
    {
        if (HasCommitted)
        {
            throw new InvalidOperationException("The unit of work has already committed.");
        }

        if (_connection is null)
        {
            _connection = await dataSource.OpenConnectionAsync(cancellationToken);
            _transaction = await _connection.BeginTransactionAsync(IsolationLevel.ReadCommitted, cancellationToken);
        }

        return (_connection, _transaction!);
    }

    /// <summary>Queues a message. Without an explicit correlation id it takes the scope's one.</summary>
    public void Enqueue(IIntegrationMessage message, Guid? correlationId = null) =>
        _pending.Add((message, correlationId ?? correlation.CorrelationId));

    public void RecordProcessed(Guid messageId, string consumer) => _inbox = (messageId, consumer);

    /// <summary>True when a duplicate delivery was detected on commit and nothing was written.</summary>
    public bool WasDuplicate { get; private set; }

    public async Task CommitAsync(CancellationToken cancellationToken)
    {
        if (HasCommitted)
        {
            return;
        }

        if (_connection is null && _pending.Count == 0 && _inbox is null)
        {
            HasCommitted = true;
            return;
        }

        var (connection, transaction) = await GetAsync(cancellationToken);

        if (_inbox is { } inbox)
        {
            var inserted = await connection.ExecuteAsync(new CommandDefinition(
                """
                INSERT INTO inbox (message_id, consumer, processed_at) VALUES (@MessageId, @Consumer, @Now)
                ON CONFLICT (message_id, consumer) DO NOTHING
                """,
                new { inbox.MessageId, inbox.Consumer, Now = clock.UtcNow },
                transaction,
                cancellationToken: cancellationToken));
            if (inserted == 0)
            {
                WasDuplicate = true;
                await RollbackAsync(cancellationToken);
                HasCommitted = true;
                return;
            }
        }

        var traceParent = Activity.Current?.Id;
        foreach (var (message, correlationId) in _pending)
        {
            await connection.ExecuteAsync(new CommandDefinition(
                """
                INSERT INTO outbox (id, type, payload, occurred_at, trace_parent, correlation_id)
                VALUES (@Id, @Type, @Payload::jsonb, @OccurredAt, @TraceParent, @CorrelationId)
                """,
                new
                {
                    Id = Guid.CreateVersion7(),
                    Type = MessageSerializer.TypeName(message),
                    Payload = MessageSerializer.Serialize(message),
                    OccurredAt = clock.UtcNow,
                    TraceParent = traceParent,
                    CorrelationId = correlationId,
                },
                transaction,
                cancellationToken: cancellationToken));
        }

        await transaction.CommitAsync(cancellationToken);
        HasCommitted = true;
        _pending.Clear();
    }

    /// <summary>
    /// Discards the state change and queued messages. The inbox record survives, so a later commit (for an
    /// acknowledged expected failure) still marks the message processed, in a fresh transaction.
    /// </summary>
    public async Task RollbackAsync(CancellationToken cancellationToken)
    {
        if (_transaction is not null && !HasCommitted)
        {
            await _transaction.RollbackAsync(cancellationToken);
            await _transaction.DisposeAsync();
            _transaction = null;
        }

        if (_connection is not null && !HasCommitted)
        {
            await _connection.DisposeAsync();
            _connection = null;
        }

        _pending.Clear();
    }

    public async ValueTask DisposeAsync()
    {
        if (_transaction is not null)
        {
            await _transaction.DisposeAsync();
        }

        if (_connection is not null)
        {
            await _connection.DisposeAsync();
        }
    }
}
