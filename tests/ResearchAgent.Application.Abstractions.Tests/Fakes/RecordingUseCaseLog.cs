using ResearchAgent.Application.Abstractions.Pipeline;
using ResearchAgent.SharedKernel;

namespace ResearchAgent.Application.Abstractions.Tests.Fakes;

public sealed class RecordingUseCaseLog : IUseCaseLog
{
    public List<(string Request, string Code)> Failures { get; } = [];

    public void Failed(string request, Error error, TimeSpan elapsed, Guid? correlationId) => Failures.Add((request, error.Code));
}
