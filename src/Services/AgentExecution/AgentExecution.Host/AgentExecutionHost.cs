using AgentExecution.Adapters;
using AgentExecution.Application;
using AgentExecution.Application.ExecuteStep;
using AgentExecution.Application.Shared;
using AgentExecution.EntryPoints;
using Npgsql;
using ResearchAgent.Ai;
using ResearchAgent.Ai.Abstractions.Budget;
using ResearchAgent.Ai.Abstractions.ModelCalls;
using ResearchAgent.Ai.Abstractions.Shared;
using ResearchAgent.Ai.Abstractions.Usage;
using ResearchAgent.Messaging;
using ResearchAgent.Persistence;
using ResearchAgent.SharedKernel;

namespace AgentExecution.Host;

public static class AgentExecutionHost
{
    public const string ServiceName = StepExecutor.ServiceName;
    public const string DatabaseName = "agent-db";

    public static WebApplicationBuilder ConfigureAgentExecution(this WebApplicationBuilder builder)
    {
        builder.AddServiceDefaults();
        var configuration = builder.Configuration;
        var services = builder.Services;

        var options = configuration.GetSection(AgentExecutionOptions.SectionName).Get<AgentExecutionOptions>() ?? new AgentExecutionOptions();
        var problems = options.Validate().ToList();
        if (problems.Count > 0)
        {
            throw new InvalidOperationException("Invalid configuration: " + string.Join(" ", problems));
        }

        // Expected failures: each code carries its catalog's prefix and is unique in this host.
        IErrorCatalog[] errorCatalogs = [new AgentErrors(), new AiErrors()];
        ErrorCatalog.EnsureValid(errorCatalogs);

        services.AddSingleton(options);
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

        // Per-message state: the step budget and the usage it collects.
        services.AddScoped<StepScope>();
        services.AddScoped<IBudgetMeter>(sp => sp.GetRequiredService<StepScope>());
        services.AddScoped<UsageCollector>();
        services.AddScoped<IUsageRecorder>(sp => sp.GetRequiredService<UsageCollector>());
        services.AddSingleton<IModelCallStore, ModelCallStore>();
        services.AddAiTextGeneration(configuration);

        AddServiceClient<SourcesClient>(services, configuration, "sources");
        services.AddHttpClient<KnowledgeClient>(c => c.BaseAddress = ServiceUri(configuration, "knowledge"));
        services.AddScoped<ISourceGateway>(sp => new MeteredSourceGateway(
            sp.GetRequiredService<SourcesClient>(), sp.GetRequiredService<IBudgetMeter>(), sp.GetRequiredService<IUsageRecorder>(),
            sp.GetRequiredService<IModelCallStore>(), options, sp.GetRequiredService<IClock>()));
        services.AddScoped<IKnowledgeGateway>(sp => sp.GetRequiredService<KnowledgeClient>());

        foreach (var (service, implementation) in ApplicationModule.ScopedServices())
        {
            services.AddScoped(service, implementation);
        }

        services.AddUseCases(typeof(ApplicationModule).Assembly, ApplicationModule.UseCases);
        services.AddAgentExecutionEntryPoints();
        return builder;
    }

    public static async Task<WebApplication> StartAgentExecutionAsync(this WebApplication app, CancellationToken cancellationToken = default)
    {
        await MigrationRunner.MigrateAsync(app.Services.GetRequiredService<NpgsqlDataSource>(), AdaptersModule.MigrationsAssembly, cancellationToken);
        app.MapDefaultEndpoints();
        return app;
    }

    /// <summary>Page capture can take a while (fetch, robots.txt, extraction), so Sources calls get longer timeouts.</summary>
    private static void AddServiceClient<TClient>(IServiceCollection services, IConfiguration configuration, string name)
        where TClient : class
    {
        var client = services.AddHttpClient<TClient>(c => c.BaseAddress = ServiceUri(configuration, name));
#pragma warning disable EXTEXP0001 // RemoveAllResilienceHandlers is experimental
        client.RemoveAllResilienceHandlers();
#pragma warning restore EXTEXP0001
        client.AddStandardResilienceHandler(o =>
        {
            o.AttemptTimeout.Timeout = TimeSpan.FromSeconds(45);
            o.CircuitBreaker.SamplingDuration = TimeSpan.FromSeconds(90);
            o.TotalRequestTimeout.Timeout = TimeSpan.FromSeconds(120);
        });
    }

    /// <summary>Aspire service discovery name, overridable with <c>Services:{name}</c> for tests.</summary>
    private static Uri ServiceUri(IConfiguration configuration, string name) =>
        new(configuration[$"Services:{name}:Url"] ?? $"https+http://{name}");
}
