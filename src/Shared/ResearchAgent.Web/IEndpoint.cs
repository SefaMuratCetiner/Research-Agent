using Microsoft.AspNetCore.Routing;

namespace ResearchAgent.Web;

/// <summary>One endpoint (or a few tightly related ones). Found by assembly scanning, so a new file is a new route.</summary>
public interface IEndpoint
{
    void MapEndpoint(IEndpointRouteBuilder app);
}

/// <summary>An endpoint mapped inside <typeparamref name="TGroup"/>'s route group instead of at the root.</summary>
public interface IEndpoint<TGroup> : IEndpoint
    where TGroup : IEndpointGroup;
