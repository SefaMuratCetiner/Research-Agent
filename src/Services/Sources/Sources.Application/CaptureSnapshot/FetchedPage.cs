namespace Sources.Application.CaptureSnapshot;

public sealed record FetchedPage(Uri FinalUrl, int StatusCode, string ContentType, byte[] Body, string? Charset);
