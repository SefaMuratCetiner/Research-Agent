-- Agent Execution keeps no run state. It stores model and search responses by call key, so a resumed step replays
-- them for free, plus its outbox and inbox.
CREATE TABLE model_calls (
    call_key text PRIMARY KEY,
    purpose text NOT NULL,
    provider text NOT NULL,
    model text NOT NULL,
    response_text text NOT NULL,
    input_tokens bigint NOT NULL,
    output_tokens bigint NOT NULL,
    cost_usd numeric(12, 6) NOT NULL,
    latency_ms bigint NOT NULL,
    created_at timestamptz NOT NULL);
CREATE INDEX ix_model_calls_created ON model_calls (created_at);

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
