-- Append-only audit ledger. Updates and deletes are refused by trigger.
CREATE TABLE ledger_entries (
    sequence bigint GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    message_id uuid NOT NULL UNIQUE,
    run_id uuid NULL,
    type text NOT NULL,
    payload jsonb NOT NULL,
    recorded_at timestamptz NOT NULL);
CREATE INDEX ix_ledger_run ON ledger_entries (run_id, sequence);
CREATE INDEX ix_ledger_type_time ON ledger_entries (type, recorded_at);

CREATE FUNCTION ledger_append_only() RETURNS trigger AS $$
BEGIN
    RAISE EXCEPTION 'ledger entries are append-only';
END;
$$ LANGUAGE plpgsql;
CREATE TRIGGER ledger_no_update BEFORE UPDATE OR DELETE ON ledger_entries FOR EACH ROW EXECUTE FUNCTION ledger_append_only();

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
