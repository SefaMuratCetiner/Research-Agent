# ResearchAgentV4

A research agent as .NET 10 microservices orchestrated with .NET Aspire. A question goes in through the API, an
orchestrator plans it, parallel sub-researchers search the web (Tavily) and capture pages as immutable snapshots, every
claim is checked twice (its quote must be in the stored page, and a judge from the other model provider must agree it
supports the claim), and a report is written only from checked findings and then checked again sentence by sentence.
Runs survive crashes and resume where they stopped. Each run has a hard budget (at most $0.50).

The design and its decision records are in the architecture document (Claude Doc). This README covers the code.

## Services

| Service | Project | Owns | Talks to |
|---|---|---|---|
| Orchestration | `src/Services/Orchestration` | Runs, steps, findings, budget. The only budget authority; never calls a model. Public API + SSE. | RabbitMQ |
| Agent Execution | `src/Services/AgentExecution` | Stateless roles: planner, sub-researcher, verifier, synthesizer, report checker. Model-call cache. | RabbitMQ, Sources, Knowledge, Anthropic, OpenAI |
| Sources | `src/Services/Sources` | Tavily search, SSRF-safe fetching, robots.txt, snapshots (SHA-256), quote location and matching. | Tavily, the web |
| Knowledge | `src/Services/Knowledge` | Archived reports and verified findings; hybrid pgvector + full-text recall. Findings never go stale. | RabbitMQ, OpenAI embeddings |
| Provenance | `src/Services/Provenance` | Append-only audit ledger of run events and every priced call; cost queries. | RabbitMQ |
| Telemetry ingest | `src/Services/Telemetry` | Request/response and error records from OTLP, in Postgres. | OTel Collector |

Each service has its own Postgres database and follows the same rings: `Domain` (Orchestration only), `Application`
(use cases and ports, no framework or vendor packages), `Adapters`, `EntryPoints` (endpoints, consumers and jobs that
only send use cases; Telemetry ingest writes through its store port, without the mediator), `Host` (the composition root, the only place that registers services in DI).
`tests/Architecture.Tests` enforces this on the compiled assemblies.

Shared code in `src/Shared`: `SharedKernel` (Result, AppError, Money, clock, ids), `Contracts` (messages and internal HTTP
shapes), `Application.Abstractions` (mediator, unit of work, outbox, message handler ports, and the shared dead-letter replay
use case), `Persistence` (Dapper/Npgsql unit of work with outbox and inbox, migration runner, retention job),
`Messaging` (the RabbitMQ transport: topology, outbox relay, consumer with retry queues and dead letters),
`Ai.Abstractions` (model ports and the budget rule) and `Ai` (Anthropic and OpenAI providers, routes and prices,
behind a cache → budget → routing pipeline), `ServiceDefaults`, `Web`.

## How a run works

1. `POST /research-runs` creates the run (idempotent with an `Idempotency-Key` header) and reserves the planner's share.
2. The planner recalls earlier verified findings from Knowledge, reuses the ones that answer part of the question, and
   plans up to six sub-questions with search queries.
3. Sub-researchers run in parallel, each with its own slice of the budget: search, capture up to four pages, extract
   claims with verbatim quotes, and locate each quote in the snapshot. A quote that is not in the stored text is dropped.
4. The verifier re-checks every quote at its offsets (no model) and asks a judge from the other provider whether the
   quote supports the claim. Only findings that pass both are citable.
5. The synthesizer writes a structured JSON report that cites findings by label; the code maps labels to finding ids and
   builds the citation list from finding data, never from model text.
6. The report checker judges each sentence against the quotes it cites, removes unsupported and partial sentences,
   checks the summary, and rebuilds citations.
7. The finished run is published; Knowledge archives the report and the verified findings, Provenance records it.

**Crash recovery.** Every step is a message. A worker that dies leaves its message unacknowledged and the broker gives it
to the next worker; a step that goes quiet past its lease is sent again by the lease recovery job (up to three
attempts). Model and search responses are stored by a deterministic call key (run, step, purpose, item), so a resumed
step replays what it already paid for. Results of a stale attempt are ignored.

**Budget.** Orchestration reserves a cap for each step before dispatching it. In the worker, every model call and search
reserves its worst-case cost against that cap first and commits the actual cost after; if the worst case does not fit,
the output allowance shrinks to what is affordable or the call is refused. A run can never spend past its budget.

## Run it locally

