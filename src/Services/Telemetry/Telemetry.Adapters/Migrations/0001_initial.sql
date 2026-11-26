-- Request/response and error records. Full application logs live in Elasticsearch.
CREATE TABLE http_exchanges (
    trace_id text NOT NULL,
    span_id text NOT NULL,
    parent_span_id text NULL,
    service text NOT NULL,
    direction text NOT NULL,
    method text NOT NULL,
    route text NULL,
    url text NULL,
    status_code int NULL,
    duration_ms double precision NOT NULL,
    started_at timestamptz NOT NULL,
    is_error boolean NOT NULL,
    error_type text NULL,
    PRIMARY KEY (trace_id, span_id));
CREATE INDEX ix_http_exchanges_time ON http_exchanges (started_at DESC);
CREATE INDEX ix_http_exchanges_errors ON http_exchanges (started_at DESC) WHERE is_error;

CREATE TABLE error_log (
    id bigint GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    service text NOT NULL,
    trace_id text NULL,
    span_id text NULL,
    source text NOT NULL,
    message text NOT NULL,
    exception_type text NULL,
    stack_trace text NULL,
    occurred_at timestamptz NOT NULL);
CREATE INDEX ix_error_log_time ON error_log (occurred_at DESC);
CREATE INDEX ix_error_log_trace ON error_log (trace_id);
