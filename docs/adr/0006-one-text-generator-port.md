# 6. One TextGenerator port for Anthropic and OpenAI

- **Status:** accepted (implemented), 2026-11-24

## Context

Two providers, model choice per step, and a core free of SDKs.

## Options

- Call SDKs from handlers.
- Adopt an agent framework in the core.
- Own port with provider adapters.

## Decision

An `ITextGenerator` port in plain .NET types (in `ResearchAgent.Ai.Abstractions`), with Anthropic and OpenAI adapters in `ResearchAgent.Ai` and routing by step in configuration.

## Consequences

Providers and models change without core changes. Provider-specific features (native web search, extended reasoning settings) need an explicit port option or are not used.
