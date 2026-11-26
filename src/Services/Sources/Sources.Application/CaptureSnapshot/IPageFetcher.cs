using ResearchAgent.SharedKernel;

namespace Sources.Application.CaptureSnapshot;

/// <summary>Fetches a public page. Enforces the address policy on every hop, the redirect limit and the size and time caps.</summary>
public interface IPageFetcher
{
    Task<Result<FetchedPage>> FetchAsync(Uri url, CancellationToken cancellationToken);
}
