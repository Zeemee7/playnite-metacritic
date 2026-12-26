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
    }
}
