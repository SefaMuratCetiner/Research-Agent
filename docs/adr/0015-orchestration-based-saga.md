# 15. An orchestrated saga (process manager) drives each run

- **Status:** accepted (implemented), 2026-11-27

## Context

A run spans five agent roles in two services and takes minutes. It must keep a budget, fan out to parallel sub-researchers, fan back in, and survive crashes. See ADR 2 and ADR 9.

## Options

- Choreography: each service reacts to the previous service's events.
- Orchestration: one service owns the run state and sends a command for each step.
- A workflow engine (Temporal, Elsa).

## Decision

Orchestration is the process manager. The `ResearchRun` aggregate decides the next steps. Each step is sent as an `Execute<Role>V1` command through the outbox, and results come back as `AgentStepCompletedV1` or `AgentStepFailedV1`. Results for one run are applied one at a time: the run is loaded `FOR UPDATE` and saved with an optimistic version check. A result for a closed step or a newer attempt is rejected as `StaleStepResult` and acknowledged. Cancellation and budget exhaustion end the run.

## Consequences

The whole flow is readable in one aggregate and testable without brokers. Orchestration is the one place to change the flow. Each step is at-least-once, so agent work must be replay-safe (ADR 3).

## Review (2026-11-27)

- Correct: the fan-in barrier is sound. `FOR UPDATE` serialises results per run, and a version mismatch is `Unexpected`, so it is retried, not dropped. Stale and finished-run results are `Conflict`, so they are acknowledged.
- Gap, medium: `Cancel` settles the open steps only in Orchestration. Agent Execution is never told, so in-flight steps keep calling models until they finish, and their results are then rejected. Publish a `ResearchRunCancelledV1` event that Agent Execution records, and have the step scope check it before each model call.
- Gap, high (with ADR 16): when a step is sent again after a lease expires, the old attempt may still be running. Only the first result's cost is charged to the run, so the spend of the other attempt is never counted against the $0.50 cap.

## Fixes (2026-11-27)

- Fixed: Agent Execution consumes `ResearchRunCompletedV1` (sent for completed, failed and cancelled runs) and records the run in `finished_runs`. Open steps of that run get `Stopped` before their next priced call.
- Fixed: a lease-expired step is charged its full reservation, and the step budget is shared by every attempt, so the spend of a losing attempt is counted against the cap (see ADR 16).
