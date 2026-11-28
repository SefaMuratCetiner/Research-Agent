using ResearchAgent.SharedKernel;

namespace ResearchAgent.Application.Abstractions.Tests.Fakes;

public sealed class FixedCaller(string callerId) : ICurrentCaller
{
    public string CallerId => callerId;
}
