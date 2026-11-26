namespace Provenance.Application.Shared;

public sealed record RunCosts(Guid RunId, decimal TotalUsd, IReadOnlyList<CostLine> Lines);
