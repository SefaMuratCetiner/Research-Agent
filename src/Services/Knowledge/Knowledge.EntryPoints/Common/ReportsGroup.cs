using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using ResearchAgent.Web;

namespace Knowledge.EntryPoints.Common;

/// <summary>Archived reports.</summary>
public sealed class ReportsGroup : IEndpointGroup
{
    public string Prefix => "/reports";

    public void Configure(RouteGroupBuilder group) => group.WithTags("Reports");
}
