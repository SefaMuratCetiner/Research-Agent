using System.Diagnostics;
using ResearchAgent.SharedKernel;

namespace ResearchAgent.Application.Abstractions.Pipeline;

/// <summary>Per-service settings of the use-case pipeline.</summary>
/// <param name="ActivitySource">The span source every use case of the service starts its span from.</param>
/// <param name="InvalidRequest">The catalogued error the validation behaviour returns, with the failures as its message.</param>
public sealed record UseCaseOptions(ActivitySource ActivitySource, AppError InvalidRequest);
