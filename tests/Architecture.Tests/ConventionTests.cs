using System.Reflection;
using System.Text.Json;
using System.Text.RegularExpressions;
using ResearchAgent.Application.Abstractions.Mediator;
using ResearchAgent.Application.Abstractions.Transactions;
using ResearchAgent.SharedKernel;
using ResearchAgent.Web;

namespace Architecture.Tests;

/// <summary>
/// Conventions the compiler cannot check: no secret in committed configuration, error codes owned by one module
/// each, every request declared as a command or a query, and every endpoint discoverable by the scanner.
/// </summary>
public sealed partial class ConventionTests
{
    private static readonly string[] _productAssemblies =
    [
        "Orchestration.Domain", "Orchestration.Application", "Orchestration.EntryPoints", "Orchestration.Host",
        "AgentExecution.Application", "AgentExecution.EntryPoints", "AgentExecution.Host",
        "Sources.Application", "Sources.EntryPoints", "Sources.Host",
        "Knowledge.Application", "Knowledge.EntryPoints", "Knowledge.Host",
        "Provenance.Application", "Provenance.EntryPoints", "Provenance.Host",
        "Telemetry.Application", "Telemetry.EntryPoints", "Telemetry.Host",
        "ResearchAgent.SharedKernel", "ResearchAgent.Ai.Abstractions", "ResearchAgent.Application.Abstractions",
    ];

    // ---- Secrets -------------------------------------------------------------------------------------------------

    /// <summary>Key names that hold a secret. Matched on the last segment of the configuration path.</summary>
    [GeneratedRegex("(api[_-]?key|password|pwd|secret|token|credential|private[_-]?key|connectionstring)$", RegexOptions.IgnoreCase)]
    private static partial Regex SecretKey();

    /// <summary>Values that embed a credential whatever their key is called.</summary>
    [GeneratedRegex(@"(password|pwd)\s*=|://[^/\s:@]+:[^/\s@]+@|\bsk-[A-Za-z0-9_-]{16,}|\btvly-[A-Za-z0-9_-]{16,}", RegexOptions.IgnoreCase)]
    private static partial Regex SecretValue();

