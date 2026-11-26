namespace ResearchAgent.Persistence;

/// <summary>DDL for the outbox and inbox tables. Each service copies it into its own first migration script.</summary>
public static class CommonTables
{
    public const string OutboxAndInbox =
        """
        CREATE TABLE outbox (
            id uuid PRIMARY KEY,
            type text NOT NULL,
            payload jsonb NOT NULL,
            occurred_at timestamptz NOT NULL,
            trace_parent text NULL,
            correlation_id uuid NULL,
            published_at timestamptz NULL,
            attempts int NOT NULL DEFAULT 0,
            last_error text NULL);
        CREATE INDEX ix_outbox_unpublished ON outbox (occurred_at) WHERE published_at IS NULL;
        CREATE TABLE inbox (
            message_id uuid NOT NULL,
            consumer text NOT NULL,
            processed_at timestamptz NOT NULL,
            PRIMARY KEY (message_id, consumer));
        """;
}
