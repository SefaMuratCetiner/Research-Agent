using ResearchAgent.SharedKernel;

namespace ResearchAgent.Application.Abstractions.Callers;

/// <summary>
/// Who caused the work in this scope. The HTTP middleware sets it from the gateway's <c>X-Caller-Id</c> header, the
/// message consumer from the message's actor header; work that nobody asked for runs as <see cref="System"/>.
/// </summary>
public sealed class CallerContext : ICurrentCaller
{
    public const string System = "system";
    public const string Anonymous = "anonymous";
    private const int MaxLength = 64;

    private string? _callerId;

    public string CallerId => _callerId ?? System;

    public void Set(string? callerId)
    {
        if (_callerId is not null)
        {
            throw new InvalidOperationException("The caller is already set for this scope.");
        }

        _callerId = Normalize(callerId);
    }

    /// <summary>Keeps a caller id that is short and made of safe characters; anything else is not trusted.</summary>
    public static string? Normalize(string? callerId) =>
        callerId is { Length: > 0 and <= MaxLength } && callerId.All(c => char.IsAsciiLetterOrDigit(c) || c is '@' or '.' or '_' or '-')
            ? callerId
            : null;
}
