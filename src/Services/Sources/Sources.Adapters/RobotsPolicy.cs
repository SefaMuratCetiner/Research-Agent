using System.Collections.Concurrent;
using System.Text;
using Sources.Application;
using Sources.Application.Text;

namespace Sources.Adapters;

/// <summary>
/// Reads each host's robots.txt once an hour through the guarded fetcher. A missing or unreadable file allows all,
/// as the robots convention says.
/// </summary>
public sealed class RobotsPolicy(SafePageFetcher fetcher, FetchOptions options, TimeProvider time) : IRobotsPolicy
{
    private static readonly TimeSpan Lifetime = TimeSpan.FromHours(1);
    private readonly ConcurrentDictionary<string, (RobotsRules Rules, DateTimeOffset Expires)> _cache = new(StringComparer.OrdinalIgnoreCase);

    public async Task<bool> IsAllowedAsync(Uri url, CancellationToken cancellationToken)
    {
        var origin = url.GetLeftPart(UriPartial.Authority);
        if (!_cache.TryGetValue(origin, out var entry) || entry.Expires <= time.GetUtcNow())
        {
            entry = (await LoadAsync(new Uri(origin + "/robots.txt"), cancellationToken), time.GetUtcNow() + Lifetime);
            _cache[origin] = entry;
        }

        return entry.Rules.IsAllowed(string.IsNullOrEmpty(url.PathAndQuery) ? "/" : url.PathAndQuery);
    }

    private async Task<RobotsRules> LoadAsync(Uri robotsUrl, CancellationToken cancellationToken)
    {
        var page = await fetcher.FetchAnyTextAsync(robotsUrl, cancellationToken);
        if (page.IsFailure || page.Value.ContentType != "text/plain")
        {
            return RobotsRules.AllowAll;
        }

        return RobotsRules.Parse(Encoding.UTF8.GetString(page.Value.Body), options.RobotsAgentToken);
    }
}
