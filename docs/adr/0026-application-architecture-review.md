# 26. Application architecture review against the application-architecture skill

- **Status:** accepted, 2026-11-28 (gaps fixed 2026-11-29)

## Context

Sefa's application-architecture skill (D:\Claude_Workspace\Skills\application-architecture) was checked against the code. Each service is Clean with feature-organised application folders (a hybrid). Orchestration has a domain ring; the other services have none. Domain and application rings were already free of frameworks, dependencies pointed inward, and services shared only `ResearchAgent.Contracts`. The review found these gaps:

1. Dead-letter replay skipped the use-case pipeline: six endpoints called `DeadLetterReplayer.ReplayAndRecordAsync`, which enqueued the audit message and committed on its own (no command log, no `TransactionBehavior`).
2. Telemetry had no presentation ring: endpoints sat in `Telemetry.Host` and the OTLP wire-format parser in `Telemetry.Application`.
3. Wiring outside the host: `AdaptersModule` and `EntryPointsModule` registered services in DI.
4. `ResearchAgent.Messaging` held two roles (RabbitMQ transport, plus the table retention job), and every presentation ring referenced it, so presentation saw Npgsql and RabbitMQ.
5. The budget rule lived in `BudgetingTextGenerator` in `ResearchAgent.Ai`, an infrastructure unit.
6. Smaller: `Sources.EntryPoints` kept endpoints at its root; the three registration classes had different names; `StartResearchRunEndpoint` repeated the question rule the run already enforces; `StreamRunEventsEndpoint` waited on the `IRunEventSignal` port itself.

## Options

- Fix the clear gaps only and record the rest (first choice, 2026-11-28).
- Fix every gap (Sefa's choice, 2026-11-29).

## Decision

Every gap is fixed:

1. `ReplayDeadLettersCommand` and its handler live in `ResearchAgent.Application.Abstractions/DeadLetters`, next to the `IDeadLetters` port; `ResearchAgent.Messaging.RabbitDeadLetters` implements it. `AddUseCases` scans that assembly too, so each service's endpoint only sends the command, and the audit message commits through `TransactionBehavior`. It is the one shared use case: operational, not business, and the same in every service.
2. `Telemetry.EntryPoints` holds the OTLP endpoints (`IngestLogs`, `IngestTraces`, `IngestMetrics`) and `Common/OtlpParser`. `Telemetry.Application` keeps the `ITelemetryStore` port and its records. Ingest still bypasses the mediator (hot path, no rules).
3. Each host registers its adapters, endpoints, consumers and jobs. `AdaptersModule` and `EntryPointsModule` only mark their assembly (migrations, endpoint scanning; Knowledge's pgvector setup stays with its adapter). The shared libraries keep their `Add…` helpers; they are each library's setup surface, called only by hosts.
4. The retention job (`RetentionJob`, `RetentionRule`, `RetentionOptions`, `AddRetention`) moved to `ResearchAgent.Persistence`, which owns the outbox and inbox tables. `ResearchAgent.Messaging` is the RabbitMQ transport only. Entry points no longer reference it: consumers implement `IMessageHandler<T>`, and `MessageContext.LastDelivery` tells a consumer that no retry follows, so `StepCommandConsumer` no longer reads `MessagingOptions`.
5. `BudgetingTextGenerator` moved to `ResearchAgent.Ai.Abstractions/Budget`, a framework-free unit covered by the core dependency rules. It reads routes and prices through the `ICallPricing` port (`Quote`, `AffordableOutputTokens`), which `ResearchAgent.Ai.Prices.ConfiguredCallPricing` implements from the configured routes and price table.
6. `Sources.EntryPoints` uses feature folders; every presentation ring has an `EntryPointsModule`; the endpoint passes the question through and `ResearchRun.Create` rejects an empty one (`orchestration.question_required`); `GetRunEventsQuery.WaitUpTo` makes the use case wait for the next event, so the SSE endpoint only sends queries.

New checks in `DependencyRulesTests`:

- `Presentation_sees_neither_the_domain_nor_data_access`: no `*.EntryPoints` depends on its domain, Npgsql, Dapper, Pgvector, `ResearchAgent.Persistence`, `ResearchAgent.Messaging`, RabbitMQ or vendor SDKs.
- `Only_the_host_wires_dependencies`: no domain, application, adapter or entry-point assembly uses `IServiceCollection`.

## Consequences

Every operator action and every message goes through the same pipeline, so it is logged and committed the same way. Presentation rings are thin and cannot drift back into data access or transport code without failing the build. Adding an adapter or a consumer means editing the host, not the ring. Two small ports were added (`IDeadLetters`, `ICallPricing`); both are named by need and each has one implementation.
