var builder = DistributedApplication.CreateBuilder(args);

// Secrets. Set them once with:
//   dotnet user-secrets set "Parameters:anthropic-api-key" "<key>" --project src/AppHost/ResearchAgent.AppHost
var anthropicKey = builder.AddParameter("anthropic-api-key", secret: true);
var openAiKey = builder.AddParameter("openai-api-key", secret: true);
var tavilyKey = builder.AddParameter("tavily-api-key", secret: true);

// One Postgres server (with pgvector), one database per service: no service reads another's tables.
var postgres = builder.AddPostgres("postgres")
    .WithImage("pgvector/pgvector")
    .WithImageTag("pg17")
    .WithDataVolume()
    .WithLifetime(ContainerLifetime.Persistent);
var orchestrationDb = postgres.AddDatabase("orchestration-db");
var agentDb = postgres.AddDatabase("agent-db");
var sourcesDb = postgres.AddDatabase("sources-db");
var knowledgeDb = postgres.AddDatabase("knowledge-db");
var provenanceDb = postgres.AddDatabase("provenance-db");
var telemetryDb = postgres.AddDatabase("telemetry-db");

var rabbitmq = builder.AddRabbitMQ("rabbitmq")
    .WithManagementPlugin()
    .WithDataVolume()
    .WithLifetime(ContainerLifetime.Persistent);

var elasticsearch = builder.AddElasticsearch("elasticsearch")
    .WithDataVolume()
    .WithLifetime(ContainerLifetime.Persistent);

var telemetry = builder.AddProject<Projects.Telemetry_Host>("telemetry-ingest")
    .WithReference(telemetryDb).WaitFor(telemetryDb);

// The collector fans telemetry out: logs and traces to Elasticsearch, OTLP JSON to the ingest service.
var collector = builder.AddContainer("otel-collector", "otel/opentelemetry-collector-contrib", "0.115.0")
    .WithBindMount("otel-collector.yaml", "/etc/otelcol-contrib/config.yaml", isReadOnly: true)
    .WithHttpEndpoint(targetPort: 4318, name: "otlp-http")
    .WithEnvironment("ELASTIC_ENDPOINT", elasticsearch.GetEndpoint("http"))
    .WithEnvironment("ELASTIC_PASSWORD", elasticsearch.Resource.PasswordParameter)
    .WithEnvironment("TELEMETRY_INGEST_ENDPOINT", telemetry.GetEndpoint("http"))
    .WaitFor(elasticsearch)
    .WaitFor(telemetry);
var collectorEndpoint = collector.GetEndpoint("otlp-http");

var sources = builder.AddProject<Projects.Sources_Host>("sources")
    .WithReference(sourcesDb).WaitFor(sourcesDb)
    .WithReference(rabbitmq).WaitFor(rabbitmq)
    .WithEnvironment("Tavily__ApiKey", tavilyKey)
    .WithEnvironment("TELEMETRY_COLLECTOR_ENDPOINT", collectorEndpoint);

var knowledge = builder.AddProject<Projects.Knowledge_Host>("knowledge")
    .WithReference(knowledgeDb).WaitFor(knowledgeDb)
    .WithReference(rabbitmq).WaitFor(rabbitmq)
    .WithEnvironment("Ai__OpenAI__ApiKey", openAiKey)
    .WithEnvironment("TELEMETRY_COLLECTOR_ENDPOINT", collectorEndpoint);

builder.AddProject<Projects.AgentExecution_Host>("agent-execution")
    .WithReference(agentDb).WaitFor(agentDb)
    .WithReference(rabbitmq).WaitFor(rabbitmq)
    .WithReference(sources).WaitFor(sources)
    .WithReference(knowledge).WaitFor(knowledge)
    .WithEnvironment("Ai__Anthropic__ApiKey", anthropicKey)
    .WithEnvironment("Ai__OpenAI__ApiKey", openAiKey)
    .WithEnvironment("TELEMETRY_COLLECTOR_ENDPOINT", collectorEndpoint);

builder.AddProject<Projects.Provenance_Host>("provenance")
    .WithReference(provenanceDb).WaitFor(provenanceDb)
    .WithReference(rabbitmq).WaitFor(rabbitmq)
    .WithEnvironment("TELEMETRY_COLLECTOR_ENDPOINT", collectorEndpoint);

// The public API. The API gateway in front of it is out of scope.
builder.AddProject<Projects.Orchestration_Host>("orchestration")
    .WithReference(orchestrationDb).WaitFor(orchestrationDb)
    .WithReference(rabbitmq).WaitFor(rabbitmq)
    .WithEnvironment("TELEMETRY_COLLECTOR_ENDPOINT", collectorEndpoint)
    .WithExternalHttpEndpoints();

builder.Build().Run();
