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

    /// <summary>
    /// Added by every service's <c>0002_messaging_hardening.sql</c>: who caused each outbox row, parking of rows that
    /// keep failing, and the indexes the retention job deletes by.
    /// </summary>
    public const string MessagingHardening =
        """
        ALTER TABLE outbox ADD COLUMN actor text NULL, ADD COLUMN last_attempt_at timestamptz NULL, ADD COLUMN parked_at timestamptz NULL;
        DROP INDEX ix_outbox_unpublished;
        CREATE INDEX ix_outbox_unpublished ON outbox (occurred_at) WHERE published_at IS NULL AND parked_at IS NULL;
        CREATE INDEX ix_outbox_published ON outbox (published_at) WHERE published_at IS NOT NULL;
        CREATE INDEX ix_inbox_processed ON inbox (processed_at);
        """;
}
