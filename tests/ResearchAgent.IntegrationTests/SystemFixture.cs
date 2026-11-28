using System.Diagnostics;
using AgentExecution.Host;
using Knowledge.Host;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Npgsql;
using Orchestration.Host;
using ResearchAgent.Ai.Abstractions.Embeddings;
using ResearchAgent.Ai.Providers;
using ResearchAgent.IntegrationTests.Fakes;
using Sources.Application.CaptureSnapshot;
using Sources.Application.SearchWeb;
using Sources.Host;

namespace ResearchAgent.IntegrationTests;

/// <summary>
/// Starts Sources, Knowledge, Agent Execution and Orchestration on loopback ports against fresh databases and a fresh
/// RabbitMQ virtual host, so runs never see another test run's data.
/// </summary>
public sealed class SystemFixture : IAsyncLifetime
{
    private readonly string _suffix = Guid.NewGuid().ToString("N")[..8];
    private readonly string _contentRoot = Directory.CreateTempSubdirectory("ra-it-").FullName;
    private readonly List<WebApplication> _apps = [];
    private string _vhost = "/";

    public static string PostgresAdmin => Environment.GetEnvironmentVariable("RA_IT_POSTGRES") ?? "Host=localhost;Username=postgres;Password=postgres";
    public static string RabbitBase => Environment.GetEnvironmentVariable("RA_IT_RABBITMQ") ?? "amqp://guest:guest@localhost:5672";

    public FakeWeb Web { get; } = new();
    public FakeModels Models { get; } = new();
    public HttpClient Api { get; private set; } = null!;
    public HttpClient Sources { get; private set; } = null!;
    public HttpClient Knowledge { get; private set; } = null!;
    public WebApplication? Agent { get; private set; }

    private string Db(string service) => $"it_{service}_{_suffix}";

    private string ConnectionString(string service) => new NpgsqlConnectionStringBuilder(PostgresAdmin) { Database = Db(service) }.ConnectionString;

    private string RabbitConnection => RabbitBase.TrimEnd('/') + "/" + Uri.EscapeDataString(_vhost);

    public async ValueTask InitializeAsync()
    {
        await using (var admin = NpgsqlDataSource.Create(PostgresAdmin))
        {
            foreach (var service in new[] { "orchestration", "agent", "sources", "knowledge" })
            {
                await using var command = admin.CreateCommand($"CREATE DATABASE {Db(service)}");
                await command.ExecuteNonQueryAsync();
            }
        }

        _vhost = TryCreateVhost("it-" + _suffix) ? "it-" + _suffix : "/";

        var sources = await StartAsync(SourcesHost.ConfigureSources, (app, ct) => app.StartSourcesAsync(ct), new()
        {
            ["ConnectionStrings:sources-db"] = ConnectionString("sources"),
            ["Tavily:ApiKey"] = "unused",
        }, services =>
        {
            services.RemoveAll<IWebSearch>();
            services.RemoveAll<IPageFetcher>();
            services.RemoveAll<IRobotsPolicy>();
            services.AddSingleton<IWebSearch>(Web);
            services.AddSingleton<IPageFetcher>(Web);
            services.AddSingleton<IRobotsPolicy>(Web);
        });
        Sources = Client(sources);

        var knowledge = await StartAsync(KnowledgeHost.ConfigureKnowledge, (app, ct) => app.StartKnowledgeAsync(ct), new()
        {
            ["ConnectionStrings:knowledge-db"] = ConnectionString("knowledge"),
        }, services =>
        {
            services.RemoveAll<ITextEmbedder>();
            services.AddSingleton<ITextEmbedder, FakeEmbedder>();
        });
        Knowledge = Client(knowledge);

        await StartAgentAsync();

        var orchestration = await StartAsync(OrchestrationHost.ConfigureOrchestration, (app, ct) => app.StartOrchestrationAsync(ct), new()
        {
            ["ConnectionStrings:orchestration-db"] = ConnectionString("orchestration"),
            ["Orchestration:LeaseRecovery:IntervalSeconds"] = "1",
        });
        Api = Client(orchestration);
    }

