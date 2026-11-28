using System.Security.Cryptography;
using System.Text;

namespace AgentExecution.Application.Common;

/// <summary>Deterministic keys of model and search calls: run, step, purpose and item. Not the attempt.</summary>
public static class CallKeys
{
    public static string For(Guid runId, Guid stepId, string purpose, string item) =>
        $"{runId:N}:{stepId:N}:{purpose}:{Hash(item)}";

    private static string Hash(string item) =>
        item.Length <= 40 && item.All(char.IsAsciiLetterOrDigit) ? item : Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(item)))[..32];
}
