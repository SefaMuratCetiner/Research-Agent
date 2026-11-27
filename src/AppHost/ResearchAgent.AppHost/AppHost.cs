using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using ResearchAgent.AppHost.Elasticsearch;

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

// Elasticsearch serves HTTPS only, with a certificate from a local authority created on the first run (see
// ElasticsearchCertificates). The collector and the health check trust that authority and nothing else.
var elasticCertificates = ElasticsearchCertificates.EnsureCreated(
    Path.Combine(builder.AppHostDirectory, ".certs", "elasticsearch"), DateTimeOffset.UtcNow);
var elasticPassword = ParameterResourceBuilderExtensions.CreateDefaultPasswordParameter(builder, "elasticsearch-password", special: false);
var elasticsearch = builder.AddContainer("elasticsearch", "docker.io/library/elasticsearch", "8.17.3")
    .WithHttpsEndpoint(targetPort: 9200, name: "https")
    .WithEnvironment("discovery.type", "single-node")
    .WithEnvironment("xpack.security.enabled", "true")
    .WithEnvironment("xpack.security.http.ssl.enabled", "true")
    .WithEnvironment("xpack.security.http.ssl.key", "certs/" + ElasticsearchCertificates.KeyFile)
    .WithEnvironment("xpack.security.http.ssl.certificate", "certs/" + ElasticsearchCertificates.CertificateFile)
    .WithEnvironment("xpack.security.http.ssl.certificate_authorities", "certs/" + ElasticsearchCertificates.CaFile)
    .WithEnvironment("ES_JAVA_OPTS", "-Xms512m -Xmx512m")
    .WithEnvironment("ELASTIC_PASSWORD", elasticPassword)
    .WithBindMount(elasticCertificates.Directory, "/usr/share/elasticsearch/config/certs", isReadOnly: true)
    .WithVolume("researchagent-elasticsearch-data", "/usr/share/elasticsearch/data")
    .WithLifetime(ContainerLifetime.Persistent)
    .WithHealthCheck(ElasticsearchTlsHealthCheck.Name);
var elasticEndpoint = elasticsearch.GetEndpoint("https");
builder.Services.AddHealthChecks().Add(new HealthCheckRegistration(
    ElasticsearchTlsHealthCheck.Name,
    _ => new ElasticsearchTlsHealthCheck(() => elasticEndpoint.Url, elasticPassword.GetValueAsync, elasticCertificates),
    failureStatus: null,
    tags: null));

var telemetry = builder.AddProject<Projects.Telemetry_Host>("telemetry-ingest")
    .WithReference(telemetryDb).WaitFor(telemetryDb);

// The collector fans telemetry out: logs, traces and metrics to Elasticsearch over HTTPS, OTLP JSON to the ingest
// service.
var collector = builder.AddContainer("otel-collector", "otel/opentelemetry-collector-contrib", "0.115.0")
    .WithBindMount("otel-collector.yaml", "/etc/otelcol-contrib/config.yaml", isReadOnly: true)
    .WithBindMount(elasticCertificates.CaPath, "/etc/otelcol-contrib/elasticsearch-ca.crt", isReadOnly: true)
    .WithHttpEndpoint(targetPort: 4318, name: "otlp-http")
    .WithEnvironment("ELASTIC_ENDPOINT", elasticEndpoint)
    .WithEnvironment("ELASTIC_PASSWORD", elasticPassword)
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
