using Microsoft.Extensions.Options;
using ResearchAgent.Ai.Abstractions.Common;
using ResearchAgent.Ai.Abstractions.TextGeneration;
using ResearchAgent.Ai.Common;
using ResearchAgent.SharedKernel;

namespace ResearchAgent.Ai.TextGeneration;

/// <summary>Resolves the route for a purpose.</summary>
public sealed class RouteResolver(IOptions<AiOptions> options)
{
    public Result<RouteOptions> Resolve(TextGenerationRequest request)
    {
        var routes = options.Value.Routes;
        if (!routes.TryGetValue(request.Purpose, out var route))
        {
            return AiErrors.UnknownPurpose.WithMessage($"No route is configured for purpose '{request.Purpose}'.");
        }

        if (request.AvoidProvider is { } avoid
            && string.Equals(route.Provider, avoid, StringComparison.OrdinalIgnoreCase)
            && routes.TryGetValue(request.Purpose + "-alt", out var alternate))
        {
            return alternate;
        }

        return route;
    }
}
