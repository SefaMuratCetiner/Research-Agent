using System.Diagnostics;
using ResearchAgent.Application.Abstractions.Pipeline;
using Sources.Application.Shared;

namespace Sources.Application;

/// <summary>Registration entry point of the application ring. Use cases are found by scanning this assembly.</summary>
public static class ApplicationModule
{
    public static UseCaseOptions UseCases { get; } = new(new ActivitySource("Sources"), SourcesErrors.InvalidRequest);
}
