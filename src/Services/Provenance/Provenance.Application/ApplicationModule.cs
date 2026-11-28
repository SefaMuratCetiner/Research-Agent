using System.Diagnostics;
using Provenance.Application.Common;
using ResearchAgent.Application.Abstractions.Pipeline;

namespace Provenance.Application;

/// <summary>Registration entry point of the application ring. Use cases are found by scanning this assembly.</summary>
public static class ApplicationModule
{
    public static UseCaseOptions UseCases { get; } = new(new ActivitySource("Provenance"), ProvenanceErrors.InvalidRequest);
}
