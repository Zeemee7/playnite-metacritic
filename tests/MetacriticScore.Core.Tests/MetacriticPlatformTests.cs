using System;
using System.Collections.Generic;
using MetacriticScore.Core;
using Xunit;

namespace MetacriticScore.Core.Tests
{
    public class MetacriticPlatformTests
    {
        private static PluginSettings ConfiguredSettings(
            string? defaultPlatform,
            params (string PlaynitePlatform, string? MetacriticPlatform)[] mappings)
        {
            var settings = new PluginSettings { DefaultMetacriticPlatform = defaultPlatform };
            foreach (var mapping in mappings)
            {
                settings.PlatformMappings.Add(
                    new PlatformMapping
                    {
                        PlaynitePlatform = mapping.PlaynitePlatform,
                        MetacriticPlatform = mapping.MetacriticPlatform
                    });
            }

            return settings;
        }

        [Fact]
        public void KnownPlatformIds_ContainsExpectedIdentifiers()
        {
            Assert.Contains("pc", MetacriticPlatform.KnownPlatformIds);
            Assert.Contains("playstation-5", MetacriticPlatform.KnownPlatformIds);
            Assert.Contains("nintendo-switch", MetacriticPlatform.KnownPlatformIds);
            Assert.Contains("xbox-series-x", MetacriticPlatform.KnownPlatformIds);
            Assert.All(
                MetacriticPlatform.KnownPlatformIds,
                id => Assert.True(MetacriticPlatform.IsValidPlatformId(id)));
            Assert.Equal(
                MetacriticPlatform.KnownPlatformIds.Count,
                new HashSet<string>(MetacriticPlatform.KnownPlatformIds, StringComparer.OrdinalIgnoreCase).Count);
        }

        [Fact]
        public void ResolvePlatform_HasNoBuiltInPlaynitePlatformMapping()
        {
            var game = new GameScoreTarget("1", "Balatro", platforms: new[] { "PC (Windows)" });

            Assert.Null(MetacriticPlatform.ResolvePlatform(game, new PluginSettings()));
        }

        [Fact]
        public void ResolvePlatform_LinkQueryPlatformWinsOverMappingAndDefault()
        {
            var game = new GameScoreTarget(
                "1",
                "Balatro",
                new[] { "https://www.metacritic.com/game/balatro/?platform=playstation-5" },
                platforms: new[] { "PC (Windows)" });
            var settings = ConfiguredSettings("nintendo-switch", ("PC (Windows)", "pc"));

            Assert.Equal("playstation-5", MetacriticPlatform.ResolvePlatform(game, settings));
        }

        [Fact]
        public void ResolvePlatform_LegacyLinkPlatformWinsOverMappingAndDefault()
        {
            var game = new GameScoreTarget(
                "1",
                "Balatro",
                new[] { "https://www.metacritic.com/game/xbox-one/balatro/" },
                platforms: new[] { "PC (Windows)" });
            var settings = ConfiguredSettings("nintendo-switch", ("PC (Windows)", "pc"));

            Assert.Equal("xbox-one", MetacriticPlatform.ResolvePlatform(game, settings));
        }

        [Fact]
        public void ResolvePlatform_SubpagePlatformQueryIsRecognized()
        {
            var game = new GameScoreTarget(
                "1",
                "Balatro",
                new[] { "https://www.metacritic.com/game/balatro/critic-reviews/?platform=nintendo-switch" },
                platforms: new[] { "PC (Windows)" });
            var settings = ConfiguredSettings(null, ("PC (Windows)", "pc"));

            Assert.Equal("nintendo-switch", MetacriticPlatform.ResolvePlatform(game, settings));
        }

        [Fact]
        public void ResolvePlatform_LinkWithoutPlatformUsesConfiguredMapping()
        {
            var game = new GameScoreTarget(
                "1",
                "Balatro",
                new[] { "https://www.metacritic.com/game/balatro/" },
                platforms: new[] { "PC (Windows)" });
            var settings = ConfiguredSettings("nintendo-switch", ("PC (Windows)", "pc"));

            Assert.Equal("pc", MetacriticPlatform.ResolvePlatform(game, settings));
        }

        [Fact]
        public void ResolvePlatform_LinkWithoutPlatformUsesConfiguredDefaultWhenNoPlatformIsMapped()
        {
            var game = new GameScoreTarget(
                "1",
                "Balatro",
                new[] { "https://www.metacritic.com/game/balatro/" },
                platforms: new[] { "Unknown Platform" });
            var settings = ConfiguredSettings("nintendo-switch");

            Assert.Equal("nintendo-switch", MetacriticPlatform.ResolvePlatform(game, settings));
        }

