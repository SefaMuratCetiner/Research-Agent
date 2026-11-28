# Architecture decision records

Copied from the architecture document (https://claude.ai/artifact/Ht55Gxz2cDEhCUJKeUxsjc) and kept here, next to the code. Add a new record instead of rewriting an accepted one.

- [1. Event-driven microservices composed by Aspire](0001-event-driven-microservices-composed-by-aspire.md)
- [2. Durable run state in Postgres, not a workflow engine](0002-durable-run-state-in-postgres.md)
- [3. Replay-safe model calls through a call log](0003-replay-safe-model-calls.md)
- [4. Two-layer citation verification with a cross-provider judge](0004-two-layer-citation-verification.md)
- [5. Hard per-run budget enforced by reservation](0005-hard-per-run-budget-by-reservation.md)
- [6. One TextGenerator port for Anthropic and OpenAI](0006-one-text-generator-port.md)
- [7. Dapper with repositories and a unit of work](0007-dapper-with-repositories-and-unit-of-work.md)
- [8. Snapshot every cited source](0008-snapshot-every-cited-source.md)
- [9. Orchestration never calls a model](0009-orchestration-never-calls-a-model.md)
- [10. Provenance is an audit sink, not an authority](0010-provenance-is-an-audit-sink.md)
- [11. One use-case pipeline in every service](0011-one-use-case-pipeline-in-every-service.md)
- [12. Feature folders and one type per file, checked by tests](0012-feature-folders-and-one-type-per-file.md)
- [13. One database per service](0013-database-per-service.md)
- [14. Versioned message contracts in one shared library](0014-versioned-message-contracts.md)
- [15. An orchestrated saga (process manager) drives each run](0015-orchestration-based-saga.md)
- [16. Step leases with timeout recovery](0016-step-leases-with-timeout-recovery.md)
- [17. Transactional outbox for every published message](0017-transactional-outbox.md)
- [18. Idempotent consumers through an inbox table](0018-idempotent-consumer-inbox.md)
- [19. Competing consumers on one queue per service](0019-competing-consumers.md)
- [20. Retries through delay queues, then a dead-letter queue](0020-retry-delay-queues-and-dead-letters.md)
- [21. Service discovery and a resilience handler on every HTTP client](0021-service-discovery-and-http-resilience.md)
- [22. Distributed tracing and a correlation id across HTTP and messages](0022-distributed-tracing-and-correlation.md)
- [23. Log and trace aggregation through an OpenTelemetry Collector](0023-log-aggregation-through-a-collector.md)
- [24. Liveness and readiness endpoints in every service](0024-health-check-endpoints.md)
- [25. A strict build baseline from the dotnet-solution-setup skill](0025-strict-build-baseline.md)
- [26. Application architecture review against the application-architecture skill](0026-application-architecture-review.md)

Records 13 to 24 name the microservice patterns in use. Each ends with a dated review of the code against the decision; ADR 3 and ADR 10 have one too.
