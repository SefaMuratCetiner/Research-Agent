using AgentExecution.Host;

var builder = WebApplication.CreateBuilder(args);
builder.ConfigureAgentExecution();

var app = builder.Build();
await app.StartAgentExecutionAsync();
await app.RunAsync();

public partial class Program;
