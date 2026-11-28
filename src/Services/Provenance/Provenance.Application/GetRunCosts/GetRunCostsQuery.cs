using Provenance.Application.Common;
using ResearchAgent.Application.Abstractions.Mediator;

namespace Provenance.Application.GetRunCosts;

public sealed record GetRunCostsQuery(Guid RunId) : IQuery<RunCosts>;
