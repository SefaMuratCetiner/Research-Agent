using Orchestration.Host;

var builder = WebApplication.CreateBuilder(args);
builder.ConfigureOrchestration();

var app = builder.Build();
await app.StartOrchestrationAsync();
await app.RunAsync();

/// <summary>Visible to WebApplicationFactory in the integration tests.</summary>
public partial class Program;
