# 24. Liveness and readiness endpoints in every service

- **Status:** accepted (partly implemented), 2026-11-27

## Context

Aspire and any container orchestrator must know when a service is up, and when it can do useful work.

## Options

- One endpoint that always answers 200.
- Separate liveness (the process runs) and readiness (its hard dependencies answer).

## Decision

`MapDefaultEndpoints` maps `/alive` (only the `live` checks) and `/health` (all checks) in every service. Readiness must check each hard dependency with a short timeout: the service's Postgres database and RabbitMQ. A dependency the service can run without, such as Tavily or a model provider, reports `Degraded`.

## Consequences

An orchestrator restarts a hung process and holds traffic from a service whose database is down. Checks run often, so they must stay cheap.

## Review (2026-11-27)

- Gap, medium: only Orchestration registers a Postgres check. The other five services report ready with only the `self` check, and no service checks RabbitMQ. Add `PostgresHealthCheck` to every service with a database (move it to `ResearchAgent.Persistence`), and a RabbitMQ check that opens the shared connection.
- Gap, low: the paths are `/health` and `/alive`, not `/health/ready` and `/health/live`. That is fine for Aspire but worth aligning before a real deployment.

## Fixes (2026-11-27)

- Fixed: `PostgresHealthCheck` moved to `ResearchAgent.Persistence` and is registered by every service with a database; every service with messaging registers `RabbitMqHealthCheck`. Both have a 2 s timeout.
- Fixed: the paths are now `/health/ready` and `/health/live`.
