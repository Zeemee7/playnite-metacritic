using System.Collections.Generic;
using MetacriticScore.Core;
using Xunit;

namespace MetacriticScore.Core.Tests
{
    public class MetacriticPlatformTests
    {
        [Theory]
        [InlineData("PC (Windows)", "pc")]
        [InlineData("PC", "pc")]
        [InlineData("Windows", "pc")]
        [InlineData("PlayStation 5", "playstation-5")]
        [InlineData("PS5", "playstation-5")]
        [InlineData("Sony PlayStation 5", "playstation-5")]
        [InlineData("PlayStation 4", "playstation-4")]
        [InlineData("Nintendo Switch", "nintendo-switch")]
        [InlineData("Nintendo Switch 2", "nintendo-switch-2")]
        [InlineData("Xbox Series X|S", "xbox-series-x")]
        [InlineData("Xbox Series X/S", "xbox-series-x")]
        [InlineData("Xbox Series X", "xbox-series-x")]
        [InlineData("Xbox One", "xbox-one")]
        [InlineData("Xbox 360", "xbox-360")]
        [InlineData("iOS (iPhone/iPad)", "ios-iphoneipad")]
        [InlineData("Android", "android")]
        [InlineData("Mac", "mac")]
        [InlineData("Linux", "linux")]
        [InlineData("Wii U", "wii-u")]
        [InlineData("PlayStation Vita", "playstation-vita")]
        [InlineData("  playstation   5  ", "playstation-5")]
        public void TryGetPlatformId_MapsCommonPlayniteNames(string platformName, string expected)
        {
            Assert.True(MetacriticPlatform.TryGetPlatformId(platformName, out var platformId));
            Assert.Equal(expected, platformId);
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("   ")]
        [InlineData("Unknown Platform")]
        [InlineData("Commodore 64")]
        public void TryGetPlatformId_UnknownNamesAreNotMapped(string? platformName)
        {
            Assert.False(MetacriticPlatform.TryGetPlatformId(platformName, out _));
        }

        [Fact]
        public void ResolvePlatform_LinkQueryPlatformWinsOverPlaynitePlatform()
        {
            var game = new GameScoreTarget(
                "1",
                "Balatro",
                new[] { "https://www.metacritic.com/game/balatro/?platform=playstation-5" },
                platforms: new[] { "PC (Windows)" });

            Assert.Equal("playstation-5", MetacriticPlatform.ResolvePlatform(game));
        }

        [Fact]
        public void ResolvePlatform_LegacyLinkPlatformWinsOverPlaynitePlatform()
        {
            var game = new GameScoreTarget(
                "1",
                "Balatro",
                new[] { "https://www.metacritic.com/game/xbox-one/balatro/" },
                platforms: new[] { "PC (Windows)" });

            Assert.Equal("xbox-one", MetacriticPlatform.ResolvePlatform(game));
        }

        [Fact]
        public void ResolvePlatform_SubpagePlatformQueryIsRecognized()
        {
            var game = new GameScoreTarget(
                "1",
                "Balatro",
                new[] { "https://www.metacritic.com/game/balatro/critic-reviews/?platform=nintendo-switch" },
                platforms: new[] { "PC (Windows)" });

            Assert.Equal("nintendo-switch", MetacriticPlatform.ResolvePlatform(game));
        }

        [Fact]
        public void ResolvePlatform_LinkWithoutPlatformDoesNotPreventPlaynitePlatform()
        {
            var game = new GameScoreTarget(
                "1",
                "Balatro",
                new[] { "https://www.metacritic.com/game/balatro/" },
                platforms: new[] { "PC (Windows)" });

            Assert.Equal("pc", MetacriticPlatform.ResolvePlatform(game));
        }

        [Fact]
        public void ResolvePlatform_UsesFirstMappedPlatformInPlayniteOrder()
        {
            var game = new GameScoreTarget(
                "1",
                "Balatro",
                platforms: new[] { "Unknown Platform", "Xbox Series X|S", "PlayStation 5" });

            Assert.Equal("xbox-series-x", MetacriticPlatform.ResolvePlatform(game));
        }

        [Fact]
        public void ResolvePlatform_FirstExplicitLinkPlatformWinsAmongLinks()
        {
            var game = new GameScoreTarget(
                "1",
                "Balatro",
                new[]
                {
                    "https://www.metacritic.com/game/balatro/",
                    "https://www.metacritic.com/game/balatro/?platform=pc",
                    "https://www.metacritic.com/game/balatro/?platform=playstation-5"
                },
                platforms: new[] { "Nintendo Switch" });

            Assert.Equal("pc", MetacriticPlatform.ResolvePlatform(game));
        }

        [Fact]
        public void ResolvePlatform_InvalidOrEmptyQueryPlatformFallsBackToPlaynitePlatform()
        {
            var game = new GameScoreTarget(
                "1",
                "Balatro",
                new[]
                {
                    "https://www.metacritic.com/game/balatro/?platform=",
                    "https://www.metacritic.com/game/balatro/?platform=not_valid"
                },
                platforms: new[] { "PlayStation 5" });

            Assert.Equal("playstation-5", MetacriticPlatform.ResolvePlatform(game));
        }

        [Fact]
        public void ResolvePlatform_NoPlatformOrUnmappedPlatforms_ReturnsNull()
        {
            Assert.Null(MetacriticPlatform.ResolvePlatform(new GameScoreTarget("1", "Game")));
            Assert.Null(
                MetacriticPlatform.ResolvePlatform(
                    new GameScoreTarget("1", "Game", platforms: new[] { "Unknown Platform" })));
        }

        [Fact]
        public void ResolvePlatform_NullGameThrows()
        {
            Assert.Throws<System.ArgumentNullException>(() => MetacriticPlatform.ResolvePlatform(null!));
        }
    }
}
