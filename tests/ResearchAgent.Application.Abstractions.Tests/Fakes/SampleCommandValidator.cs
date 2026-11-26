using ResearchAgent.Application.Abstractions.Mediator;

namespace ResearchAgent.Application.Abstractions.Tests.Fakes;

public sealed class SampleCommandValidator : IValidator<SampleCommand>
{
    public IReadOnlyList<ValidationFailure> Validate(SampleCommand request) =>
        string.IsNullOrWhiteSpace(request.Name) ? [new ValidationFailure(nameof(request.Name), "Name is required.")] : [];
}
