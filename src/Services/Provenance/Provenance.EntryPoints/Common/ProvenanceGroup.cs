using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using ResearchAgent.Web;

namespace Provenance.EntryPoints.Common;

/// <summary>The audit trail of runs: what happened, in order, and what it cost.</summary>
public sealed class ProvenanceGroup : IEndpointGroup
{
    public string Prefix => "/provenance";

    public void Configure(RouteGroupBuilder group) => group.WithTags("Provenance");
}
