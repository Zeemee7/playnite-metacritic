using MetacriticScore.Core;
using Xunit;

namespace MetacriticScore.Core.Tests
{
    public class MetacriticPageParserTests
    {
        [Fact]
        public void Parse_ExtractsMetascoreAndUserScoreFromGamePage()
        {
            var parsed = MetacriticPageParser.Parse(TestData.LoadFixture("game-page.html"));

            Assert.True(parsed.IsRecognized);
            Assert.Equal(90, parsed.CriticScore);
            Assert.Equal(8.4, parsed.UserScore);
            Assert.False(parsed.CriticScoreIsTbd);
            Assert.False(parsed.UserScoreIsTbd);
        }

        [Fact]
        public void Parse_IgnoresRelatedGamesAndMyScorePlaceholders()
        {
            var parsed = MetacriticPageParser.Parse(TestData.LoadFixture("game-page.html"));

            Assert.NotEqual(99, parsed.CriticScore);
            Assert.NotEqual(10d, parsed.UserScore);
        }

        [Fact]
        public void Parse_ReturnsNullScoresForUnscoredGames()
        {
            var parsed = MetacriticPageParser.Parse(TestData.LoadFixture("game-page-tbd.html"));

            Assert.True(parsed.IsRecognized);
            Assert.Null(parsed.CriticScore);
            Assert.Null(parsed.UserScore);
            Assert.True(parsed.CriticScoreIsTbd);
            Assert.True(parsed.UserScoreIsTbd);
        }

        [Fact]
        public void Parse_DetectsSingleTbdScoreWithoutMarkingTheOtherAsTbd()
        {
            const string html =
                "<div data-testid=\"product-score\"><div data-testid=\"global-score-header\">Metascore</div>" +
                "<span data-testid=\"global-score-tbd\">tbd</span></div>" +
                "<div data-testid=\"product-score\"><div data-testid=\"global-score-header\">User score</div>" +
                "<span data-testid=\"global-score-value\">8.1</span></div>";

            var parsed = MetacriticPageParser.Parse(html);

            Assert.True(parsed.IsRecognized);
            Assert.Null(parsed.CriticScore);
            Assert.True(parsed.CriticScoreIsTbd);
            Assert.Equal(8.1, parsed.UserScore);
            Assert.False(parsed.UserScoreIsTbd);
        }

        [Fact]
        public void Parse_RecognizesUnscoredPageWithGlobalScoreTbdElements()
        {
            const string html =
                "<script type=\"application/ld+json\">{\"@type\":\"VideoGame\",\"name\":\"DOOM I Enhanced\"}</script>" +
                "<div data-testid=\"product-score\"><div data-testid=\"global-score-header\">Metascore</div>" +
                "<span data-testid=\"global-score-tbd\">tbd</span></div>" +
                "<div data-testid=\"product-score\"><div data-testid=\"global-score-header\">User score</div>" +
                "<span data-testid=\"global-score-tbd\">tbd</span></div>";

            var parsed = MetacriticPageParser.Parse(html);

            Assert.True(parsed.IsRecognized);
            Assert.Null(parsed.CriticScore);
            Assert.Null(parsed.UserScore);
            Assert.True(parsed.CriticScoreIsTbd);
            Assert.True(parsed.UserScoreIsTbd);
        }

        [Fact]
        public void Parse_RecognizesNonGamePage()
        {
            var parsed = MetacriticPageParser.Parse(TestData.LoadFixture("not-a-game-page.html"));

            Assert.False(parsed.IsRecognized);
            Assert.Null(parsed.CriticScore);
            Assert.Null(parsed.UserScore);
        }

        [Fact]
        public void Parse_UsesJsonLdWhenDomMetascoreIsMissing()
        {
            var parsed = MetacriticPageParser.Parse(TestData.LoadFixture("game-page-jsonld-only.html"));

            Assert.True(parsed.IsRecognized);
            Assert.Equal(87, parsed.CriticScore);
            Assert.Equal(7.9, parsed.UserScore);
        }

