namespace ResearchAgent.Application.Abstractions.Mediator;

/// <summary>Business-stage validation. Returns failures grouped by field.</summary>
public interface IValidator<in TRequest>
{
    IReadOnlyList<ValidationFailure> Validate(TRequest request);
}
