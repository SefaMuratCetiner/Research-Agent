# 2. Durable run state in Postgres, not a workflow engine

- **Status:** accepted (implemented), 2026-11-24

## Context

Runs must survive crashes and resume partway without paying twice.

## Options

- Temporal or Dapr Workflows: strong guarantees, a new platform to run.
- Postgres state machine with outbox, inbox and leases: in-house, fits one workflow shape.

## Decision

The `ResearchRun` aggregate persists each step with its outbox message in one transaction; a recovery job re-dispatches expired leases.

## Consequences

No extra platform. Adding many new workflow shapes later would mean more hand-written orchestration, which is the signal to revisit.
