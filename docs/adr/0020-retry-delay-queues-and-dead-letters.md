# 20. Retries through delay queues, then a dead-letter queue

- **Status:** accepted (implemented), 2026-11-27

## Context

A handler can fail for a transient reason, such as a dependency being down, or a permanent one, such as invalid data. Requeueing at once would spin hot on a poison message and block the queue.

## Options

- `BasicNack` with requeue.
- Per-service delay queues with a TTL that route back to the main queue, then a dead-letter queue, with an `x-attempt` header.
- A broker plugin for delayed messages.

## Decision

`DeliveryPolicy` maps the outcome. Success, `NotFound`, `Conflict` and `Forbidden` are acknowledged. `Validation` is dead-lettered at once. Anything else, including exceptions, is retried. A retry is published to `<service>.retry.<n>` (5 s, 30 s, 120 s), whose TTL dead-letters it back to the main queue with `x-attempt` + 1. After the last delay it goes to `<service>.dlq` with `x-failure-reason`. `POST /admin/dead-letters/replay` moves dead letters back to the main queue with the attempt count reset.

## Consequences

A poison message never blocks the queue, and an outage of up to about 2.5 minutes heals itself. Dead letters wait for a person. Ordering within a queue is not kept across retries, which the saga tolerates.

## Review (2026-11-27)

- Correct: the attempt arithmetic gives 4 attempts (1 + 3 retries), and the delay queues route back through the default exchange to the right queue.
- Gap, medium: the replay endpoint is only in Orchestration and replays only `orchestration.dlq`. Dead letters in Agent Execution, Sources, Knowledge and Provenance have no replay path except the RabbitMQ management UI. The replay is also not audited.
- Gap, low: retry and dead-letter copies are published on the consumer channel without publisher confirms, and the original is acknowledged right after. If the broker fails in between, the message can be lost. Publish them on a confirming channel, or wait for the confirm before the ack.
- Gap, low: a body that cannot be deserialized goes through all retries before reaching the dead-letter queue (ADR 14).

## Fixes (2026-11-27)

- Fixed: every service with a queue serves `POST /admin/dead-letters/replay` for its own dead-letter queue, and each replay is audited with the caller (ADR 10).
- Fixed: retry and dead-letter copies are published with confirms (ADR 19), and undeserializable bodies are dead-lettered at once (ADR 14).
