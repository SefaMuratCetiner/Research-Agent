using System.Security.Cryptography;
using System.Text;
using ResearchAgent.Contracts.Sources;

namespace Sources.Application.Shared;

/// <summary>How a snapshot is keyed, hashed and returned, shared by capture and lookup.</summary>
public static class SnapshotText
{
    /// <summary>The URL without its fragment: two links to the same page share a snapshot.</summary>
    public static string Canonical(Uri url) => new UriBuilder(url) { Fragment = string.Empty }.Uri.AbsoluteUri;

    public static string Hash(string text) => "sha256:" + Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(text)));

    public static SnapshotResponse ToResponse(Snapshot s) => new(s.Id, s.Url, s.Title, s.Text, s.ContentHash, s.RetrievedAt);
}
