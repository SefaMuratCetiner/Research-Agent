using ResearchAgent.SharedKernel;

namespace Sources.Application.Common;

/// <summary>The expected failures of this module. Codes start with "sources.".</summary>
public sealed class SourcesErrors : IErrorCatalog
{
    public string Prefix => "sources";

    public IReadOnlyCollection<AppError> Errors { get; } = ErrorCatalog.Collect(typeof(SourcesErrors));

    public static readonly AppError InvalidRequest = AppError.Validation("sources.invalid_request", "The request is not valid.");
    public static readonly AppError InvalidUrl = AppError.Validation("sources.invalid_url", "The URL must be an absolute http or https URL.");
    public static readonly AppError QueryRequired = AppError.Validation("sources.query_required", "The search query is required.");
    public static readonly AppError QuoteRequired = AppError.Validation("sources.quote_required", "The quote is required.");
    public static readonly AppError BlockedAddress = AppError.Forbidden("sources.blocked_address", "The URL points to a private or reserved address.");
    public static readonly AppError BlockedByRobots = AppError.Forbidden("sources.blocked_by_robots", "The site's robots.txt does not allow fetching this page.");
    public static readonly AppError TooManyRedirects = AppError.Conflict("sources.too_many_redirects", "The page redirected too many times.");
    public static readonly AppError FetchFailed = AppError.Conflict("sources.fetch_failed", "The page could not be fetched.");
    public static readonly AppError FetchTimeout = AppError.Conflict("sources.fetch_timeout", "The page took too long to answer.");
    public static readonly AppError TooLarge = AppError.Conflict("sources.too_large", "The page is larger than the capture limit.");
    public static readonly AppError UnsupportedContent = AppError.Conflict("sources.unsupported_content", "Only HTML and plain-text pages can be captured.");
    public static readonly AppError NoText = AppError.Conflict("sources.no_text", "The page has no readable text.");
    public static readonly AppError SnapshotNotFound = AppError.NotFound("sources.snapshot_not_found", "The snapshot does not exist.");
    public static readonly AppError SearchUnavailable = AppError.Unexpected("sources.search_unavailable", "The search provider did not answer.");
}
