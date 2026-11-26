# 9. Orchestration never calls a model

- **Status:** accepted (implemented), 2026-11-24

## Context

Workflow decisions should be deterministic and testable, while model calls are slow, costly and nondeterministic.

## Options

- The orchestrator calls models for planning and synthesis itself.
- Every model-backed step is a role command to a stateless worker.

## Decision

Planner, sub-researcher, verifier, synthesizer and report checker are roles in Agent Execution, each started by an `Execute*V1` command and answered with `AgentStepCompletedV1` or `AgentStepFailedV1`.

## Consequences

Orchestration is tested without fakes for models, and all model work scales in one place. Every step pays a message round trip, which is small next to model latency.
