using System.Reflection;
using System.Text;
using ResearchAgent.Contracts.Common;
using ResearchAgent.Persistence;

namespace Architecture.Tests;

/// <summary>
/// Pins every contract type: the name of each integration message (its routing key) and the JSON shape of every
/// message, nested record and HTTP DTO. A rename or a removed field
/// breaks producers and consumers that deploy at different times, so it must show up here and be done as a new
/// <c>V2</c> type (ADR 14). An added field is safe; update <c>contracts.snapshot.txt</c> with it on purpose.
/// </summary>
public sealed class ContractSnapshotTests
{
    private static readonly string _snapshotPath = Path.Combine(AppContext.BaseDirectory, "contracts.snapshot.txt");

    [Fact]
    public void Message_type_names_and_shapes_match_the_snapshot()
    {
        var actual = Describe();
        var expected = File.ReadAllText(_snapshotPath).ReplaceLineEndings("\n").TrimEnd();

        Assert.True(expected == actual,
            "Integration messages changed. If the change is additive, replace tests/Architecture.Tests/contracts.snapshot.txt with:\n\n" + actual);
    }

    [Fact]
    public void Every_message_name_ends_with_its_version()
    {
        var unversioned = MessageTypes().Where(t => !System.Text.RegularExpressions.Regex.IsMatch(t.Name, @"V\d+$")).Select(t => t.Name).ToList();
        Assert.Empty(unversioned);
    }

    [Fact]
    public void Every_message_type_round_trips_through_the_serializer()
    {
        foreach (var type in MessageTypes())
        {
            Assert.Equal(type.Name, MessageSerializer.TypeName(Unsafe(type)));
        }
    }

    private static IIntegrationMessage Unsafe(Type type) =>
        (IIntegrationMessage)System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(type);

    private static IEnumerable<Type> MessageTypes() => typeof(IIntegrationMessage).Assembly.GetTypes()
        .Where(t => t is { IsClass: true, IsAbstract: false } && typeof(IIntegrationMessage).IsAssignableFrom(t))
        .OrderBy(t => t.Name, StringComparer.Ordinal);

    /// <summary>Every public contract type, messages and the records inside them as well as the HTTP DTOs.</summary>
    private static IEnumerable<Type> ContractTypes() => typeof(IIntegrationMessage).Assembly.GetExportedTypes()
        .Where(t => t is { IsClass: true, IsAbstract: false } && !t.IsGenericTypeDefinition)
        .OrderBy(t => t.Name, StringComparer.Ordinal);

    internal static string Describe()
    {
        var text = new StringBuilder();
        foreach (var type in ContractTypes())
        {
            text.Append(type.Name).Append('(');
            text.AppendJoin(", ", Shape(type));
            text.Append(")\n");
        }

        return text.ToString().TrimEnd();
    }

    private static IEnumerable<string> Shape(Type type) => type
        .GetProperties(BindingFlags.Public | BindingFlags.Instance)
        .Where(p => p.Name != "EqualityContract")
        .OrderBy(p => p.MetadataToken)
        .Select(p => $"{char.ToLowerInvariant(p.Name[0])}{p.Name[1..]}: {TypeName(p.PropertyType)}");

    private static string TypeName(Type type) =>
        Nullable.GetUnderlyingType(type) is { } inner ? TypeName(inner) + "?"
        : type.IsGenericType ? $"{type.Name[..type.Name.IndexOf('`')]}<{string.Join(", ", type.GetGenericArguments().Select(TypeName))}>"
        : type.Name;
}
