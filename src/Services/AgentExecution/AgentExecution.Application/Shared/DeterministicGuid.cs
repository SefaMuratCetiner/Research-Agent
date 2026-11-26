using System.Security.Cryptography;
using System.Text;

namespace AgentExecution.Application.Shared;

/// <summary>Name-based ids: the same inputs give the same id, so a resumed step produces the same findings.</summary>
public static class DeterministicGuid
{
    public static Guid From(params string[] parts)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(string.Join('\u001f', parts)));
        var span = bytes.AsSpan(0, 16);
        span[6] = (byte)((span[6] & 0x0F) | 0x80); // version 8 (custom)
        span[8] = (byte)((span[8] & 0x3F) | 0x80); // RFC 9562 variant
        return new Guid(span, bigEndian: true);
    }
}
