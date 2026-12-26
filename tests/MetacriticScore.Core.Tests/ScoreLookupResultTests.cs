using MetacriticScore.Core;
using Xunit;

namespace MetacriticScore.Core.Tests
{
    public class ScoreLookupResultTests
    {
        [Fact]
        public void ProvidesOrClearsScore_NumericScores_True()
        {
            Assert.True(ScoreLookupResult.Found(90, 8.4, "balatro").ProvidesOrClearsScore);
            Assert.True(ScoreLookupResult.Found(90, null, "critic-only").ProvidesOrClearsScore);
            Assert.True(ScoreLookupResult.Found(null, 8.4, "community-only").ProvidesOrClearsScore);
        }

        [Fact]
        public void ProvidesOrClearsScore_ExplicitTbd_True()
        {
            Assert.True(
                ScoreLookupResult.Found(null, null, "upcoming", criticScoreIsTbd: true, userScoreIsTbd: false)
                    .ProvidesOrClearsScore);
            Assert.True(
                ScoreLookupResult.Found(null, null, "upcoming", criticScoreIsTbd: false, userScoreIsTbd: true)
                    .ProvidesOrClearsScore);
        }

        [Fact]
        public void ProvidesOrClearsScore_FoundWithoutScoresOrTbd_False()
        {
            Assert.False(ScoreLookupResult.Found(null, null, "unscored").ProvidesOrClearsScore);
        }

        [Fact]
        public void ProvidesOrClearsScore_UnsuccessfulOutcomes_False()
        {
            Assert.False(ScoreLookupResult.NotFound().ProvidesOrClearsScore);
            Assert.False(ScoreLookupResult.Disabled().ProvidesOrClearsScore);
            Assert.False(ScoreLookupResult.Blocked("blocked").ProvidesOrClearsScore);
            Assert.False(ScoreLookupResult.Error("error").ProvidesOrClearsScore);
        }

        [Fact]
        public void MetacriticUrl_WithPlatform_IncludesPlatformQueryParameter()
        {
            var result = ScoreLookupResult.Found(90, 8.4, "balatro", platform: "pc");

            Assert.Equal("pc", result.Platform);
            Assert.Equal("https://www.metacritic.com/game/balatro/?platform=pc", result.MetacriticUrl);
        }

        [Fact]
        public void MetacriticUrl_WithoutPlatform_UsesPlatformlessCanonicalUrl()
        {
            var result = ScoreLookupResult.Found(90, 8.4, "balatro");

            Assert.Null(result.Platform);
            Assert.Equal("https://www.metacritic.com/game/balatro/", result.MetacriticUrl);
        }
    }
}
