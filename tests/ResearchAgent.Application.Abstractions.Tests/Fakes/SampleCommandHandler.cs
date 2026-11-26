using ResearchAgent.Application.Abstractions.Mediator;
using ResearchAgent.SharedKernel;

namespace ResearchAgent.Application.Abstractions.Tests.Fakes;

public sealed class SampleCommandHandler : ICommandHandler<SampleCommand>
{
    public Task<Result> Handle(SampleCommand request, CancellationToken cancellationToken) => Task.FromResult(Result.Success());
}
