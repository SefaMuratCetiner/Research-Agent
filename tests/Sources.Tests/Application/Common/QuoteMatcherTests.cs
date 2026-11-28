using Sources.Application.Common;

namespace Sources.Tests.Application.Common;

public sealed class QuoteMatcherTests
{
    private const string Text = "Intro line.\n\nThe framework ships on “November 11, 2025” — with long‑term support.\nMore text follows.";

    [Fact]
    public void Locates_a_quote_despite_typographic_and_whitespace_differences()
    {
        var match = QuoteMatcher.Locate(Text, "The framework ships on \"November 11, 2025\" - with long-term support.");

        Assert.NotNull(match);
        Assert.Equal("The framework ships on “November 11, 2025” — with long‑term support.", Text[match.StartOffset..match.EndOffset]);
    }

    [Fact]
    public void Offsets_point_at_the_original_characters()
    {
        var match = QuoteMatcher.Locate(Text, "ships on")!;
        Assert.Null(match); // Too short to be a citation.

        var longer = QuoteMatcher.Locate(Text, "More text follows.")!;
        Assert.Equal("More text follows.", Text[longer.StartOffset..longer.EndOffset]);
    }

    [Fact]
    public void A_changed_word_does_not_match()
    {
        Assert.Null(QuoteMatcher.Locate(Text, "The framework ships on \"November 12, 2025\""));
        Assert.Null(QuoteMatcher.Locate(Text, "The framework shipped on \"November 11, 2025\""));
    }

    [Fact]
    public void Matches_checks_the_text_at_the_offsets()
    {
        var match = QuoteMatcher.Locate(Text, "with long-term support.")!;
        Assert.True(QuoteMatcher.Matches(Text, "with long-term support.", match.StartOffset, match.EndOffset));
        Assert.False(QuoteMatcher.Matches(Text, "with long-term support.", match.StartOffset + 1, match.EndOffset));
        Assert.False(QuoteMatcher.Matches(Text, "with long-term support.", -1, 5));
        Assert.False(QuoteMatcher.Matches(Text, "with long-term support.", 0, Text.Length + 1));
    }

    [Fact]
    public void Handles_surrogate_pairs_and_zero_width_characters()
    {
        const string text = "Emoji \U0001F600 here, and zero​width joins the words together.";
        var match = QuoteMatcher.Locate(text, "zerowidth joins the words")!;
        Assert.Equal("zero​width joins the words", text[match.StartOffset..match.EndOffset]);
    }
}
