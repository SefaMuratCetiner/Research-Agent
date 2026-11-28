using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using ResearchAgent.Web;

namespace Sources.EntryPoints.Common;

/// <summary>Captured page snapshots that citations point at.</summary>
public sealed class SnapshotsGroup : IEndpointGroup
{
    public string Prefix => "/snapshots";

    public void Configure(RouteGroupBuilder group) => group.WithTags("Snapshots");
}
