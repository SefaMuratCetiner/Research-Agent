using System.Collections.Frozen;
using System.Text.Json;
using System.Text.Json.Serialization;
using ResearchAgent.Contracts.Common;

namespace ResearchAgent.Persistence;

/// <summary>Serializes integration messages. The routing key and the stored type are the CLR type name.</summary>
public static class MessageSerializer
{
    public static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    private static readonly FrozenDictionary<string, Type> _types = typeof(IIntegrationMessage).Assembly
        .GetTypes()
        .Where(t => t is { IsClass: true, IsAbstract: false } && typeof(IIntegrationMessage).IsAssignableFrom(t))
        .ToFrozenDictionary(t => t.Name, StringComparer.Ordinal);

    public static string TypeName(IIntegrationMessage message) => message.GetType().Name;

    public static string TypeName<T>() where T : IIntegrationMessage => typeof(T).Name;

    public static string Serialize(IIntegrationMessage message) =>
        JsonSerializer.Serialize(message, message.GetType(), Options);

    public static IIntegrationMessage Deserialize(string typeName, ReadOnlySpan<byte> utf8Json)
    {
        if (!_types.TryGetValue(typeName, out var type))
        {
            throw new NotSupportedException($"Unknown message type '{typeName}'.");
        }

        return (IIntegrationMessage)(JsonSerializer.Deserialize(utf8Json, type, Options)
            ?? throw new JsonException($"Message body of '{typeName}' is empty."));
    }
}
