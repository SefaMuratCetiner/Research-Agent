CREATE EXTENSION IF NOT EXISTS vector;

CREATE TABLE reports (
    run_id uuid PRIMARY KEY,
    question text NOT NULL,
    status text NOT NULL,
    title text NOT NULL,
    summary text NOT NULL,
    report jsonb NOT NULL,
    spent_usd numeric(12, 6) NOT NULL,
    completed_at timestamptz NOT NULL,
    archived_at timestamptz NOT NULL);
CREATE INDEX ix_reports_completed ON reports (completed_at DESC);

-- Verified findings never go stale; every one stays reusable.
CREATE TABLE knowledge_findings (
    finding_id uuid PRIMARY KEY,
    run_id uuid NOT NULL,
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
    embedding vector(1536) NULL,
    embedding_model text NULL,
    tsv tsvector GENERATED ALWAYS AS (to_tsvector('english', claim || ' ' || quote || ' ' || title)) STORED,
    archived_at timestamptz NOT NULL);
CREATE INDEX ix_findings_embedding ON knowledge_findings USING hnsw (embedding vector_cosine_ops);
CREATE INDEX ix_findings_tsv ON knowledge_findings USING gin (tsv);
CREATE INDEX ix_findings_pending ON knowledge_findings (archived_at) WHERE embedding IS NULL;
CREATE INDEX ix_findings_run ON knowledge_findings (run_id);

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
