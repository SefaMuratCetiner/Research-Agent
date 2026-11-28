namespace Provenance.Application.Common;

public sealed record RunCosts(Guid RunId, decimal TotalUsd, IReadOnlyList<CostLine> Lines);
