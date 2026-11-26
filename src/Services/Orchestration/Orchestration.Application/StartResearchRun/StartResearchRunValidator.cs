using ResearchAgent.Application.Abstractions.Mediator;

namespace Orchestration.Application.StartResearchRun;

public sealed class StartResearchRunValidator : IValidator<StartResearchRunCommand>
{
    public IReadOnlyList<ValidationFailure> Validate(StartResearchRunCommand request)
    {
        var failures = new List<ValidationFailure>();
        if (request.IdempotencyKey is { Length: > 200 })
        {
            failures.Add(new("idempotencyKey", "Must be at most 200 characters."));
        }

        return failures;
    }
}
