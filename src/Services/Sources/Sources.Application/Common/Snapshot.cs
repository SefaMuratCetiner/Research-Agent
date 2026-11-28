namespace Sources.Application.Common;

/// <summary>An immutable capture of a page's text at a moment. Citations point into <see cref="Text"/> by offset.</summary>
public sealed record Snapshot(
    Guid Id, Guid? RunId, string Url, string FinalUrl, string Title, string Text, string ContentHash, string ContentType,
    int StatusCode, DateTimeOffset RetrievedAt);
