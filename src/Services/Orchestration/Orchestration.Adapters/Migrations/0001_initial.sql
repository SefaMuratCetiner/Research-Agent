CREATE TABLE research_runs (
    id uuid PRIMARY KEY,
    question text NOT NULL,
    budget_usd numeric(12, 6) NOT NULL,
    idempotency_key text NULL UNIQUE,
    status text NOT NULL,
    created_at timestamptz NOT NULL,
    updated_at timestamptz NOT NULL,
    completed_at timestamptz NULL,
    failure_code text NULL,
    report jsonb NULL,
    plan jsonb NOT NULL DEFAULT '[]',
    version int NOT NULL);

CREATE TABLE run_steps (
    id uuid PRIMARY KEY,
    run_id uuid NOT NULL REFERENCES research_runs (id),
    role text NOT NULL,
    status text NOT NULL,
    attempt int NOT NULL,
    sub_question text NULL,
    queries jsonb NOT NULL DEFAULT '[]',
    reserved_usd numeric(12, 6) NOT NULL,
    charged_usd numeric(12, 6) NOT NULL,
    dispatched_at timestamptz NOT NULL,
    lease_until timestamptz NOT NULL,
    completed_at timestamptz NULL,
    error_code text NULL);
CREATE INDEX ix_run_steps_run ON run_steps (run_id);
CREATE INDEX ix_run_steps_open_lease ON run_steps (lease_until) WHERE status = 'Dispatched';

CREATE TABLE findings (
    run_id uuid NOT NULL REFERENCES research_runs (id),
    id uuid NOT NULL,
    step_id uuid NULL,
    claim text NOT NULL,
    quote text NOT NULL,
    snapshot_id uuid NOT NULL,
    start_offset int NOT NULL,
    end_offset int NOT NULL,
    url text NOT NULL,
    title text NOT NULL,
    retrieved_at timestamptz NOT NULL,
    content_hash text NOT NULL,
    extracted_by text NOT NULL,
    quote_matched boolean NULL,
    support text NULL,
    judge_provider text NULL,
    PRIMARY KEY (run_id, id));

CREATE TABLE run_events (
    sequence bigserial PRIMARY KEY,
    run_id uuid NOT NULL,
    type text NOT NULL,
    data jsonb NOT NULL,
    occurred_at timestamptz NOT NULL);
CREATE INDEX ix_run_events_run ON run_events (run_id, sequence);

CREATE FUNCTION notify_run_event() RETURNS trigger AS $$
BEGIN
    PERFORM pg_notify('run_events', NEW.run_id::text);
    RETURN NEW;
END;
$$ LANGUAGE plpgsql;
CREATE TRIGGER run_events_notify AFTER INSERT ON run_events FOR EACH ROW EXECUTE FUNCTION notify_run_event();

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
