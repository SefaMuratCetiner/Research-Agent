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
