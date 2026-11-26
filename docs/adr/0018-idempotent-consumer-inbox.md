# 18. Idempotent consumers through an inbox table

- **Status:** accepted (implemented), 2026-11-27

## Context

The outbox and broker redelivery both deliver at-least-once. A message applied twice would double a cost, a finding or a step result.

## Options

- Make every handler idempotent by hand.
- Record each handled message id in an `inbox` table, in the same transaction as the handler's changes.

## Decision

`MessageConsumer` skips a delivery whose `(message_id, consumer)` is already in `inbox`. Otherwise it runs the handler in a new DI scope and unit of work, and `CommitAsync` inserts the inbox row with `ON CONFLICT DO NOTHING` before the outbox rows. If the insert finds a row, the whole transaction is rolled back as a duplicate. An expected failure that is acknowledged still records the inbox row, in a fresh transaction.

## Consequences

Handlers can assume each message is applied once. The check costs one indexed lookup and one insert per message. A redispatched step is a new message with a new id, so it is not deduplicated here. ADR 3 covers replaying its model calls.

## Review (2026-11-27)

- Correct: the inbox row is written in the handler's transaction, so a crash leaves either both or neither. Two concurrent deliveries of the same id cannot both commit.
- Gap, medium: `inbox` rows are never deleted. Keep them longer than the longest redelivery window, which is the retry delays plus a manual dead-letter replay. Cleaning up after 30 days is safe.

## Fixes (2026-11-27)

- Fixed: `inbox` rows older than 30 days are deleted by the retention job.
