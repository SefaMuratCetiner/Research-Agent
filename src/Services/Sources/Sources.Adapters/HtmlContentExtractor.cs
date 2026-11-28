using System.Text;
using AngleSharp.Dom;
using AngleSharp.Html.Parser;
using ResearchAgent.SharedKernel;
using Sources.Application.CaptureSnapshot;
using Sources.Application.Common;

namespace Sources.Adapters;

/// <summary>
/// Readable text from HTML: drops scripts, styles, navigation, forms and other chrome, prefers the main content
/// element when it holds most of the text, and keeps paragraph breaks. Plain text is passed through.
/// </summary>
public sealed class HtmlContentExtractor : IContentExtractor
{
    private static readonly HashSet<string> _removed = new(StringComparer.OrdinalIgnoreCase)
    {
        "script", "style", "noscript", "template", "svg", "canvas", "iframe", "object", "embed", "form", "button",
        "select", "input", "textarea", "nav", "footer", "aside", "dialog", "menu",
    };

    private static readonly HashSet<string> _blocks = new(StringComparer.OrdinalIgnoreCase)
    {
        "p", "div", "section", "article", "main", "header", "h1", "h2", "h3", "h4", "h5", "h6", "li", "ul", "ol", "dl",
        "dt", "dd", "blockquote", "pre", "table", "tr", "figure", "figcaption", "address", "hr", "br", "caption",
    };

    public Result<ExtractedContent> Extract(FetchedPage page)
    {
        var raw = Decode(page);
        if (page.ContentType == "text/plain")
        {
            var plain = Tidy(raw);
            return plain.Length == 0 ? SourcesErrors.NoText : new ExtractedContent(page.FinalUrl.Host, plain);
        }

        var document = new HtmlParser().ParseDocument(raw);
        var title = FirstNonEmpty(
            document.QuerySelector("meta[property='og:title']")?.GetAttribute("content"),
            document.Title,
            document.QuerySelector("h1")?.TextContent) ?? page.FinalUrl.Host;

        foreach (var element in document.All.Where(e => _removed.Contains(e.LocalName) || IsHidden(e)).ToList())
        {
            element.Remove();
        }

        var body = (IElement?)document.Body ?? document.DocumentElement;
        var main = document.QuerySelector("main") ?? document.QuerySelector("article") ?? document.QuerySelector("[role=main]");
        var root = main is not null && main.TextContent.Length >= body.TextContent.Length * 0.4 ? main : body;

        var builder = new StringBuilder();
        Walk(root, builder);
        var text = Tidy(builder.ToString());
        return text.Length < 40 ? SourcesErrors.NoText : new ExtractedContent(Tidy(title), text);
    }

    private static bool IsHidden(IElement element) =>
        element.HasAttribute("hidden")
        || string.Equals(element.GetAttribute("aria-hidden"), "true", StringComparison.OrdinalIgnoreCase)
        || (element.GetAttribute("style")?.Replace(" ", string.Empty, StringComparison.Ordinal).Contains("display:none", StringComparison.OrdinalIgnoreCase) ?? false);

    private static void Walk(INode node, StringBuilder builder)
    {
        foreach (var child in node.ChildNodes)
        {
            switch (child)
            {
                case IText text:
                    builder.Append(text.Data);
                    break;
                case IElement element:
                    var block = _blocks.Contains(element.LocalName);
                    if (block)
                    {
                        builder.Append('\n');
                    }

                    if (element.LocalName is "td" or "th")
                    {
                        builder.Append(' ');
                    }

                    Walk(element, builder);
                    if (block)
                    {
                        builder.Append('\n');
                    }

                    break;
            }
        }
    }

    /// <summary>Collapses spaces inside lines and keeps at most one blank line between paragraphs.</summary>
    internal static string Tidy(string text)
    {
        var lines = text.Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n').Split('\n')
            .Select(line => string.Join(' ', line.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)));
        var builder = new StringBuilder();
        var blank = 0;
        foreach (var line in lines)
        {
            if (line.Length == 0)
            {
                blank++;
                continue;
            }

            if (builder.Length > 0)
            {
                builder.Append(blank > 0 ? "\n\n" : "\n");
            }

            builder.Append(line);
            blank = 0;
        }

        return builder.ToString();
    }

    private static string Decode(FetchedPage page)
    {
        Encoding encoding;
        try
        {
            encoding = page.Charset is { Length: > 0 } charset ? Encoding.GetEncoding(charset.Trim('"')) : Encoding.UTF8;
        }
        catch (ArgumentException)
        {
            encoding = Encoding.UTF8;
        }

        return encoding.GetString(page.Body);
    }

    private static string? FirstNonEmpty(params string?[] values) => values.FirstOrDefault(v => !string.IsNullOrWhiteSpace(v))?.Trim();
}
