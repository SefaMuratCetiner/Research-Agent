using Sources.Host;

var builder = WebApplication.CreateBuilder(args);
builder.ConfigureSources();

var app = builder.Build();
await app.StartSourcesAsync();
await app.RunAsync();

public partial class Program;
