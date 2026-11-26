# 14. Versioned message contracts in one shared library

- **Status:** accepted (implemented), 2026-11-27

## Context

Services exchange commands and events over RabbitMQ and DTOs over HTTP. Producers and consumers deploy at different times, so a message must stay readable by both the old and the new version.

## Options

- Each service defines its own copy of the messages.
- One `ResearchAgent.Contracts` library with immutable records whose names carry a version (`ExecuteSubResearcherV1`).
- A schema registry with Avro or Protobuf.

## Decision

`ResearchAgent.Contracts` holds every integration message as a `sealed record` named `<Name>V<n>`, grouped by area (`Steps`, `Runs`, `Sources`, `Knowledge`, `Usage`). The CLR type name is the RabbitMQ routing key and the stored outbox type. JSON uses the web defaults and ignores unknown fields. A change is additive only, and a breaking change gets a new `V2` type published side by side until every consumer reads it.

## Consequences

The compiler checks producers and consumers together. Additive changes need no coordination. The library is a shared dependency, so it must contain only records, never behaviour.

## Review (2026-11-27)

- Correct: additive fields are safe because `System.Text.Json` ignores unknown members, and every published type has at least one consumer.
- Risk: renaming or moving a record silently changes its routing key, and no test pins the JSON shape. Add a contract test that lists every message type name and serializes one sample of each against a stored snapshot.
- Gap: a body that cannot be deserialized (unknown type, broken JSON) throws inside `MessageConsumer`, so it is retried three times before reaching the dead-letter queue. It can never succeed and should be dead-lettered at once (`MessageConsumer.cs`, the `catch (Exception)` branch).

## Fixes (2026-11-27)

- Fixed: `ContractSnapshotTests` pins every message type name and the JSON shape of each against `contracts.snapshot.txt`.
- Fixed: a body that cannot be deserialized is dead-lettered at once (`MessageConsumer.TryDeserialize`).
