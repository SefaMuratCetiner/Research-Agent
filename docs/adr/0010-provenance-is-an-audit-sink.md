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
