using ResearchAgent.SharedKernel;

namespace ResearchAgent.Application.Abstractions.Pipeline;

/// <summary>
/// Where the use-case pipeline reports expected failures. A port, so the core needs no logging library; the host
/// supplies the implementation.
/// </summary>
public interface IUseCaseLog
{
    void Failed(string request, AppError failure, TimeSpan elapsed, Guid? correlationId);
}
