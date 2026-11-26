-- Who caused each outbox row, parking of rows that keep failing, and the indexes the retention job deletes by.
-- Same as ResearchAgent.Persistence.CommonTables.MessagingHardening.
ALTER TABLE outbox ADD COLUMN actor text NULL, ADD COLUMN last_attempt_at timestamptz NULL, ADD COLUMN parked_at timestamptz NULL;
DROP INDEX ix_outbox_unpublished;
CREATE INDEX ix_outbox_unpublished ON outbox (occurred_at) WHERE published_at IS NULL AND parked_at IS NULL;
CREATE INDEX ix_outbox_published ON outbox (published_at) WHERE published_at IS NOT NULL;
CREATE INDEX ix_inbox_processed ON inbox (processed_at);
