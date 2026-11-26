# 13. One database per service

- **Status:** accepted (implemented), 2026-11-27

## Context

Six services must change and deploy on their own. A shared schema would couple them through tables that any of them could read or change.

## Options

- One shared database with a schema per service.
- One database per service on a shared Postgres server, with data shared only through HTTP and messages.
- One Postgres server per service.

## Decision

One Postgres server (with pgvector) hosts six databases: `orchestration-db`, `agent-db`, `sources-db`, `knowledge-db`, `provenance-db` and `telemetry-db`. Each service gets the connection string of its own database only (`AppHost.cs`) and runs its own migrations. Every database that sends or receives messages has its own `outbox` and `inbox` tables.

## Consequences

A schema change stays inside one service. Cross-service queries are impossible by design, so reports such as cost per run are built from events (see ADR 10). One server is a shared failure and capacity point. Splitting it later only changes connection strings.

## Review (2026-11-27)

- Correct: no service references another service's connection string or tables. Grep of every `GetConnectionString` and `AddDatabase` call matches one database per service.
- Gap: nothing cleans up the shared tables each database carries (`outbox` rows already published, `inbox` rows). See ADR 17 and ADR 18.

## Fixes (2026-11-27)

- Fixed: every service runs the retention job for its `outbox` (published rows, 7 days) and `inbox` (30 days).
