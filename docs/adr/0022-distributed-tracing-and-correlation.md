# 22. Distributed tracing and a correlation id across HTTP and messages

- **Status:** accepted (implemented), 2026-11-27

## Context

One run touches six services through HTTP and RabbitMQ. A failure must lead from the client's request to the step that failed.

## Options

- Log a request id and search for it.
- W3C trace context through OpenTelemetry, plus a business correlation id the client can send and read back.

## Decision

OpenTelemetry traces ASP.NET Core, `HttpClient`, each use case (`TelemetryBehavior`) and each consumed message. `UnitOfWork` stores `Activity.Current.Id` as `trace_parent` on every outbox row. The relay sends it as the `traceparent` header, and `MessageConsumer` starts its consumer span with that parent. `X-Correlation-Id` is read or created by `CorrelationHttp`, stored in `ICorrelationContext`, copied to outbox rows and AMQP `CorrelationId`, restored in the consumer, and echoed on the response. Problem responses carry `traceId`.

## Consequences

A run is one trace across all services, including the asynchronous hops. The correlation id survives even when a trace is sampled out.

## Review (2026-11-27)

- Correct: the parent context crosses the outbox correctly, because it is captured at commit time inside the use-case or consumer span.
- Gap, low: there is no producer span when the relay publishes, so the time between commit and publish is invisible.
- Gap, low: database calls are not traced (`Npgsql.OpenTelemetry` is not added), and consumer spans have no `messaging.*` tags.
- Gap, low: a use-case span that ends in an exception keeps status `Unset`, because `TelemetryBehavior` does not catch. See the observability review (https://claude.ai/artifact/BzAXG5afhfYwZ2eHvFND7k).
- Gap, low: the correlation id is in neither the log scope nor the span tags, so it can't be searched in Elasticsearch.

## Fixes (2026-11-27)

- Fixed: the relay starts a producer span per message, Npgsql spans are recorded (built-in `Npgsql` source and meter), consumer spans carry `messaging.*` tags, and `TelemetryBehavior` marks a failed span as `Error` and records the exception.
- Fixed: the correlation id is in the log scope and on spans as `researchagent.correlation_id`; the caller is on spans as `enduser.id` (hashed in the collector).
- Added: the resource names `service.version` and `deployment.environment.name`, and the sampler is parent-based always-on.
