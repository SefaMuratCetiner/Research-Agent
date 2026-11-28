using Npgsql;
using ResearchAgent.Messaging;
using ResearchAgent.Persistence;
using ResearchAgent.ServiceDefaults;
using ResearchAgent.SharedKernel;
using ResearchAgent.Web;
using Sources.Adapters;
using Sources.Application.CaptureSnapshot;
using Sources.Application.Common;
using Sources.Application.SearchWeb;
using Sources.Application;
using Sources.EntryPoints;

namespace Sources.Host;

public static class SourcesHost
{
    public const string ServiceName = "sources";
    public const string DatabaseName = "sources-db";

    public static WebApplicationBuilder ConfigureSources(this WebApplicationBuilder builder)
    {
        builder.AddServiceDefaults();
        var configuration = builder.Configuration;
        var services = builder.Services;

        var tavily = configuration.GetSection(TavilyOptions.SectionName).Get<TavilyOptions>() ?? new TavilyOptions();
        var fetch = configuration.GetSection(FetchOptions.SectionName).Get<FetchOptions>() ?? new FetchOptions();
        var problems = fetch.Validate().ToList();
        if (tavily.SearchDepth is not ("basic" or "advanced"))
        {
            problems.Add("Tavily:SearchDepth must be basic or advanced.");
        }

        if (problems.Count > 0)
        {
            throw new InvalidOperationException("Invalid configuration: " + string.Join(" ", problems));
        }

        // Expected failures: each code carries its catalog's prefix and is unique in this host.
        IErrorCatalog[] errorCatalogs = [new SourcesErrors()];
        ErrorCatalog.EnsureValid(errorCatalogs);
        foreach (var catalog in errorCatalogs)
        {
            services.AddSingleton(catalog);
        }

        services.AddPostgresPersistence(configuration.GetConnectionString(DatabaseName)
            ?? throw new InvalidOperationException($"Connection string '{DatabaseName}' is missing."));
        services.AddRabbitMessaging(messaging =>
        {
            configuration.GetSection(MessagingOptions.SectionName).Bind(messaging);
            messaging.ConnectionString = configuration.GetConnectionString("rabbitmq") ?? messaging.ConnectionString;
            messaging.ServiceName = ServiceName;
        });
        services.AddSingleton(tavily);
        services.AddSingleton(fetch);
        services.AddHttpClient<IWebSearch, TavilySearch>(c => c.Timeout = TimeSpan.FromSeconds(tavily.TimeoutSeconds));
        services.AddSingleton<SafePageFetcher>();
        services.AddSingleton<IPageFetcher>(sp => sp.GetRequiredService<SafePageFetcher>());
        services.AddSingleton<IRobotsPolicy, RobotsPolicy>();
        services.AddSingleton<IContentExtractor, HtmlContentExtractor>();
        services.AddScoped<ISnapshotStore, SnapshotStore>();
        services.AddUseCases(typeof(ApplicationModule).Assembly, ApplicationModule.UseCases);
        services.AddEndpoints(EntryPointsModule.Assembly);
        services.AddProblemDetailsDefaults();
        return builder;
    }

    public static async Task<WebApplication> StartSourcesAsync(this WebApplication app, CancellationToken cancellationToken = default)
    {
        await MigrationRunner.MigrateAsync(app.Services.GetRequiredService<NpgsqlDataSource>(), AdaptersModule.MigrationsAssembly, cancellationToken);
        app.UseProblemDetailsDefaults();
        app.MapDefaultEndpoints();
        app.MapEndpoints();
        return app;
    }
}
