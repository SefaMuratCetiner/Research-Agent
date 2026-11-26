using Microsoft.Extensions.DependencyInjection;
using ResearchAgent.Web;

namespace Sources.EntryPoints;

public static class SourcesEndpoints
{
    public static IServiceCollection AddSourcesEntryPoints(this IServiceCollection services) =>
        services.AddEndpoints(typeof(SourcesEndpoints).Assembly);
}
