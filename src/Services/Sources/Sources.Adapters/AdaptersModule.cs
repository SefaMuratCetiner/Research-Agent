using System.Reflection;
using Microsoft.Extensions.DependencyInjection;
using Sources.Application.CaptureSnapshot;
using Sources.Application.Common;
using Sources.Application.SearchWeb;

namespace Sources.Adapters;

public static class AdaptersModule
{
    public static Assembly MigrationsAssembly => typeof(AdaptersModule).Assembly;

    public static IServiceCollection AddSourcesAdapters(this IServiceCollection services, TavilyOptions tavily, FetchOptions fetch)
    {
        services.AddSingleton(tavily);
        services.AddSingleton(fetch);
        services.AddHttpClient<IWebSearch, TavilySearch>(c => c.Timeout = TimeSpan.FromSeconds(tavily.TimeoutSeconds));
        services.AddSingleton<SafePageFetcher>();
        services.AddSingleton<IPageFetcher>(sp => sp.GetRequiredService<SafePageFetcher>());
        services.AddSingleton<IRobotsPolicy, RobotsPolicy>();
        services.AddSingleton<IContentExtractor, HtmlContentExtractor>();
        services.AddScoped<ISnapshotStore, SnapshotStore>();
        return services;
    }
}
