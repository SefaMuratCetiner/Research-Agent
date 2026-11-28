using System.Reflection;
using NetArchTest.Rules;

namespace Architecture.Tests;

/// <summary>
/// The dependency rules of the design, checked on the compiled assemblies: cores stay free of frameworks and
/// vendors, rings depend inward only, and no service references another service's code.
/// </summary>
public sealed class DependencyRulesTests
{
    private static readonly string[] _services = ["Orchestration", "AgentExecution", "Sources", "Knowledge", "Provenance", "Telemetry"];

    /// <summary>What a core (domain or application ring) may never see.</summary>
    private static readonly string[] _infrastructure =
    [
        "Npgsql", "Dapper", "RabbitMQ", "Microsoft.AspNetCore", "Microsoft.Extensions.DependencyInjection", "Microsoft.Extensions.Options",
        "Microsoft.Extensions.Hosting", "Microsoft.Extensions.Configuration", "Microsoft.Extensions.Logging", "Anthropic", "OpenAI", "AngleSharp", "Pgvector", "OpenTelemetry",
        "ResearchAgent.Persistence", "ResearchAgent.Messaging", "ResearchAgent.Web",
    ];

    public static TheoryData<string> CoreAssemblies() =>
    [
        "Orchestration.Domain", "Orchestration.Application", "AgentExecution.Application", "Sources.Application",
        "Knowledge.Application", "Provenance.Application", "Telemetry.Application",
        "ResearchAgent.SharedKernel", "ResearchAgent.Contracts", "ResearchAgent.Application.Abstractions", "ResearchAgent.Ai.Abstractions",
    ];

    [Theory]
    [MemberData(nameof(CoreAssemblies))]
    public void Cores_do_not_depend_on_infrastructure(string assembly)
    {
        var loaded = Load(assembly);
        var result = Types.InAssembly(loaded).ShouldNot().HaveDependencyOnAny(_infrastructure.Where(n => n != assembly).ToArray()).GetResult();
        Assert.True(result.IsSuccessful, Describe(result));

        // ResearchAgent.Ai is a prefix of the ports' namespace (ResearchAgent.Ai.Abstractions), so check the assembly reference.
        var references = loaded.GetReferencedAssemblies().Select(r => r.Name).ToList();
        Assert.DoesNotContain("ResearchAgent.Ai", references);
        Assert.DoesNotContain(references, r => r is not null && (r.EndsWith(".Adapters", StringComparison.Ordinal) || r.EndsWith(".Host", StringComparison.Ordinal)));
    }

    [Fact]
    public void The_orchestration_domain_depends_only_on_the_shared_kernel()
    {
        var result = Types.InAssembly(Load("Orchestration.Domain")).ShouldNot()
            .HaveDependencyOnAny("Orchestration.Application", "Orchestration.Adapters", "Orchestration.EntryPoints", "ResearchAgent.Contracts",
                "ResearchAgent.Application.Abstractions").GetResult();
        Assert.True(result.IsSuccessful, Describe(result));
    }

    public static TheoryData<string, string> InwardRules()
    {
        var data = new TheoryData<string, string>();
        foreach (var service in _services)
        {
            data.Add($"{service}.Application", $"{service}.Adapters");
            data.Add($"{service}.Application", $"{service}.EntryPoints");
            data.Add($"{service}.Application", $"{service}.Host");
            data.Add($"{service}.Adapters", $"{service}.EntryPoints");
            data.Add($"{service}.Adapters", $"{service}.Host");
            data.Add($"{service}.EntryPoints", $"{service}.Adapters");
            data.Add($"{service}.EntryPoints", $"{service}.Host");
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(InwardRules))]
    public void Rings_depend_inward_only(string assembly, string forbidden)
    {
        if (TryLoad(assembly) is not { } loaded)
        {
            return; // The service has no such ring.
        }

        var result = Types.InAssembly(loaded).ShouldNot().HaveDependencyOn(forbidden).GetResult();
        Assert.True(result.IsSuccessful, Describe(result));
    }

    public static TheoryData<string> Services()
    {
        var data = new TheoryData<string>();
        foreach (var service in _services)
        {
            data.Add(service);
        }

        return data;
    }

    /// <summary>
    /// Presentation is a thin driving adapter: it sends use cases and maps their results. It never sees the domain
    /// (domain types never cross a transport) and never reaches data access, the message transport or vendor SDKs.
    /// </summary>
    [Theory]
    [MemberData(nameof(Services))]
    public void Presentation_sees_neither_the_domain_nor_data_access(string service)
    {
        if (TryLoad($"{service}.EntryPoints") is not { } loaded)
        {
            return; // The service has no presentation ring.
        }

        var result = Types.InAssembly(loaded).ShouldNot()
            .HaveDependencyOnAny($"{service}.Domain", "Npgsql", "Dapper", "Pgvector", "ResearchAgent.Persistence", "ResearchAgent.Messaging", "RabbitMQ",
                "Anthropic", "OpenAI", "AngleSharp")
            .GetResult();
        Assert.True(result.IsSuccessful, Describe(result));
    }

    /// <summary>Only the host is a composition root: no other ring of a service registers services in DI.</summary>
    [Theory]
    [MemberData(nameof(Services))]
    public void Only_the_host_wires_dependencies(string service)
    {
        foreach (var ring in new[] { "Domain", "Application", "Adapters", "EntryPoints" })
        {
            if (TryLoad($"{service}.{ring}") is not { } loaded)
            {
                continue;
            }

            var result = Types.InAssembly(loaded).ShouldNot().HaveDependencyOn("Microsoft.Extensions.DependencyInjection.IServiceCollection").GetResult();
            Assert.True(result.IsSuccessful, $"{service}.{ring}: " + Describe(result));
        }
    }

    public static TheoryData<string, string> ServicePairs()
    {
        var data = new TheoryData<string, string>();
        foreach (var a in _services)
        {
            foreach (var b in _services.Where(b => b != a))
            {
                data.Add(a, b);
            }
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(ServicePairs))]
    public void Services_share_only_contracts_never_code(string service, string other)
    {
        foreach (var ring in new[] { "Domain", "Application", "Adapters", "EntryPoints", "Host" })
        {
            if (TryLoad($"{service}.{ring}") is not { } loaded)
            {
                continue;
            }

            var result = Types.InAssembly(loaded).ShouldNot().HaveDependencyOn(other + ".").GetResult();
            Assert.True(result.IsSuccessful, $"{service}.{ring} -> {other}: " + Describe(result));
        }
    }

    [Fact]
    public void Only_the_ai_adapter_uses_the_provider_sdks()
    {
        foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies().Where(a => a.GetName().Name is { } n && n.Contains('.') && !n.StartsWith("ResearchAgent.Ai", StringComparison.Ordinal)
                     && _services.Any(s => n.StartsWith(s + ".", StringComparison.Ordinal))))
        {
            var result = Types.InAssembly(assembly).ShouldNot().HaveDependencyOnAny("Anthropic", "OpenAI").GetResult();
            Assert.True(result.IsSuccessful, assembly.GetName().Name + ": " + Describe(result));
        }
    }

    private static Assembly Load(string name) => TryLoad(name) ?? throw new InvalidOperationException($"Assembly {name} not found.");

    private static Assembly? TryLoad(string name)
    {
        try
        {
            return Assembly.Load(name);
        }
        catch (FileNotFoundException)
        {
            return null;
        }
    }

    private static string Describe(NetArchTest.Rules.TestResult result) =>
        result.IsSuccessful ? string.Empty : "Offending types: " + string.Join(", ", result.FailingTypeNames ?? []);
}
