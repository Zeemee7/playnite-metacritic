using MetacriticScore.Core;
using Xunit;

namespace MetacriticScore.Core.Tests
{
    public class RobotsTxtRulesTests
    {
        [Theory]
        [InlineData("/game/balatro/")]
        [InlineData("/game/baldurs-gate-3/critic-reviews/")]
        [InlineData("/robots.txt")]
        public void Parse_AllowsGamePagesAndPathsWithoutRules(string path)
        {
            var rules = RobotsTxtRules.Parse(TestData.LoadFixture("robots.txt"), MetacriticClient.ProductToken);

            Assert.True(rules.IsAllowed(path));
        }

        [Theory]
        [InlineData("/search")]
        [InlineData("/search?query=balatro")]
        [InlineData("/signup")]
        [InlineData("/login")]
        [InlineData("/user/someone")]
        [InlineData("/jl/abc")]
        [InlineData("/8264/ads")]
        public void Parse_DisallowsPathsFromWildcardGroup(string path)
        {
            var rules = RobotsTxtRules.Parse(TestData.LoadFixture("robots.txt"), MetacriticClient.ProductToken);

            Assert.False(rules.IsAllowed(path));
        }

        [Fact]
        public void Parse_UsesLongestMatchingRuleAndAllowOnTie()
        {
            const string content =
                "User-agent: *\n" +
                "Disallow: /game/\n" +
                "Allow: /game/public/\n" +
                "Allow: /tie\n" +
                "Disallow: /tie\n";

            var rules = RobotsTxtRules.Parse(content);

            Assert.False(rules.IsAllowed("/game/private/"));
            Assert.True(rules.IsAllowed("/game/public/page/"));
            Assert.True(rules.IsAllowed("/tie"));
        }

        [Fact]
        public void Parse_SupportsWildcardsAndEndAnchors()
        {
            const string content =
                "User-agent: *\n" +
                "Disallow: /*.pdf$\n" +
                "Disallow: /private/*/secret\n";

            var rules = RobotsTxtRules.Parse(content);

            Assert.False(rules.IsAllowed("/docs/file.pdf"));
            Assert.True(rules.IsAllowed("/docs/file.pdf.html"));
            Assert.False(rules.IsAllowed("/private/a/secret"));
            Assert.True(rules.IsAllowed("/private/a/other"));
        }

        [Fact]
        public void Parse_PrefersSpecificUserAgentGroupOverWildcard()
        {
            const string content =
                "User-agent: *\n" +
                "Disallow: /\n\n" +
                "User-agent: TestBot\n" +
                "Disallow: /private\n";

            var specific = RobotsTxtRules.Parse(content, "TestBot");
            var wildcard = RobotsTxtRules.Parse(content, "OtherBot");

            Assert.True(specific.IsAllowed("/game/balatro/"));
            Assert.False(specific.IsAllowed("/private/page"));
            Assert.False(wildcard.IsAllowed("/game/balatro/"));
        }

        [Fact]
        public void Parse_HandlesCommentsMultipleAgentsAndEmptyDisallow()
        {
            const string content =
                "# comment\r\n" +
                "User-agent: BotA\r\n" +
                "User-agent: BotB # inline\r\n" +
                "Disallow:\r\n" +
                "\r\n" +
                "User-agent: *\r\n" +
                "Disallow: /search\r\n";

            Assert.True(RobotsTxtRules.Parse(content, "BotA").IsAllowed("/anything"));
            Assert.True(RobotsTxtRules.Parse(content, "BotB").IsAllowed("/anything"));
            Assert.False(RobotsTxtRules.Parse(content, "Other").IsAllowed("/search"));
        }

        [Theory]
        [InlineData("")]
        [InlineData(null)]
        public void Parse_EmptyContentAllowsEverything(string? content)
        {
            Assert.True(RobotsTxtRules.Parse(content).IsAllowed("/game/balatro/"));
        }
    }
}
