using ResearchAgent.SharedKernel;

namespace Sources.Application.Shared;

/// <summary>The expected failures of this module. Codes start with "sources.".</summary>
public sealed class SourcesErrors : IErrorCatalog
{
    public string Prefix => "sources";

    public IReadOnlyCollection<Error> Errors { get; } = ErrorCatalog.Collect(typeof(SourcesErrors));

    public static readonly Error InvalidRequest = Error.Validation("sources.invalid_request", "The request is not valid.");
    public static readonly Error InvalidUrl = Error.Validation("sources.invalid_url", "The URL must be an absolute http or https URL.");
    public static readonly Error QueryRequired = Error.Validation("sources.query_required", "The search query is required.");
    public static readonly Error QuoteRequired = Error.Validation("sources.quote_required", "The quote is required.");
    public static readonly Error BlockedAddress = Error.Forbidden("sources.blocked_address", "The URL points to a private or reserved address.");
    public static readonly Error BlockedByRobots = Error.Forbidden("sources.blocked_by_robots", "The site's robots.txt does not allow fetching this page.");
    public static readonly Error TooManyRedirects = Error.Conflict("sources.too_many_redirects", "The page redirected too many times.");
    public static readonly Error FetchFailed = Error.Conflict("sources.fetch_failed", "The page could not be fetched.");
    public static readonly Error FetchTimeout = Error.Conflict("sources.fetch_timeout", "The page took too long to answer.");
    public static readonly Error TooLarge = Error.Conflict("sources.too_large", "The page is larger than the capture limit.");
    public static readonly Error UnsupportedContent = Error.Conflict("sources.unsupported_content", "Only HTML and plain-text pages can be captured.");
    public static readonly Error NoText = Error.Conflict("sources.no_text", "The page has no readable text.");
    public static readonly Error SnapshotNotFound = Error.NotFound("sources.snapshot_not_found", "The snapshot does not exist.");
    public static readonly Error SearchUnavailable = Error.Unexpected("sources.search_unavailable", "The search provider did not answer.");
}