    /// <summary>Starts a (new) Agent Execution worker, as after a crash and restart.</summary>
    public async Task StartAgentAsync()
    {
        Agent = await StartAsync(AgentExecutionHost.ConfigureAgentExecution, (app, ct) => app.StartAgentExecutionAsync(ct), new()
        {
            ["ConnectionStrings:agent-db"] = ConnectionString("agent"),
            ["Services:sources:Url"] = Sources.BaseAddress!.ToString(),
            ["Services:knowledge:Url"] = Knowledge.BaseAddress!.ToString(),
            ["Ai:Routes:plan:Provider"] = "anthropic",
            ["Ai:Routes:plan:Model"] = "fake-large",
            ["Ai:Routes:extract:Provider"] = "anthropic",
            ["Ai:Routes:extract:Model"] = "fake-small",
            ["Ai:Routes:judge:Provider"] = "openai",
            ["Ai:Routes:judge:Model"] = "fake-judge",
            ["Ai:Routes:judge-alt:Provider"] = "anthropic",
            ["Ai:Routes:judge-alt:Model"] = "fake-small",
            ["Ai:Routes:synthesize:Provider"] = "anthropic",
            ["Ai:Routes:synthesize:Model"] = "fake-large",
            ["Ai:Prices:fake-large:InputPerMillionUsd"] = "4",
            ["Ai:Prices:fake-large:OutputPerMillionUsd"] = "20",
            ["Ai:Prices:fake-small:InputPerMillionUsd"] = "0.1",
            ["Ai:Prices:fake-small:OutputPerMillionUsd"] = "0.5",
            ["Ai:Prices:fake-judge:InputPerMillionUsd"] = "0.25",
            ["Ai:Prices:fake-judge:OutputPerMillionUsd"] = "2",
            ["Ai:CrossProviderPairs:0:0"] = "extract",
            ["Ai:CrossProviderPairs:0:1"] = "judge",
        }, services =>
        {
            services.RemoveAll<IModelProvider>();
            services.AddSingleton(Models.Provider(ProviderNames.Anthropic));
            services.AddSingleton(Models.Provider(ProviderNames.OpenAI));
        });
    }

    /// <summary>Stops the worker without letting it finish its current step. Unacknowledged messages go back to the queue.</summary>
    public async Task KillAgentAsync()
    {
        if (Agent is { } agent)
        {
            _apps.Remove(agent);
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
            await agent.StopAsync(timeout.Token);
            await agent.DisposeAsync();
            Agent = null;
        }
    }

    private async Task<WebApplication> StartAsync(
        Func<WebApplicationBuilder, WebApplicationBuilder> configure,
        Func<WebApplication, CancellationToken, Task<WebApplication>> start,
        Dictionary<string, string?> settings,
        Action<IServiceCollection>? replace = null)
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { ContentRootPath = _contentRoot, EnvironmentName = "Testing" });
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Logging.SetMinimumLevel(LogLevel.Warning);
        settings["ConnectionStrings:rabbitmq"] = RabbitConnection;
        settings["Messaging:RetryDelaysSeconds:0"] = "1";
        settings["Messaging:RetryDelaysSeconds:1"] = "1";
        settings["Messaging:OutboxPollMilliseconds"] = "100";
        builder.Configuration.AddInMemoryCollection(settings);
        configure(builder);
        replace?.Invoke(builder.Services);
        var app = builder.Build();
        await start(app, CancellationToken.None);
        await app.StartAsync();
        _apps.Add(app);
        return app;
    }

    private static HttpClient Client(WebApplication app) => new() { BaseAddress = new Uri(app.Urls.First()), Timeout = TimeSpan.FromSeconds(30) };

    public async ValueTask DisposeAsync()
    {
        foreach (var app in Enumerable.Reverse(_apps).ToList())
        {
            try
            {
                using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
                await app.StopAsync(timeout.Token);
                await app.DisposeAsync();
            }
            catch (Exception ex) when (ex is OperationCanceledException or ObjectDisposedException)
            {
                // Shutting down anyway.
            }
        }

        NpgsqlConnection.ClearAllPools();
        await using (var admin = NpgsqlDataSource.Create(PostgresAdmin))
        {
            foreach (var service in new[] { "orchestration", "agent", "sources", "knowledge" })
            {
                await using var command = admin.CreateCommand($"DROP DATABASE IF EXISTS {Db(service)} WITH (FORCE)");
                await command.ExecuteNonQueryAsync();
            }
        }

        if (_vhost != "/")
        {
            RabbitCtl("delete_vhost", _vhost);
        }

        Directory.Delete(_contentRoot, recursive: true);
    }

    private static bool TryCreateVhost(string vhost) =>
        RabbitCtl("add_vhost", vhost) && RabbitCtl("set_permissions", "-p", vhost, "guest", ".*", ".*", ".*");

    private static bool RabbitCtl(params string[] args)
    {
        try
        {
            var info = new ProcessStartInfo("rabbitmqctl") { RedirectStandardOutput = true, RedirectStandardError = true };
            foreach (var arg in args)
            {
                info.ArgumentList.Add(arg);
            }

            using var process = Process.Start(info)!;
            process.WaitForExit(30_000);
            return process.ExitCode == 0;
        }
        catch (System.ComponentModel.Win32Exception)
        {
            return false; // rabbitmqctl is not installed here; fall back to the default vhost.
        }
    }
}
