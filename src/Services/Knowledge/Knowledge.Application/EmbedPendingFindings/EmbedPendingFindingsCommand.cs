using ResearchAgent.Application.Abstractions.Mediator;

namespace Knowledge.Application.EmbedPendingFindings;

/// <summary>Embeds up to <paramref name="BatchSize"/> findings archived without a vector; returns how many it embedded.</summary>
public sealed record EmbedPendingFindingsCommand(int BatchSize) : ICommand<int>;
