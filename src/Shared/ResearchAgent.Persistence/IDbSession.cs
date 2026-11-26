using Npgsql;

namespace ResearchAgent.Persistence;

/// <summary>Gives repositories the connection and transaction of the current unit of work.</summary>
public interface IDbSession
{
    Task<(NpgsqlConnection Connection, NpgsqlTransaction Transaction)> GetAsync(CancellationToken cancellationToken);
}
