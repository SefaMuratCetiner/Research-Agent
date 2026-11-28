# 25. A strict build baseline from the dotnet-solution-setup skill

- **Status:** accepted, 2026-11-28

## Context

The solution built cleanly but with only a few style rules, `LangVersion latest`, no lock files and no NuGet audit. Sefa's dotnet-solution-setup skill defines a baseline for shared build files, central package versions, analyzers and `.editorconfig`.

## Options

- Keep the light setup.
- Adopt the skill's baseline as written (warnings are errors only in CI).
- Adopt the baseline with every warning an error on every build.

## Decision

The skill's baseline, with `TreatWarningsAsErrors` on every build (Sefa's choice). `AnalysisLevel latest-recommended` with `EnforceCodeStyleInBuild`, NuGet audit at `low`, committed `packages.lock.json` files (locked restore in CI), `nuget.config` mapped to nuget.org only, `global.json` with `latestPatch`. Each `.csproj` states `TargetFramework net10.0` and `LangVersion 14`.

Findings were fixed in code: private static fields are `_camelCase`; `Error` is `AppError`; feature `Shared` folders are `Common`; `IAgentRole.Handles` is `CanHandle`; keyword parameter names are renamed (`since`/`until`, `modelCall`, `nextStep`, `failure`); `Result<T>.Success`/`Failure` are internal, so callers use the inferring `Result.Success(value)`; `ResearchAgent.ServiceDefaults` uses its own namespace.

Relaxed in `.editorconfig`, each with its reason: CA2007 (no synchronization context), CA1711 only for the `EventHandler`, `Delegate` and `Collection` suffixes, and CA1707/CA1515 in tests.

## Consequences

A new warning fails the local build at once, so it is fixed while the change is small. Updating a package needs `dotnet restore --force-evaluate` and a commit of the lock files. Moving to a new .NET version means raising `TargetFramework` and `LangVersion` together in every project.
