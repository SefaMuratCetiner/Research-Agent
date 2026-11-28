using AgentExecution.Adapters;
using AgentExecution.Application.Common;
using AgentExecution.Application.ExecuteStep;
using AgentExecution.Application;
using AgentExecution.EntryPoints.ExecuteStep;
using AgentExecution.EntryPoints.RecordRunFinished;
using AgentExecution.EntryPoints;
using Npgsql;
using ResearchAgent.Ai.Abstractions.Budget;
using ResearchAgent.Ai.Abstractions.Common;
using ResearchAgent.Ai.Abstractions.ModelCalls;
using ResearchAgent.Ai.Abstractions.Usage;
using ResearchAgent.Ai;
using ResearchAgent.Contracts.Runs;
using ResearchAgent.Contracts.Steps;
using ResearchAgent.Messaging;
using ResearchAgent.Persistence;
using ResearchAgent.ServiceDefaults;
using ResearchAgent.SharedKernel;
using ResearchAgent.Web;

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

        // Agent Execution's own tables: the model-call cache and step budgets of runs long finished.
        services.AddRetention(_ => { },
            new RetentionRule("model_calls", "created_at < @Cutoff", TimeSpan.FromDays(30)),
            new RetentionRule("step_budgets", "COALESCE(closed_at, opened_at) < @Cutoff", TimeSpan.FromDays(30)),
            new RetentionRule("finished_runs", "finished_at < @Cutoff", TimeSpan.FromDays(30)));

        // Per-message state: the step budget and the usage it collects.
        services.AddScoped<IStepBudgetLedger, PostgresStepBudgetLedger>();
        services.AddScoped<StepScope>();
        services.AddScoped<IBudgetMeter>(sp => sp.GetRequiredService<StepScope>());
        services.AddScoped<UsageCollector>();
        services.AddScoped<IUsageRecorder>(sp => sp.GetRequiredService<UsageCollector>());
        services.AddSingleton<IModelCallStore, ModelCallStore>();
        services.AddAiTextGeneration(configuration);

        AddServiceClient<SourcesClient>(services, configuration, "sources", attemptSeconds: 45, totalSeconds: 120);
        AddServiceClient<KnowledgeClient>(services, configuration, "knowledge", attemptSeconds: 30, totalSeconds: 75);
        services.AddScoped<ISourceGateway>(sp => new MeteredSourceGateway(
            sp.GetRequiredService<SourcesClient>(), sp.GetRequiredService<IBudgetMeter>(), sp.GetRequiredService<IUsageRecorder>(),
            sp.GetRequiredService<IModelCallStore>(), options, sp.GetRequiredService<IClock>()));
        services.AddScoped<IKnowledgeGateway>(sp => sp.GetRequiredService<KnowledgeClient>());

        foreach (var (service, implementation) in ApplicationModule.ScopedServices())
        {
            services.AddScoped(service, implementation);
        }

        services.AddUseCases(typeof(ApplicationModule).Assembly, ApplicationModule.UseCases);
        services.AddEndpoints(EntryPointsModule.Assembly);
        services.AddMessageHandler<ExecutePlannerV1, StepCommandConsumer<ExecutePlannerV1>>();
        services.AddMessageHandler<ExecuteSubResearcherV1, StepCommandConsumer<ExecuteSubResearcherV1>>();
        services.AddMessageHandler<ExecuteVerifierV1, StepCommandConsumer<ExecuteVerifierV1>>();
        services.AddMessageHandler<ExecuteSynthesizerV1, StepCommandConsumer<ExecuteSynthesizerV1>>();
        services.AddMessageHandler<ExecuteReportCheckV1, StepCommandConsumer<ExecuteReportCheckV1>>();
        services.AddMessageHandler<ResearchRunCompletedV1, RunCompletedConsumer>();
        services.AddProblemDetailsDefaults();
        return builder;
    }

    public static async Task<WebApplication> StartAgentExecutionAsync(this WebApplication app, CancellationToken cancellationToken = default)
    {
        await MigrationRunner.MigrateAsync(app.Services.GetRequiredService<NpgsqlDataSource>(), AdaptersModule.MigrationsAssembly, cancellationToken);
        app.UseProblemDetailsDefaults();
        app.MapDefaultEndpoints();
        app.MapEndpoints();
        return app;
    }

    /// <summary>
    /// A service client with its own timeouts in place of the defaults (10 s per attempt): page capture in Sources and
    /// query embedding in Knowledge both call outside services and can take longer.
    /// </summary>
    private static void AddServiceClient<TClient>(IServiceCollection services, IConfiguration configuration, string name,
        int attemptSeconds, int totalSeconds)
        where TClient : class
    {
        var client = services.AddHttpClient<TClient>(c => c.BaseAddress = ServiceUri(configuration, name));
#pragma warning disable EXTEXP0001 // RemoveAllResilienceHandlers is experimental
        client.RemoveAllResilienceHandlers();
#pragma warning restore EXTEXP0001
        client.AddStandardResilienceHandler(o =>
        {
            o.AttemptTimeout.Timeout = TimeSpan.FromSeconds(attemptSeconds);
            o.CircuitBreaker.SamplingDuration = TimeSpan.FromSeconds(attemptSeconds * 2);
            o.TotalRequestTimeout.Timeout = TimeSpan.FromSeconds(totalSeconds);
        });
    }

    /// <summary>Aspire service discovery name, overridable with <c>Services:{name}</c> for tests.</summary>
    private static Uri ServiceUri(IConfiguration configuration, string name) =>
        new(configuration[$"Services:{name}:Url"] ?? $"https+http://{name}");
}
