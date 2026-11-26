using System.Diagnostics;
using Knowledge.Application.Shared;
using ResearchAgent.Application.Abstractions.Pipeline;

namespace Knowledge.Application;

/// <summary>Registration entry point of the application ring. Use cases are found by scanning this assembly.</summary>
public static class ApplicationModule
{
    public static UseCaseOptions UseCases { get; } = new(new ActivitySource("Knowledge"), KnowledgeErrors.InvalidRequest);
}
