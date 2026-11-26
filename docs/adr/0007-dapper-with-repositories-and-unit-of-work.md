# 7. Dapper with repositories and a unit of work

- **Status:** accepted (implemented), 2026-11-24

## Context

The owner chose Postgres with Dapper; Orchestration has rich aggregates and needs the outbox in the same transaction.

## Options

- A data mapper with change tracking.
- Dapper with hand-written repositories.

## Decision

Orchestration uses one repository per aggregate and a unit of work over one connection and transaction; Knowledge and Sources use query and command ports with plain Dapper. Every command has an explicit timeout (30 s by default, set on the data source in `AddPostgresPersistence`), and every RabbitMQ publish waits at most `Messaging:PublishTimeoutSeconds` (10 s) for its confirmation.

## Consequences

Full control over SQL, locking and concurrency. More SQL to write and test, covered by integration tests on real Postgres.
