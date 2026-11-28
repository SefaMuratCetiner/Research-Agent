using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using ResearchAgent.Web;

namespace Orchestration.EntryPoints.Common;

/// <summary>The public API of research runs.</summary>
public sealed class ResearchRunsGroup : IEndpointGroup
{
    public string Prefix => "/research-runs";

    public void Configure(RouteGroupBuilder group) => group.WithTags("Research runs");
}
