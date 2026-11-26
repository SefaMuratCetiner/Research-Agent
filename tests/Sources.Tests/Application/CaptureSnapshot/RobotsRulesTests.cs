using Sources.Application.CaptureSnapshot;

namespace Sources.Tests.Application.CaptureSnapshot;

public sealed class RobotsRulesTests
{
    private const string Robots =
        """
        User-agent: *
        Disallow: /private/
        Allow: /private/open$
        Disallow: /*.pdf$

        User-agent: ResearchAgentV4
        Disallow: /no-bots/
        """;

    [Fact]
    public void Uses_the_group_for_our_agent_when_present()
    {
        var rules = RobotsRules.Parse(Robots, "ResearchAgentV4");
        Assert.False(rules.IsAllowed("/no-bots/page"));
        Assert.True(rules.IsAllowed("/private/page")); // Our group does not list it.
    }

    [Fact]
    public void Falls_back_to_the_star_group_with_longest_match_and_wildcards()
    {
        var rules = RobotsRules.Parse(Robots, "SomeOtherBot");
        Assert.False(rules.IsAllowed("/private/page"));
        Assert.True(rules.IsAllowed("/private/open"));
        Assert.False(rules.IsAllowed("/docs/file.pdf"));
        Assert.True(rules.IsAllowed("/docs/file.pdf?x=1"));
        Assert.True(rules.IsAllowed("/"));
    }

    [Fact]
    public void Empty_disallow_allows_everything() =>
        Assert.True(RobotsRules.Parse("User-agent: *\nDisallow:\n", "x").IsAllowed("/anything"));
}
