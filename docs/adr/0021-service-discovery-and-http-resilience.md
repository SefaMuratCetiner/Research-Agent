# 21. Service discovery and a resilience handler on every HTTP client

- **Status:** accepted (implemented), 2026-11-27

## Context

Agent Execution calls Sources and Knowledge over HTTP, and the services call Tavily, Anthropic and OpenAI. Addresses change between machines, and every remote call can be slow or fail.

## Options

- Fixed URLs in configuration, no shared resilience.
- Aspire service discovery (`https+http://<name>`) plus `Microsoft.Extensions.Http.Resilience` on every `HttpClient` from the factory.

## Decision

`AddServiceDefaults` adds service discovery and the standard resilience handler to every factory client. The handler sets a total timeout, retries with jitter, a circuit breaker and a per-attempt timeout. The Sources client replaces the handler with longer limits (45 s per attempt, 120 s total, 90 s breaker sampling) because a page capture can be slow. `Services:<name>:Url` overrides discovery in tests. The Anthropic and OpenAI SDKs own their HTTP clients, with a 180 s timeout and the SDK's own retries.

## Consequences

Callers need no address configuration, and transient failures are retried in one consistent way. Retries make calls at-least-once, so the receiving endpoint must be safe to repeat.

## Review (2026-11-27)

- Correct: discovery names match the Aspire resource names. The Sources override removes the default handler before adding its own, so they don't stack.
- Risk, low: the Knowledge client keeps the default 10 s per-attempt timeout. A search embeds the query with OpenAI first, so a slow embedding call is cut off and retried. Give it the same treatment as Sources, or at least 30 s.
- Note: the model SDK clients sit outside the resilience handler and the `HttpClient` instrumentation options. Their spans still appear, because .NET traces all `HttpClient` traffic, but their retries are the SDKs' defaults and not configured here.

## Fixes (2026-11-27)

- Fixed: the Knowledge client now has 30 s per attempt and 75 s in total; Sources has 45 s and 120 s.
