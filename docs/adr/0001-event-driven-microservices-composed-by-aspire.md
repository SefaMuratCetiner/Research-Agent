# 1. Event-driven microservices composed by Aspire

- **Status:** accepted (implemented), 2026-11-24

## Context

Runs take minutes, agent work must run in parallel and scale apart from orchestration, and the owner asked for microservices in containers with Aspire.

## Options

- Modular monolith: one deployable, simplest operations, scales as one unit.
- Microservices with messaging: independent scaling, more moving parts.
- Serverless functions: execution limits clash with long agent loops.

## Decision

Five services (Orchestration, Agent Execution, Sources, Knowledge, Provenance and Usage) plus a Telemetry ingest, talking over RabbitMQ and internal HTTP, composed by an Aspire app host.

## Consequences

Agent Execution scales on its own and a crash in one worker does not stop others. Debugging spans services, so trace propagation is required from day one.
