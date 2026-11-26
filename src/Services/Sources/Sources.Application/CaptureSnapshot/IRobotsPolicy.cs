namespace Sources.Application.CaptureSnapshot;

/// <summary>robots.txt of the page's host.</summary>
public interface IRobotsPolicy
{
    Task<bool> IsAllowedAsync(Uri url, CancellationToken cancellationToken);
}
