using Knowledge.Host;

var builder = WebApplication.CreateBuilder(args);
builder.ConfigureKnowledge();

var app = builder.Build();
await app.StartKnowledgeAsync();
await app.RunAsync();

public partial class Program;
