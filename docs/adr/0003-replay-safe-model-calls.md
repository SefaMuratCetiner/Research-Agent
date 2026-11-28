# 3. Replay-safe model calls through a call log

- **Status:** accepted (implemented), 2026-11-24

## Context

A repeated step must not spend the budget again, and Agent Execution holds no workflow state.

## Options

- Accept double spend on crash.
- Cache responses by a deterministic call key in a small store owned by Agent Execution.

## Decision

Every model call has a key built from run, step, purpose and item (not the attempt), and its response is stored in `agent_db.model_calls` before the role continues.

## Consequences

Resume is cheap and calls are debuggable. Agent Execution is no longer storage-free, but it still owns no workflow state; the cache needs a retention job.

## Review (2026-11-27)

- Correct: the call key leaves out the attempt, and the store inserts with `ON CONFLICT DO NOTHING`, so a retry or a resumed step reuses finished calls.
- Gap, medium: the retention job named above was never built. `model_calls` grows forever.
- Gap, high: two attempts of the same step that run at the same time both miss the cache for calls still in flight, and both pay. See ADR 16.

## Fixes (2026-11-27)

- Fixed: `model_calls` rows older than 30 days are deleted by the retention job (`RetentionJob` in `ResearchAgent.Persistence`, rule in `AgentExecutionHost`).
- Mitigated: attempts of one step now share one budget in `step_budgets`, so two attempts running at once can never spend past the step cap together, and the step is charged everything any attempt spent or still holds. A call in flight in both attempts can still be paid twice inside that cap.
