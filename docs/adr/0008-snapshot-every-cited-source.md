# 8. Snapshot every cited source

- **Status:** accepted (implemented), 2026-11-24

## Context

A citation must still be checkable after the page changes or disappears.

## Options

- Store URLs only.
- Store extracted text and a content hash per fetch.

## Decision

Sources stores each fetch as a snapshot keyed by URL and SHA-256 of the content, and citations point to the snapshot and character offsets.

## Consequences

Every citation is reproducible. Storage grows with each run, handled by pruning raw bytes while keeping extracted text.
