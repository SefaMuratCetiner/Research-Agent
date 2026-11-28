# 26. Application architecture review against the application-architecture skill

- **Status:** accepted, 2026-11-28

## Context

Sefa's application-architecture skill (D:\Claude_Workspace\Skills\application-architecture) was checked against the code. Each service is Clean with feature-organised application folders (a hybrid). Orchestration has a domain ring; the other services have none. Domain and application rings are free of frameworks, dependencies point inward, and services share only `ResearchAgent.Contracts`.

## Options

- Fix only the clear gaps and record the rest.
- Also restructure: dead-letter replay as a use case, a Telemetry presentation ring, and DI wiring moved into the hosts.

## Decision

Fix the clear gaps only (Sefa's choice):

- `Sources.EntryPoints` keeps its endpoints in feature folders (`CaptureSnapshot`, `GetSnapshot`, `LocateQuote`, `MatchQuote`, `SearchWeb`, `Common`).
- Every presentation ring registers through a class named `EntryPointsModule`.
- `DependencyRulesTests.Presentation_sees_neither_the_domain_nor_data_access` keeps each `*.EntryPoints` free of its domain, Npgsql, Dapper, Pgvector, `ResearchAgent.Persistence` and vendor SDKs.

Known gaps, left as they are for now:

1. Dead-letter replay skips the use-case pipeline. Six `ReplayDeadLettersEndpoint`s call `DeadLetterReplayer.ReplayAndRecordAsync`, which enqueues the audit message and commits the unit of work itself, so there is no command log and no `TransactionBehavior`. Fix later: one `ReplayDeadLetters` command and an `IDeadLetterQueue` port implemented in `ResearchAgent.Messaging`.
2. Telemetry has no presentation ring. Its endpoints live in `Telemetry.Host`, and `OtlpParser` (wire format) lives in `Telemetry.Application`. Fix later: a `Telemetry.EntryPoints` project for both; ingest still bypasses the mediator.
3. Wiring outside the host. `AdaptersModule` and `EntryPointsModule` register services in DI; the skill keeps wiring in the host only.
4. `ResearchAgent.Messaging` holds two roles: the consumer runtime (driving) and the outbox relay, retention job and dead-letter replayer (driven, with Dapper and Npgsql). Presentation rings see Npgsql transitively through it. A split would need new ports.
5. The budget rule (reserve the worst case, shrink the output allowance, charge failed calls) lives in `BudgetingTextGenerator` in `ResearchAgent.Ai`, an infrastructure unit. See ADR 5 and ADR 6.

Smaller notes: `StartResearchRunEndpoint` checks that the question is present itself, while `StartResearchRunValidator` checks only the idempotency key, so that input rule sits in presentation; and `StreamRunEventsEndpoint` waits on the `IRunEventSignal` port directly.

## Consequences

The new test fails the build if presentation starts using data access or the domain. The five gaps stay visible here until they are fixed or accepted for good.
