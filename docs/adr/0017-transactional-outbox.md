# 17. Transactional outbox for every published message

- **Status:** accepted (implemented), 2026-11-27

## Context

A service that changes its state and then publishes to RabbitMQ can crash between the two. The state change is then kept but the message is lost, or the message goes out for a change that was rolled back.

## Options

- Publish after commit and accept the gap.
- Two-phase commit between Postgres and RabbitMQ.
- Write the message to an `outbox` table in the same transaction, and relay it afterwards.

## Decision

`UnitOfWork.Enqueue` queues messages. `CommitAsync` writes them to `outbox` in the same transaction as the state change, with `trace_parent` and `correlation_id`. `OutboxRelay` claims unpublished rows with `FOR UPDATE SKIP LOCKED` (batch 50, poll 500 ms), publishes them with publisher confirms and a 10-second timeout, then marks them published.

## Consequences

Delivery is at-least-once: a crash after publish but before the mark sends the row again, so every consumer must be idempotent (ADR 18). Messages can arrive up to one poll interval late.

## Review (2026-11-27)

- Correct: rows and state commit together, `SKIP LOCKED` lets several relays share the table, and a failed batch rolls back the marks, so nothing is lost.
- Gap, medium: messages are published with `mandatory: false`. A message whose routing key has no bound queue yet is dropped by the broker but still confirmed, so the row is marked published. This happens on a first start, because Orchestration does not wait for the consumers to declare their queues. Fix: publish with `mandatory: true`. With confirm tracking, RabbitMQ.Client 7 then throws on a returned message and the row stays unpublished.
- Gap, medium: one row that always fails, such as an oversized body, fails the whole batch on every poll and blocks all rows behind it. `attempts` is only incremented on success and `last_error` is never written. Fix: publish row by row, record `attempts` and `last_error` on failure, and skip a row after N attempts.
- Gap, medium: published rows are never deleted. Add a daily cleanup of rows published more than 7 days ago.

## Fixes (2026-11-27)

- Fixed: the relay publishes row by row with `mandatory: true`. A returned or refused message raises, the row records `attempts`, `last_attempt_at` and `last_error`, backs off exponentially (up to 300 s) and is parked after 20 attempts.
- Fixed: published rows older than 7 days are deleted by the retention job.
- Fixed: the relay starts a producer span per message, and the row records who caused it (`actor`).