Prerequisites: .NET SDK 10.0.100 or later, Docker (Aspire starts Postgres with pgvector, RabbitMQ, Elasticsearch and
the OpenTelemetry Collector as containers).

Elasticsearch serves HTTPS only. On the first run the AppHost creates a local certificate authority and a server
certificate in `src/AppHost/ResearchAgent.AppHost/.certs/elasticsearch` (ignored by git); delete that folder to make new
ones. To query Elasticsearch yourself, trust `ca.crt` from that folder, for example `curl --cacert ca.crt -u elastic`.

Set the three secrets once (they are Aspire parameters kept in user secrets, never in files):

```bash
cd src/AppHost/ResearchAgent.AppHost
dotnet user-secrets set "Parameters:anthropic-api-key" "<your Anthropic key>"
dotnet user-secrets set "Parameters:openai-api-key" "<your OpenAI key>"
dotnet user-secrets set "Parameters:tavily-api-key" "<your Tavily key>"
dotnet run
```

The Aspire dashboard shows every resource. Then, against the `orchestration` endpoint:

```bash
curl -X POST http://localhost:<port>/research-runs \
  -H "Content-Type: application/json" -H "Idempotency-Key: my-first-run" \
  -d '{"question": "What changed in .NET 10 for ASP.NET Core?", "budgetUsd": 0.30}'
# 202 Accepted, with links to the status, the event stream and the report

curl http://localhost:<port>/research-runs/<runId>            # status, steps, spend
curl -N http://localhost:<port>/research-runs/<runId>/events  # server-sent events, resumable with Last-Event-ID
curl http://localhost:<port>/research-runs/<runId>/report     # structured JSON report with citations
curl -X POST http://localhost:<port>/research-runs/<runId>/cancel
curl -X POST "http://localhost:<port>/admin/dead-letters/replay?max=100"
```

Every service with a queue serves `POST /admin/dead-letters/replay` for its own dead-letter queue; the replay is
recorded in Provenance with the caller. The gateway passes the caller in `X-Caller-Id` (at most 64 characters of
letters, digits and `@._-`); it ends up on spans, outbox rows and ledger entries. Each service answers
`/health/live` (process up) and `/health/ready` (Postgres and RabbitMQ reachable).

Other APIs: Knowledge `GET /reports`, `GET /reports/{runId}`, `POST /knowledge/search`; Provenance
`GET /provenance/runs/{runId}/timeline`, `GET /provenance/runs/{runId}/costs`, `GET /provenance/costs?from=&to=`.
OpenAPI for Orchestration is at `/openapi/v1.json`.

## Configuration

All options are typed and validated at startup; a bad value stops the host.

- `Orchestration` (Orchestration host): `MaxBudgetUsd` (0.50), `MinBudgetUsd` (0.05), budget shares per role,
  `MinimumStepUsd`, `MaxSubQuestions`, leases per role (counted from when a worker starts the step), `Pickup` (how long a step may wait in the queue), `MaxAttempts`, `LeaseRecovery`.
- `Ai` (Agent Execution host): `Routes` map a purpose (`plan`, `extract`, `judge`, `judge-alt`, `synthesize`) to a
  provider, model and effort; `Prices` per model; `CrossProviderPairs` forces extract/judge and synthesize/judge onto
  different providers.
- `AgentExecution`: search price, results per query, sources per sub-question, page length, judge batch size,
  parallelism, output allowances.
- `Tavily` and `Fetch` (Sources host): search depth, fetch size and time limits, redirects, robots agent token.

Defaults route planning and synthesis to `claude-opus-5-5`, extraction to `claude-haiku-5-5`, and judging to OpenAI
`gpt-5-mini`. **Check the OpenAI model name and its prices in `src/Services/AgentExecution/AgentExecution.Host/appsettings.json`
before the first real run**, and the Tavily credit price (`SearchCostUsd`, 0.008 by default).

## Code conventions

- **Layout.** Code is grouped by feature (`StartResearchRun/`, `CaptureSnapshot/`), with `Common/` for what several
  features use. Folders are never technical (`Abstractions`, `Features`, `Http`, `Jobs`, `Helpers` and the like are
  rejected by `SourceLayoutTests`). A project with more than 15 files keeps only its registration entry point
  (`ApplicationModule`, `*Host`, `Program`) at the root. One top-level type per file, named after it; generic siblings
  share a file. Namespaces follow folders. Unused usings fail the build.
