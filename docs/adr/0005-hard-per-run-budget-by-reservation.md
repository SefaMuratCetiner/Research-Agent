# 5. Hard per-run budget enforced by reservation

- **Status:** accepted (implemented), 2026-11-24

## Context

Each run may cost at most $0.50, or less when the request says so, and sub-researchers spend in parallel.

## Options

- Enforce from usage events after the fact.
- Reserve a cap per step before dispatch and enforce it per call.

## Decision

Orchestration reserves each step's cap before sending its command; Agent Execution's budget decorator refuses any call that would pass the cap; actual usage is charged on completion.

## Consequences

The cap holds under parallel work, prompt injection or loops. A wrong price table under-reserves, so missing prices fail startup.
