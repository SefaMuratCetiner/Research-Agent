using System.Globalization;
using System.Text;

namespace Sources.Application.Shared;

/// <summary>
/// Finds and checks quotes in snapshot text. Both sides are normalised the same way (Unicode NFKC, typographic quotes
/// and dashes to ASCII, zero-width characters removed, whitespace runs to one space), and matches are mapped back to
/// offsets in the original text, so a citation points at the exact stored characters. No fuzzy matching: a quote
/// that differs in any word does not match.
/// </summary>
public static class QuoteMatcher
{
    public const int MinimumQuoteLength = 12;

    public sealed record Match(int StartOffset, int EndOffset);

    public static Match? Locate(string text, string quote)
    {
        var normalizedQuote = Normalize(quote).Text.Trim();
        if (normalizedQuote.Length < MinimumQuoteLength)
        {
            return null;
        }

        var normalized = Normalize(text);
        var index = normalized.Text.IndexOf(normalizedQuote, StringComparison.Ordinal);
        if (index < 0)
        {
            return null;
        }

        return new Match(normalized.Start[index], normalized.End[index + normalizedQuote.Length - 1]);
    }

    public static bool Matches(string text, string quote, int startOffset, int endOffset)
    {
        if (startOffset < 0 || endOffset > text.Length || startOffset >= endOffset)
        {
            return false;
        }

        var expected = Normalize(quote).Text.Trim();
        return expected.Length >= MinimumQuoteLength
            && string.Equals(Normalize(text[startOffset..endOffset]).Text.Trim(), expected, StringComparison.Ordinal);
    }

    /// <summary>The normalised text, and for each of its characters the start and end offsets in the original.</summary>
    internal sealed record Normalized(string Text, int[] Start, int[] End);

    internal static Normalized Normalize(string text)
    {
        var builder = new StringBuilder(text.Length);
        var starts = new List<int>(text.Length);
        var ends = new List<int>(text.Length);
        var lastWasSpace = true; // Drop leading whitespace.

        var i = 0;
        while (i < text.Length)
        {
            var length = char.IsSurrogatePair(text, i) ? 2 : 1;
            var element = text.Substring(i, length);
            foreach (var c in Fold(element))
            {
                if (char.IsWhiteSpace(c))
                {
                    if (!lastWasSpace)
                    {
                        builder.Append(' ');
                        starts.Add(i);
                        ends.Add(i + length);
                        lastWasSpace = true;
                    }
                    else if (ends.Count > 0 && builder.Length > 0 && builder[^1] == ' ')
                    {
                        ends[^1] = i + length;
                    }

                    continue;
                }

                builder.Append(c);
                starts.Add(i);
                ends.Add(i + length);
                lastWasSpace = false;
            }

            i += length;
        }

        return new Normalized(builder.ToString(), [.. starts], [.. ends]);
    }

    private static string Fold(string element)
    {
        var folded = element.Normalize(NormalizationForm.FormKC);
        var builder = new StringBuilder(folded.Length);
        foreach (var c in folded)
        {
            switch (c)
            {
                case '‘' or '’' or '‚' or '‛' or '′' or '`' or '´':
                    builder.Append('\'');
                    break;
                case '“' or '”' or '„' or '‟' or '″' or '«' or '»':
                    builder.Append('"');
                    break;
                case '‐' or '‑' or '‒' or '–' or '—' or '―' or '−':
                    builder.Append('-');
                    break;
                case '­' or '​' or '‌' or '‍' or '⁠' or '﻿':
                    break; // Soft hyphen and zero-width characters.
                default:
                    if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.Format)
                    {
                        builder.Append(c);
                    }

                    break;
            }
        }

        return builder.ToString();
    }
}