- **Requests.** A use case is an `ICommand`, `ICommand<T>` or `IQuery<T>` with an `ICommandHandler` or `IQueryHandler`,
  sent through `ISender` in every service except the Telemetry ingest (a plain OTLP receiver).
  `AddUseCases(assembly, options)` scans handlers, validators and domain event handlers. Behaviours, outer to inner:
  telemetry span, logging of expected failures (through the `IUseCaseLog` port), validation, transaction (commands only).
- **Domain events.** `RunProgression` publishes a run's events through `IPublisher` before it saves the run, so every
  `IDomainEventHandler<T>` (progress events, the completion message in the outbox) commits in the same transaction.
- **Errors.** Each module has one `IErrorCatalog` (`OrchestrationErrors`, `AgentErrors`, `AiErrors`, `SourcesErrors`,
  `KnowledgeErrors`, `ProvenanceErrors`). Hosts register theirs and validate them at startup. Unexpected exceptions reach
  `GlobalExceptionHandler`, which logs them and answers 500 problem details with a trace id and no internals.
- **Endpoints.** One `IEndpoint` class per route (or a few related ones), placed in a group with `IEndpoint<TGroup>`.
  `AddEndpoints(assembly)` registers them and `MapEndpoints()` maps them.
- **Correlation.** `X-Correlation-Id` is read or created per HTTP request and echoed back; consumers take it from the
  message. `ICorrelationContext` carries it, and the outbox stamps it on every message that has no explicit one.
- **Timeouts.** Every SQL command times out after 30 s and every connection open after 10 s (set on the data source).
  Every RabbitMQ publish waits at most `Messaging:PublishTimeoutSeconds` (10 s) for its broker confirmation.
- **Decisions.** Architecture decision records live in [docs/adr](docs/adr/README.md).

## Verify

```bash
dotnet build ResearchAgentV4.slnx                                      # 0 errors; every warning is an error
dotnet build ResearchAgentV4.slnx -p:ContinuousIntegrationBuild=true   # CI build: locked restore from packages.lock.json
dotnet format ResearchAgentV4.slnx --verify-no-changes
dotnet test --solution ResearchAgentV4.slnx
```

Build rules live in `Directory.Build.props` (plus `src/` and `tests/` files that import it), package versions only in
`Directory.Packages.props`, style rules in `.editorconfig`. Each `.csproj` sets its own `TargetFramework` and
`LangVersion`. Commit the `packages.lock.json` files; after changing a package run `dotnet restore --force-evaluate`.

## Tests

```bash
dotnet test --solution ResearchAgentV4.slnx
```

- Unit tests: the run state machine and budget rules, the AI pipeline (cache, budget, clamping, cross-provider routing),
  every agent role with scripted models, quote matching, SSRF address rules, the safe fetcher against a loopback server,
  robots.txt, HTML extraction, OTLP parsing.
- Unit tests mirror the production tree: `FooTests.cs` sits at the path of `Foo.cs`, under a folder for its ring
  (`tests/Sources.Tests/Application/CaptureSnapshot/AddressPolicyTests.cs`). The mediator and behaviours are tested
  in `ResearchAgent.Application.Abstractions.Tests` with their own sample requests.
- Architecture tests: cores free of frameworks, vendors and logging packages, rings depend inward, no service references another; no
  secrets in any committed `appsettings*.json`; every error code starts with its catalog's prefix and is unique; every
  request is an `ICommand` or an `IQuery`, query handlers take no write port; endpoints are scannable; the source layout
  rules above.
- Integration tests (`tests/ResearchAgent.IntegrationTests`): Orchestration, Agent Execution, Sources and Knowledge run in
  one process over real HTTP, Postgres and RabbitMQ, with fake models, search, pages and embeddings. They cover a full
  run with citation checks against stored snapshots, idempotency, SSE replay, reuse of earlier findings, and a worker
  killed mid-step that resumes and replays its stored calls. Each test counts only the model calls of its own runs. They need Postgres 16+ with pgvector and RabbitMQ on
  localhost (`RA_IT_POSTGRES`, `RA_IT_RABBITMQ` override the connection strings) and create and drop their own
  databases and RabbitMQ virtual host.

## Known limits

- PDFs and other non-HTML pages are not captured.
- Reused findings are judged again in the new run (a small cost); they are never treated as stale.
- Telemetry ingest stores request and error metadata from spans and logs, not request or response bodies.
- Embedding calls in Knowledge are not charged to a run's budget.
- Not exercised here: live Anthropic, OpenAI and Tavily calls, the Aspire AppHost with containers, and the collector's
  Elasticsearch exporter. The integration tests replace those at their ports.