        [Fact]
        public void ResolvePlatform_HighestPriorityMappingWinsRegardlessOfGamePlatformOrder()
        {
            var game = new GameScoreTarget(
                "1",
                "Balatro",
                platforms: new[] { "PlayStation 5", "Xbox Series X|S" });
            var settings = ConfiguredSettings(
                null,
                ("Xbox Series X|S", "xbox-series-x"),
                ("PlayStation 5", "playstation-5"));

            Assert.Equal("xbox-series-x", MetacriticPlatform.ResolvePlatform(game, settings));
        }

        [Fact]
        public void ResolvePlatform_ReorderingMappingsChangesSelectedPlatform()
        {
            var game = new GameScoreTarget(
                "1",
                "Balatro",
                platforms: new[] { "PlayStation 5", "Xbox Series X|S" });
            var settings = ConfiguredSettings(
                null,
                ("PlayStation 5", "playstation-5"),
                ("Xbox Series X|S", "xbox-series-x"));

            Assert.Equal("playstation-5", MetacriticPlatform.ResolvePlatform(game, settings));
        }

        [Fact]
        public void ResolvePlatform_UnmappedEntriesAreSkipped()
        {
            var game = new GameScoreTarget(
                "1",
                "Balatro",
                platforms: new[] { "PC (Windows)", "PlayStation 5" });
            var settings = ConfiguredSettings(
                null,
                ("PC (Windows)", null),
                ("PlayStation 5", "playstation-5"));

            Assert.Equal("playstation-5", MetacriticPlatform.ResolvePlatform(game, settings));
        }

        [Fact]
        public void ResolvePlatform_ConfiguredMappingWinsOverConfiguredDefault()
        {
            var game = new GameScoreTarget("1", "Balatro", platforms: new[] { "PC (Windows)" });
            var settings = ConfiguredSettings("nintendo-switch", ("PC (Windows)", "pc"));

            Assert.Equal("pc", MetacriticPlatform.ResolvePlatform(game, settings));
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
            var settings = ConfiguredSettings(null, ("Nintendo Switch", "nintendo-switch"));

            Assert.Equal("pc", MetacriticPlatform.ResolvePlatform(game, settings));
        }

        [Fact]
        public void ResolvePlatform_InvalidOrEmptyQueryPlatformFallsBackToConfiguredMapping()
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
            var settings = ConfiguredSettings(null, ("PlayStation 5", "playstation-5"));

            Assert.Equal("playstation-5", MetacriticPlatform.ResolvePlatform(game, settings));
        }

        [Fact]
        public void ResolvePlatform_NoMappedPlatformUsesConfiguredDefaultIncludingGamesWithoutPlatform()
        {
            var settings = ConfiguredSettings("nintendo-switch");

            Assert.Equal(
                "nintendo-switch",
                MetacriticPlatform.ResolvePlatform(
                    new GameScoreTarget("1", "Game", platforms: new[] { "Unknown Platform" }),
                    settings));
            Assert.Equal(
                "nintendo-switch",
                MetacriticPlatform.ResolvePlatform(new GameScoreTarget("1", "Game"), settings));
        }

        [Fact]
        public void ResolvePlatform_NoMappingAndNoDefaultReturnsNull()
        {
            var settings = new PluginSettings();

            Assert.Null(MetacriticPlatform.ResolvePlatform(new GameScoreTarget("1", "Game"), settings));
            Assert.Null(
                MetacriticPlatform.ResolvePlatform(
                    new GameScoreTarget("1", "Game", platforms: new[] { "Unknown Platform" }),
                    settings));
        }

        [Fact]
        public void ResolvePlatform_PlatformNameMatchingIsCaseInsensitive()
        {
            var game = new GameScoreTarget("1", "Balatro", platforms: new[] { " pc " });
            var settings = ConfiguredSettings(null, ("PC", "pc"));

            Assert.Equal("pc", MetacriticPlatform.ResolvePlatform(game, settings));
        }

        [Fact]
        public void ResolvePlatform_NullGameThrows()
        {
            Assert.Throws<ArgumentNullException>(
                () => MetacriticPlatform.ResolvePlatform(null!, new PluginSettings()));
        }

        [Fact]
        public void ResolvePlatform_NullSettingsThrows()
        {
            Assert.Throws<ArgumentNullException>(
                () => MetacriticPlatform.ResolvePlatform(new GameScoreTarget("1", "Game"), null!));
        }
    }
}