    public static TheoryData<string> SettingsFiles()
    {
        var data = new TheoryData<string>();
        foreach (var file in Directory.EnumerateFiles(Path.Combine(RepositoryRoot(), "src"), "appsettings*.json", SearchOption.AllDirectories)
                     .Where(f => !f.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}", StringComparison.Ordinal)
                         && !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal)))
        {
            data.Add(Path.GetRelativePath(RepositoryRoot(), file));
        }

        return data;
    }

    [Fact]
    public void There_are_settings_files_to_check() => Assert.NotEmpty(SettingsFiles());

    /// <summary>Secrets come from Aspire parameters and user secrets, never from a committed file.</summary>
    [Theory]
    [MemberData(nameof(SettingsFiles))]
    public void Settings_files_hold_no_secrets(string relativePath)
    {
        using var document = JsonDocument.Parse(File.ReadAllText(Path.Combine(RepositoryRoot(), relativePath)),
            new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true });
        var findings = new List<string>();
        Walk(document.RootElement, string.Empty, findings);
        Assert.True(findings.Count == 0, $"{relativePath} holds what looks like a secret: {string.Join(", ", findings)}");
    }

    [Theory]
    [InlineData("""{ "Ai": { "Anthropic": { "ApiKey": "abc" } } }""", true)]
    [InlineData("""{ "ConnectionStrings": { "orchestration-db": "Host=db;Username=u;Password=p" } }""", true)]
    [InlineData("""{ "Messaging": { "ConnectionString": "amqp://guest:guest@localhost:5672" } }""", true)]
    [InlineData("""{ "Tavily": { "Key": "tvly-abcdefghijklmnopqrstu" } }""", true)]
    [InlineData("""{ "Ai": { "Anthropic": { "ApiKey": "" } }, "PlanMaxOutputTokens": 2000 }""", false)]
    [InlineData("""{ "Logging": { "LogLevel": { "Default": "Information" } } }""", false)]
    public void The_secret_check_catches_what_it_should(string json, bool expected)
    {
        using var document = JsonDocument.Parse(json);
        var findings = new List<string>();
        Walk(document.RootElement, string.Empty, findings);
        Assert.Equal(expected, findings.Count > 0);
    }

    private static void Walk(JsonElement element, string path, List<string> findings)
    {
        switch (element.ValueKind)
        {
            case JsonValueKind.Object:
                foreach (var property in element.EnumerateObject())
                {
                    var childPath = path.Length == 0 ? property.Name : $"{path}:{property.Name}";
                    var underConnectionStrings = path.Equals("ConnectionStrings", StringComparison.OrdinalIgnoreCase);
                    if (property.Value.ValueKind == JsonValueKind.String && property.Value.GetString() is { Length: > 0 } value
                        && (SecretKey().IsMatch(property.Name) || underConnectionStrings || SecretValue().IsMatch(value)))
                    {
                        findings.Add(childPath);
                        continue;
                    }

                    Walk(property.Value, childPath, findings);
                }

                break;
            case JsonValueKind.Array:
                var i = 0;
                foreach (var item in element.EnumerateArray())
                {
                    Walk(item, $"{path}:{i++}", findings);
                }

                break;
            case JsonValueKind.String when SecretValue().IsMatch(element.GetString() ?? string.Empty):
                findings.Add(path);
                break;
        }
    }

    // ---- Error catalogs ------------------------------------------------------------------------------------------

    private static List<IErrorCatalog> Catalogs() =>
        Loaded().SelectMany(a => a.GetTypes())
            .Where(t => t is { IsAbstract: false, IsInterface: false } && typeof(IErrorCatalog).IsAssignableFrom(t))
            .Select(t => (IErrorCatalog)Activator.CreateInstance(t)!)
            .ToList();

    [Fact]
    public void Every_module_has_an_error_catalog()
    {
        var names = Catalogs().Select(c => c.GetType().Name).ToList();
        Assert.Contains("OrchestrationErrors", names);
        Assert.Contains("AgentErrors", names);
        Assert.Contains("AiErrors", names);
        Assert.Contains("SourcesErrors", names);
        Assert.Contains("KnowledgeErrors", names);
        Assert.Contains("ProvenanceErrors", names);
    }

    [Fact]
    public void The_startup_check_accepts_the_real_catalogs_and_rejects_a_foreign_prefix()
    {
        ErrorCatalog.EnsureValid(Catalogs());
        Assert.Throws<InvalidOperationException>(() => ErrorCatalog.EnsureValid([new ForeignPrefixCatalog()]));
    }

    private sealed class ForeignPrefixCatalog : IErrorCatalog
    {
        public string Prefix => "orchestration";

        public IReadOnlyCollection<AppError> Errors { get; } = [AppError.Validation("sources.wrong", "Wrong module.")];
    }

    [Fact]
    public void Each_catalog_owns_its_own_prefix()
    {
        var duplicates = Catalogs().GroupBy(c => c.Prefix).Where(g => g.Count() > 1).Select(g => g.Key).ToList();
        Assert.True(duplicates.Count == 0, "Prefixes used by more than one catalog: " + string.Join(", ", duplicates));
    }

    [Fact]
    public void Error_codes_start_with_their_catalog_prefix()
    {
        var wrong = Catalogs()
            .SelectMany(c => c.Errors.Where(e => !e.Code.StartsWith(c.Prefix + ".", StringComparison.Ordinal))
                .Select(e => $"{c.GetType().Name}: {e.Code}"))
            .ToList();
        Assert.True(wrong.Count == 0, "Codes without their catalog's prefix: " + string.Join(", ", wrong));
    }

    [Fact]
    public void Error_codes_are_unique_across_all_catalogs()
    {
        var duplicates = Catalogs().SelectMany(c => c.Errors).GroupBy(e => e.Code).Where(g => g.Count() > 1).Select(g => g.Key).ToList();
        Assert.True(duplicates.Count == 0, "Codes declared more than once: " + string.Join(", ", duplicates));
    }

    [Fact]
    public void Error_constants_live_in_a_catalog()
    {
        var stray = Loaded().SelectMany(a => a.GetTypes())
            .Where(t => !typeof(IErrorCatalog).IsAssignableFrom(t) && t != typeof(AppError))
            .Where(t => t.GetFields(BindingFlags.Public | BindingFlags.Static).Any(f => f.FieldType == typeof(AppError))
                || t.GetProperties(BindingFlags.Public | BindingFlags.Static).Any(p => p.PropertyType == typeof(AppError)))
            .Select(t => t.FullName)
            .ToList();
        Assert.True(stray.Count == 0, "Error constants outside an IErrorCatalog: " + string.Join(", ", stray));
    }

    // ---- Commands and queries ------------------------------------------------------------------------------------

    private static IEnumerable<Type> RequestTypes() =>
        Loaded().SelectMany(a => a.GetTypes())
            .Where(t => t is { IsAbstract: false, IsInterface: false }
                && t.GetInterfaces().Any(i => i.IsGenericType && i.GetGenericTypeDefinition() == typeof(IRequest<>)));

    [Fact]
    public void Every_request_is_a_command_or_a_query()
    {
        Assert.NotEmpty(RequestTypes());
        var neither = RequestTypes()
            .Where(t => !typeof(IBaseCommand).IsAssignableFrom(t) && !Implements(t, typeof(IQuery<>)))
            .Select(t => t.Name)
            .ToList();
        Assert.True(neither.Count == 0, "Requests that are neither ICommand nor IQuery: " + string.Join(", ", neither));
    }

    [Fact]
    public void No_request_is_both_a_command_and_a_query()
    {
        var both = RequestTypes().Where(t => typeof(IBaseCommand).IsAssignableFrom(t) && Implements(t, typeof(IQuery<>))).Select(t => t.Name).ToList();
        Assert.True(both.Count == 0, "Requests that are both: " + string.Join(", ", both));
    }

    [Fact]
    public void Commands_and_queries_are_named_for_what_they_are()
    {
        var misnamed = RequestTypes()
            .Where(t => typeof(IBaseCommand).IsAssignableFrom(t) ? !t.Name.EndsWith("Command", StringComparison.Ordinal) : !t.Name.EndsWith("Query", StringComparison.Ordinal))
            .Select(t => t.Name)
            .ToList();
        Assert.True(misnamed.Count == 0, "Commands must end in Command and queries in Query: " + string.Join(", ", misnamed));
    }

    /// <summary>Queries never commit, so a query handler that could write would lose its writes silently.</summary>
    [Fact]
    public void Query_handlers_cannot_write()
    {
        var writers = Loaded().SelectMany(a => a.GetTypes())
            .Where(t => Implements(t, typeof(IQueryHandler<,>)))
            .Where(t => t.GetConstructors().SelectMany(c => c.GetParameters())
                .Any(p => p.ParameterType == typeof(IUnitOfWork) || p.ParameterType == typeof(IOutbox) || p.ParameterType == typeof(IPublisher)))
            .Select(t => t.Name)
            .ToList();
        Assert.True(writers.Count == 0, "Query handlers that take a write port: " + string.Join(", ", writers));
    }

    [Fact]
    public void Request_handlers_use_the_command_and_query_handler_interfaces()
    {
        var plain = Loaded().SelectMany(a => a.GetTypes())
            .Where(t => t is { IsAbstract: false, IsInterface: false } && Implements(t, typeof(IRequestHandler<,>)))
            .Where(t => !Implements(t, typeof(ICommandHandler<>)) && !Implements(t, typeof(ICommandHandler<,>)) && !Implements(t, typeof(IQueryHandler<,>)))
            .Select(t => t.Name)
            .ToList();
        Assert.True(plain.Count == 0, "Handlers implementing IRequestHandler directly: " + string.Join(", ", plain));
    }

    // ---- Endpoints -----------------------------------------------------------------------------------------------

    /// <summary>The scanner only finds public, concrete endpoint types with a parameterless constructor.</summary>
    [Fact]
    public void Endpoints_and_groups_can_be_created_by_the_scanner()
    {
        var types = Loaded().SelectMany(a => a.GetTypes())
            .Where(t => t is { IsAbstract: false, IsInterface: false }
                && (typeof(IEndpoint).IsAssignableFrom(t) || typeof(IEndpointGroup).IsAssignableFrom(t)))
            .ToList();
        Assert.NotEmpty(types);
        var bad = types.Where(t => !t.IsPublic || !t.IsSealed || t.GetConstructor(Type.EmptyTypes) is null).Select(t => t.FullName).ToList();
        Assert.True(bad.Count == 0, "Endpoints must be public sealed classes with no constructor dependencies: " + string.Join(", ", bad));
    }

    [Fact]
    public void Endpoint_groups_have_rooted_unique_prefixes()
    {
        var groups = Loaded().SelectMany(a => a.GetTypes())
            .Where(t => t is { IsAbstract: false, IsInterface: false } && typeof(IEndpointGroup).IsAssignableFrom(t))
            .Select(t => (Assembly: t.Assembly.GetName().Name, Group: (IEndpointGroup)Activator.CreateInstance(t)!))
            .ToList();
        Assert.All(groups, g => Assert.StartsWith("/", g.Group.Prefix, StringComparison.Ordinal));
        var duplicates = groups.GroupBy(g => (g.Assembly, g.Group.Prefix)).Where(g => g.Count() > 1).Select(g => g.Key.Prefix).ToList();
        Assert.True(duplicates.Count == 0, "Prefixes declared twice in one service: " + string.Join(", ", duplicates));
    }

    // ---- Helpers -------------------------------------------------------------------------------------------------

    private static bool Implements(Type type, Type openInterface) =>
        type.GetInterfaces().Any(i => i.IsGenericType && i.GetGenericTypeDefinition() == openInterface);

    private static IEnumerable<Assembly> Loaded() => _productAssemblies.Select(Assembly.Load);

    private static string RepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "ResearchAgentV4.slnx")))
        {
            directory = directory.Parent;
        }

        return directory?.FullName ?? throw new InvalidOperationException("Repository root not found.");
    }
}
