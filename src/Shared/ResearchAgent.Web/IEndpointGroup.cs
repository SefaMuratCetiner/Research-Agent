using Microsoft.AspNetCore.Routing;

namespace ResearchAgent.Web;

/// <summary>A route prefix shared by several endpoints, with the conventions they share (tags, filters, auth).</summary>
public interface IEndpointGroup
{
    string Prefix { get; }

    void Configure(RouteGroupBuilder group)
    {
    }
}
