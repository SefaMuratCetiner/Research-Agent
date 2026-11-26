# 12. Feature folders and one type per file, checked by tests

- **Status:** accepted, 2026-11-26

## Context

The updated architecture skill asks for feature folders plus `Shared`, one type per file, namespaces that follow folders, tests that mirror the production tree, and records next to the code.

## Options

- Keep the technical folders (`Abstractions`, `Features`, `Http`, `Jobs`).
- Move to feature folders and enforce the layout in architecture tests.

## Decision

Projects with more than 15 files keep everything but their registration entry point in feature folders, with `Shared` for what several features use. One top-level type per file, named after it; generic siblings may share a file. `SourceLayoutTests` checks all of this on every build of the tests, and `FooTests.cs` sits at the path of `Foo.cs`.

## Consequences

Finding code by feature is direct and the rules cannot drift. Moving a type means moving its file and namespace. `ResearchAgent.ServiceDefaults` keeps the `Microsoft.Extensions.Hosting` namespace (Aspire convention) as the one exception.
