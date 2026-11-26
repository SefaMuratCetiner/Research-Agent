namespace ResearchAgent.Application.Abstractions.Mediator;

public sealed record ValidationFailure(string Field, string Message);
