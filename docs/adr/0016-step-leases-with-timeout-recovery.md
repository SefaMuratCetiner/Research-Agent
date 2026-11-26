# 16. Step leases with timeout recovery

- **Status:** accepted (implemented), 2026-11-27

## Context

A worker can crash or hang in the middle of a step. A message that is never answered would leave the run waiting forever.

## Options

- Rely on broker redelivery alone.
- Give each step a lease. A background job sends expired steps again, up to a maximum number of attempts.

## Decision

Each `RunStep` gets `LeaseUntil = dispatch time + lease per role` (Planner 180 s, SubResearcher 480 s, Verifier 480 s, Synthesizer 360 s, ReportChecker 360 s). `LeaseRecoveryJob` runs every 30 s, finds runs with expired open steps, and for each sends `RecoverRunLeasesCommand`. Each expired step gets attempt + 1 and a new lease. After `MaxAttempts` (3) the step fails with `orchestration.lease_expired`. A result from an older attempt is still accepted while the step is open, because model responses are reused.

## Consequences

A crashed worker costs at most one lease period. The lease must be longer than a slow but healthy step, or healthy work is duplicated.

## Review (2026-11-27)

- Gap, high: the lease starts when the step is dispatched, not when a worker starts it. Each Agent Execution replica handles one message at a time (see ADR 19), and up to 4 more wait in its prefetch buffer. A step that waits behind a long SubResearcher can expire before it starts, so it is sent again and run twice.
- Gap, high: a re-sent step gets the same budget again, and the old attempt keeps spending in parallel. Model calls that finished are reused, but calls still in flight are paid twice, and only the winning attempt's cost is charged. Fix: reserve a fresh step budget from the run's available budget on each redispatch, and charge the cost reported by every attempt, including stale ones.
- Correct: recovery is idempotent. It runs through the use-case pipeline with `FOR UPDATE`, so two replicas of the job cannot both redispatch the same step.

## Fixes (2026-11-27)

- Mitigated: each replica now runs up to `Prefetch` messages at once (ADR 19), so steps no longer wait behind a long SubResearcher. The lease still starts at dispatch; starting it when a worker picks the step up remains open.
- Fixed: all attempts and redeliveries of a step share one budget row in `step_budgets` (`PostgresStepBudgetLedger`). Reservations are atomic updates, the first attempt to report closes the step and is charged spent plus reserved across all attempts, and later attempts stop. Tested in `MessagingHardeningTests` with 20 parallel reservations.
