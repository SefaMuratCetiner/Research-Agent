using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using ResearchAgent.Web;

namespace Orchestration.EntryPoints.Http;

/// <summary>Request body of POST /research-runs. Shape checks only; business rules live in the use case.</summary>
public sealed record StartResearchRunBody(string? Question, decimal? BudgetUsd);

public sealed record StartResearchRunAccepted(Guid RunId, string Status, string Events, string Report);

/// <summary>The public API of research runs.</summary>
public sealed class ResearchRunsGroup : IEndpointGroup
{
    public string Prefix => "/research-runs";

    public void Configure(RouteGroupBuilder group) => group.WithTags("Research runs");
}
