# 4. Two-layer citation verification with a cross-provider judge

- **Status:** accepted (implemented), 2026-11-24

## Context

Citation accuracy is the top quality goal.

## Options

- Trust the writer model's citations.
- Quote match only.
- Quote match plus a model judge.

## Decision

A finding is citable only if its quote matches the stored snapshot text and a judge on the other provider rates it as supported; the composed report is checked sentence by sentence.

## Consequences

Invented quotes are caught for free and weak support is caught at model cost. Some true claims from pages with poor text extraction will be dropped.
