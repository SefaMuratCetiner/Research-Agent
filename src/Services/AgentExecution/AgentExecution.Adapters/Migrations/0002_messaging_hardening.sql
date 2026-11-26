-- Who caused each outbox row, parking of rows that keep failing, and the indexes the retention job deletes by.
-- Same as ResearchAgent.Persistence.CommonTables.MessagingHardening.
ALTER TABLE outbox ADD COLUMN actor text NULL, ADD COLUMN last_attempt_at timestamptz NULL, ADD COLUMN parked_at timestamptz NULL;
DROP INDEX ix_outbox_unpublished;
CREATE INDEX ix_outbox_unpublished ON outbox (occurred_at) WHERE published_at IS NULL AND parked_at IS NULL;
CREATE INDEX ix_outbox_published ON outbox (published_at) WHERE published_at IS NOT NULL;
CREATE INDEX ix_inbox_processed ON inbox (processed_at);

-- One budget per step, shared by every attempt and redelivery of it. Reservations are atomic updates, so two
-- attempts running at once can never spend past the cap together. The first attempt to report closes it.
CREATE TABLE step_budgets (
    step_id uuid PRIMARY KEY,
    run_id uuid NOT NULL,
    cap_usd numeric(12, 6) NOT NULL,
    spent_usd numeric(12, 6) NOT NULL DEFAULT 0,
    reserved_usd numeric(12, 6) NOT NULL DEFAULT 0,
    opened_at timestamptz NOT NULL,
    closed_at timestamptz NULL,
    CHECK (spent_usd >= 0 AND reserved_usd >= 0));
CREATE INDEX ix_step_budgets_run ON step_budgets (run_id);
CREATE INDEX ix_step_budgets_closed ON step_budgets (closed_at) WHERE closed_at IS NOT NULL;

-- Runs that ended (completed, failed or cancelled). Their open steps stop before the next priced call.
CREATE TABLE finished_runs (
    run_id uuid PRIMARY KEY,
    finished_at timestamptz NOT NULL);
CREATE INDEX ix_finished_runs_time ON finished_runs (finished_at);
