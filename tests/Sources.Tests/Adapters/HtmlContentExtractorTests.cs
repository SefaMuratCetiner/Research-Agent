using System.Text;
using Sources.Adapters;
using Sources.Application.CaptureSnapshot;
using Sources.Application.Common;

namespace Sources.Tests.Adapters;

public sealed class HtmlContentExtractorTests
{
    private static FetchedPage Page(string html, string type = "text/html", string? charset = "utf-8") =>
        new(new Uri("https://example.org/a"), 200, type, Encoding.UTF8.GetBytes(html), charset);

    [Fact]
    public void Keeps_main_content_and_drops_chrome()
    {
        var html =
            """
            <html><head><title>Fallback</title><meta property="og:title" content="Real Title"><script>var x = 1;</script></head>
            <body><nav>Home | About</nav>
            <main><h1>Heading</h1><p>First paragraph with   extra   spaces.</p><p>Second paragraph.</p>
            <div hidden>Hidden text</div><div style="display: none">Also hidden</div></main>
            <footer>Copyright</footer></body></html>
            """;

        var content = new HtmlContentExtractor().Extract(Page(html)).Value;

        Assert.Equal("Real Title", content.Title);
        Assert.Contains("First paragraph with extra spaces.", content.Text);
        Assert.Contains("Second paragraph.", content.Text);
        Assert.DoesNotContain("Home | About", content.Text);
        Assert.DoesNotContain("Copyright", content.Text);
        Assert.DoesNotContain("var x", content.Text);
        Assert.DoesNotContain("hidden", content.Text, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Plain_text_is_passed_through()
    {
        var content = new HtmlContentExtractor().Extract(Page("Line one of the text file.\n\n\n\nLine two of the text file.", "text/plain")).Value;
        Assert.Equal("Line one of the text file.\n\nLine two of the text file.", content.Text);
    }

    [Fact]
    public void A_page_without_text_is_refused() =>
        Assert.Equal(SourcesErrors.NoText, new HtmlContentExtractor().Extract(Page("<html><body><script>x</script></body></html>")).Error);
}
