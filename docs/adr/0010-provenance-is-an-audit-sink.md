# 10. Provenance is an audit sink, not an authority

- **Status:** accepted (implemented), 2026-11-24

## Context

The owner wants a trace and cost history per run, but budget and citations must be enforced on the execution path.

## Options

- Provenance enforces budget and serves citations to the verifier.
- Provenance only records and reports.

## Decision

Provenance consumes events into an append-only ledger and serves timelines and cost rollups; Orchestration enforces the budget and Sources serves snapshots for verification.

## Consequences

Provenance can be down without stopping a run, and its numbers may lag by seconds. Cost appears in two places (Orchestration's ledger for control, Provenance for audit), which a reconciliation query can compare.

## Review (2026-11-27)

- Correct: the ledger is append-only, enforced by a trigger that refuses `UPDATE` and `DELETE`, and deduplicated by `message_id`.
- Gap, medium: entries record the message but not who caused it, the trace id, the correlation id or the outcome. HTTP-only actions such as the dead-letter replay are not recorded at all.

## Fixes (2026-11-27)

- Fixed: ledger entries now carry `trace_id`, `correlation_id`, `actor` and `outcome` (migration `0002_messaging_hardening.sql`). The actor travels as the `x-actor` message header from the `X-Caller-Id` request header.
- Fixed: a dead-letter replay in any service publishes `DeadLettersReplayedV1` with the caller, and Provenance records it.
