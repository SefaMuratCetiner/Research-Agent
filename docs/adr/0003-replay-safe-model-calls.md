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
