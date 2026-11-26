# 11. One use-case pipeline in every service

- **Status:** accepted, 2026-11-26

## Context

The first design kept the in-house mediator in Orchestration only and called handlers directly elsewhere. The updated architecture skill asks for the same use-case model everywhere, and only Orchestration had use-case logging, telemetry and validation.

## Options

- Keep direct calls outside Orchestration.
- Share the mediator and its behaviours from `ResearchAgent.Application.Abstractions` and use it in every service.

## Decision

Every service except the Telemetry ingest sends `ICommand` and `IQuery` requests through `ISender`, with behaviours (outer to inner) telemetry, logging, validation and transaction. Logging goes through the `IUseCaseLog` port, implemented in ServiceDefaults, so cores take no logging package. The Telemetry ingest stays a plain OTLP receiver with no use cases. This supersedes the line "Mediator in Agent Execution, Sources, Knowledge and Provenance" under Considered and rejected.

## Consequences

Every use case gets a span, a failure log and validation the same way, and commits only when it is a command. One more indirection per call, and handlers are found by scanning.
