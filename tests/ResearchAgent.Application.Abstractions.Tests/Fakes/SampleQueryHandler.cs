using ResearchAgent.Application.Abstractions.Mediator;
using ResearchAgent.SharedKernel;

namespace ResearchAgent.Application.Abstractions.Tests.Fakes;

public sealed class SampleQueryHandler : IQueryHandler<SampleQuery, int>
{
    public Task<Result<int>> Handle(SampleQuery request, CancellationToken cancellationToken) => Task.FromResult(Result.Success(request.Id));
}
