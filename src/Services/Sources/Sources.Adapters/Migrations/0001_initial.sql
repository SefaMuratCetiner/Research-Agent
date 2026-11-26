-- Snapshots are immutable: a row is never updated. Citations point into text by character offset.
CREATE TABLE snapshots (
    id uuid PRIMARY KEY,
    run_id uuid NULL,
    url text NOT NULL,
    final_url text NOT NULL,
    title text NOT NULL,
    text text NOT NULL,
    content_hash text NOT NULL,
    content_type text NOT NULL,
    status_code int NOT NULL,
    retrieved_at timestamptz NOT NULL);
CREATE UNIQUE INDEX ux_snapshots_run_url ON snapshots (run_id, url) WHERE run_id IS NOT NULL;
CREATE INDEX ix_snapshots_hash ON snapshots (content_hash);

CREATE FUNCTION snapshots_immutable() RETURNS trigger AS $$
BEGIN
    RAISE EXCEPTION 'snapshots are immutable';
END;
$$ LANGUAGE plpgsql;
CREATE TRIGGER snapshots_no_update BEFORE UPDATE ON snapshots FOR EACH ROW EXECUTE FUNCTION snapshots_immutable();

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
