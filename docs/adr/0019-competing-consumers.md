# 19. Competing consumers on one queue per service

- **Status:** accepted (implemented), 2026-11-27

## Context

Agent Execution does the slow work (minutes per step) and must scale out. Other services must be able to run more than one replica.

## Options

- One queue per service, shared by all replicas of that service.
- One queue per message type or per role.

## Decision

Each service declares one durable queue named after the service, bound to the topic exchange `researchagent` by the routing key of every message type it handles. All replicas consume from it with manual acknowledgement and a prefetch limit (`Messaging:Prefetch`, 4 in Agent Execution, 8 elsewhere).

## Consequences

Adding a replica adds capacity without configuration. All roles of Agent Execution share one queue, so they scale together. A role-specific queue and a `Roles` setting would let each role scale on its own, without a new service.

## Review (2026-11-27)

- Gap, high: the connection keeps RabbitMQ.Client 7's default `ConsumerDispatchConcurrency` of 1. Each replica therefore runs one message at a time, and the prefetch only buffers the next ones. An Agent Execution replica runs one step at a time, and Orchestration one result at a time. Fix: create the consumer channel with `consumerDispatchConcurrency` equal to `Prefetch`. Each delivery already gets its own DI scope and unit of work, so handlers are safe to run in parallel.
- Note: with concurrency above 1, the retry and dead-letter publishes in `MessageConsumer` share the consumer channel. RabbitMQ.Client 7 serialises publishes on a channel, so this is safe, but they are sent without confirms (ADR 20).

## Fixes (2026-11-27)

- Fixed: the consumer channel is created with `consumerDispatchConcurrency` equal to `Prefetch`.
- Fixed: the consumer channel has publisher confirms on, so retry and dead-letter copies are confirmed before the original is acknowledged.
