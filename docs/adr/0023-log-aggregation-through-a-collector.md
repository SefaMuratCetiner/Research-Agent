# 23. Log and trace aggregation through an OpenTelemetry Collector

- **Status:** accepted (implemented), 2026-11-27

## Context

The owner wants app logs in Elasticsearch, and request, response and error records in Postgres. Services should not know where telemetry is stored.

## Options

- Each service writes to Elasticsearch and Postgres itself.
- Each service exports OTLP to one collector, which fans out to Elasticsearch and to the Telemetry ingest service.

## Decision

Every service exports logs and traces over OTLP/HTTP to the `otel-collector` container, set by `TELEMETRY_COLLECTOR_ENDPOINT`. The collector batches and sends both to Elasticsearch (`researchagent-logs`, `researchagent-traces`) and as OTLP JSON to Telemetry ingest. Ingest keeps HTTP server and client spans as `http_exchanges` and error spans and error logs as `error_log`. The Aspire dashboard also receives everything in development.

## Consequences

Changing a backend is a collector change only. The collector is one more component that can drop data under load.

## Review (2026-11-27)

- Gap, medium: metrics go only to the Aspire dashboard. The collector has no metrics pipeline, so nothing keeps them outside development.
- Gap, medium: the collector has no `memory_limiter` processor, so a burst can crash it, and no scrub processor for authorization headers.
- Gap, low: Elasticsearch is reached over plain HTTP with a password, which is acceptable only on a local network.
- Gap: what reaches Elasticsearch is not yet limited to app logs. See the observability review for the level settings and the log catalogue.

## Fixes (2026-11-27)

- Fixed: the collector has a metrics pipeline to Elasticsearch, a `memory_limiter`, and a scrub processor that deletes `authorization`, `x-api-key` and `cookie` and hashes `enduser.id`.
- Fixed: levels default to `Warning` with `Information` for the app's own categories. The full log message catalogue from the observability review is still waiting for your go-ahead.
- Fixed: Elasticsearch serves HTTPS only. On its first run the AppHost creates a local certificate authority and a server certificate in `src/AppHost/ResearchAgent.AppHost/.certs/elasticsearch` (ignored by git; the authority's private key is never written). The collector trusts only that authority (`tls.ca_file`), and an AppHost health check calls `/_cluster/health` over HTTPS with the same trust before the collector starts. Elasticsearch is now a plain container (image 8.17.3) instead of `Aspire.Hosting.Elasticsearch`, because that package only speaks HTTP. Tested against a local HTTPS server, not against a real Elasticsearch container.