        [Fact]
        public void Parse_StillParsesDomScoresWhenJsonLdIsMalformed()
        {
            var parsed = MetacriticPageParser.Parse(TestData.LoadFixture("game-page-malformed-jsonld.html"));

            Assert.True(parsed.IsRecognized);
            Assert.Equal(88, parsed.CriticScore);
            Assert.Equal(8.1, parsed.UserScore);
        }

        [Fact]
        public void Parse_RejectsOutOfRangeScores()
        {
            var parsed = MetacriticPageParser.Parse(TestData.LoadFixture("game-page-out-of-range.html"));

            Assert.True(parsed.IsRecognized);
            Assert.Null(parsed.CriticScore);
            Assert.Null(parsed.UserScore);
            Assert.False(parsed.CriticScoreIsTbd);
            Assert.False(parsed.UserScoreIsTbd);
        }

        [Fact]
        public void Parse_HandlesHtmlEncodedHeaders()
        {
            var html = "<div data-testid=\"product-score\"><div data-testid=\"global-score-header\">User&nbsp;score</div>" +
                       "<span data-testid=\"global-score-value\">8.4</span></div>";

            var parsed = MetacriticPageParser.Parse(html);

            Assert.True(parsed.IsRecognized);
            Assert.Equal(8.4, parsed.UserScore);
        }

        [Theory]
        [InlineData("")]
        [InlineData("<html><body>not a game page</body></html>")]
        public void Parse_EmptyOrUnrelatedHtml_IsNotRecognized(string html)
        {
            var parsed = MetacriticPageParser.Parse(html);

            Assert.False(parsed.IsRecognized);
            Assert.Null(parsed.CriticScore);
            Assert.Null(parsed.UserScore);
        }

        [Theory]
        [InlineData("PC", "pc")]
        [InlineData("PlayStation 5", "playstation-5")]
        [InlineData("Xbox Series X", "xbox-series-x")]
        [InlineData("Nintendo Switch", "nintendo-switch")]
        [InlineData("iOS (iPhone/iPad)", "ios-iphoneipad")]
        public void Parse_ExtractsPlatformFromPlatformSelectorTitle(string title, string expectedPlatform)
        {
            var html =
                ScoreBlock(90, 8.4) +
                "<div data-testid=\"platform-selector\"><span title=\"" + title + "\"></span></div>";

            var parsed = MetacriticPageParser.Parse(html);

            Assert.True(parsed.IsRecognized);
            Assert.Equal(expectedPlatform, parsed.Platform);
        }

        [Fact]
        public void Parse_ExtractsPlatformFromPlatformSelectorDataAttribute()
        {
            var html =
                ScoreBlock(90, 8.4) +
                "<div data-testid=\"platform-selector\" data-platform-slug=\"xbox-series-x\"></div>";

            var parsed = MetacriticPageParser.Parse(html);

            Assert.Equal("xbox-series-x", parsed.Platform);
        }

        [Fact]
        public void Parse_ExtractsPlatformFromReviewCountLinkWhenSelectorIsMissing()
        {
            var html =
                ScoreBlock(90, 8.4) +
                "<a data-testid=\"global-score-review-count-link\" href=\"/game/test/critic-reviews/?platform=nintendo-switch\">" +
                "Based on 10 Critic Reviews</a>";

            var parsed = MetacriticPageParser.Parse(html);

            Assert.Equal("nintendo-switch", parsed.Platform);
        }

        [Fact]
        public void Parse_ReturnsNullPlatformWhenPageHasNoPlatformMarker()
        {
            var parsed = MetacriticPageParser.Parse(TestData.LoadFixture("game-page.html"));

            Assert.Null(parsed.Platform);
        }

        private static string ScoreBlock(int metascore, double userScore)
        {
            return
                "<div data-testid=\"product-score\"><div data-testid=\"global-score-header\">Metascore</div>" +
                "<span data-testid=\"global-score-value\">" + metascore + "</span></div>" +
                "<div data-testid=\"product-score\"><div data-testid=\"global-score-header\">User score</div>" +
                "<span data-testid=\"global-score-value\">" +
                userScore.ToString(System.Globalization.CultureInfo.InvariantCulture) +
                "</span></div>";
        }
    }
}
