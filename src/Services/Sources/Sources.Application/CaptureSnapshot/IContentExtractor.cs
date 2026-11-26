using ResearchAgent.SharedKernel;

namespace Sources.Application.CaptureSnapshot;

/// <summary>Turns a fetched page into readable text without navigation, scripts or styling.</summary>
public interface IContentExtractor
{
    Result<ExtractedContent> Extract(FetchedPage page);
}
