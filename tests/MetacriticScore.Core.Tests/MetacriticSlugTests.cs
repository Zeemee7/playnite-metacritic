using System.Collections.Generic;
using System.Linq;
using MetacriticScore.Core;
using Xunit;

namespace MetacriticScore.Core.Tests
{
    public class MetacriticSlugTests
    {
        [Theory]
        [InlineData("Balatro", "balatro")]
        [InlineData("Hello Neighbor", "hello-neighbor")]
        [InlineData("Baldur's Gate 3", "baldurs-gate-3")]
        [InlineData("ELDEN RING", "elden-ring")]
        [InlineData("The Legend of Zelda: Tears of the Kingdom", "the-legend-of-zelda-tears-of-the-kingdom")]
        [InlineData("Marvel's Spider-Man", "marvels-spider-man")]
        [InlineData("Ori and the Blind Forest", "ori-and-the-blind-forest")]
        [InlineData("Pokémon Scarlet", "pokemon-scarlet")]
        [InlineData("DOOM Eternal", "doom-eternal")]
        [InlineData("Sid Meier's Civilization VI", "sid-meiers-civilization-vi")]
        [InlineData("Dungeons & Dragons: Dark Alliance", "dungeons-and-dragons-dark-alliance")]
        [InlineData("Half-Life 2", "half-life-2")]
        [InlineData("The Witcher 3: Wild Hunt", "the-witcher-3-wild-hunt")]
        [InlineData("Marvel’s Guardians of the Galaxy", "marvels-guardians-of-the-galaxy")]
        public void DeriveFromTitle_MatchesKnownMetacriticSlugs(string title, string expected)
        {
            var candidates = MetacriticSlug.DeriveFromTitle(title);

            Assert.Contains(expected, candidates);
            Assert.Equal(expected, candidates[0]);
        }

        [Fact]
        public void DeriveFromTitle_ProducesAmpersandVariants()
        {
            var candidates = MetacriticSlug.DeriveFromTitle("Dungeons & Dragons: Dark Alliance");

            Assert.Equal(
                new[] { "dungeons-and-dragons-dark-alliance", "dungeons-dragons-dark-alliance" },
                candidates);
        }

        [Theory]
        [InlineData("Hello Neighbor Alpha Version", new[] { "hello-neighbor-alpha-version", "hello-neighbor" })]
        [InlineData("Quake II (Original)", new[] { "quake-ii-original", "quake-2-original", "quake-ii", "quake-2" })]
        [InlineData("The Talos Principle: Gold Edition", new[] { "the-talos-principle-gold-edition", "the-talos-principle" })]
        [InlineData("DOOM I Enhanced", new[] { "doom-i-enhanced", "doom-1-enhanced", "doom-i", "doom-1" })]
        [InlineData("Spellforce 3 Gold Edition", new[] { "spellforce-3-gold-edition", "spellforce-iii-gold-edition", "spellforce-3", "spellforce-iii" })]
        public void DeriveFromTitle_AddsEditionStrippedFallbackCandidates(string title, string[] expected)
        {
            Assert.Equal(expected, MetacriticSlug.DeriveFromTitle(title));
        }

        [Theory]
        [InlineData("Spellforce 3", new[] { "spellforce-3", "spellforce-iii" })]
        [InlineData("Quake II", new[] { "quake-ii", "quake-2" })]
        [InlineData("Final Fantasy VII", new[] { "final-fantasy-vii", "final-fantasy-7" })]
        [InlineData("Half-Life 2", new[] { "half-life-2", "half-life-ii" })]
        [InlineData("Mega Man 11", new[] { "mega-man-11", "mega-man-xi" })]
        [InlineData("Civilization XL", new[] { "civilization-xl", "civilization-40" })]
        public void DeriveFromTitle_AddsArabicRomanFallbackAfterExactSlug(string title, string[] expected)
        {
            Assert.Equal(expected, MetacriticSlug.DeriveFromTitle(title));
        }

        [Theory]
        [InlineData("Cyberpunk 2077", new[] { "cyberpunk-2077" })]
        [InlineData("FIFA 50", new[] { "fifa-50", "fifa-l" })]
        [InlineData("FIFA 51", new[] { "fifa-51" })]
        [InlineData("Game 0", new[] { "game-0" })]
        [InlineData("Game 007", new[] { "game-007" })]
        [InlineData("Game IIII", new[] { "game-iiii" })]
        [InlineData("Game Mix", new[] { "game-mix" })]
        public void DeriveFromTitle_OnlyConvertsCanonicalNumbersInSupportedRange(string title, string[] expected)
        {
            Assert.Equal(expected, MetacriticSlug.DeriveFromTitle(title));
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("   ")]
        [InlineData("???")]
        public void DeriveFromTitle_ReturnsNoCandidatesForEmptyTitles(string? title)
        {
            Assert.Empty(MetacriticSlug.DeriveFromTitle(title));
        }

        [Theory]
        [InlineData("https://www.metacritic.com/game/balatro/", "balatro")]
        [InlineData("https://www.metacritic.com/game/balatro/?platform=pc", "balatro")]
        [InlineData("https://www.metacritic.com/game/balatro/critic-reviews/?platform=pc", "balatro")]
        [InlineData("https://www.metacritic.com/game/balatro/user-reviews/", "balatro")]
        [InlineData("https://metacritic.com/game/baldurs-gate-3/", "baldurs-gate-3")]
        [InlineData("https://www.metacritic.com/game/pc/balatro/", "balatro")]
        [InlineData("http://www.metacritic.com/game/the-witcher-3-wild-hunt/", "the-witcher-3-wild-hunt")]
        public void TryExtractSlugFromUrl_AcceptsMetacriticGameLinks(string url, string expected)
        {
            Assert.True(MetacriticSlug.TryExtractSlugFromUrl(url, out var slug));
            Assert.Equal(expected, slug);
        }

        [Theory]
        [InlineData("https://example.com/game/balatro/")]
        [InlineData("https://www.metacritic.com/movie/balatro/")]
        [InlineData("https://www.metacritic.com/search/balatro/")]
        [InlineData("https://www.metacritic.com/game/")]
        [InlineData("not a url")]
        [InlineData("")]
        [InlineData(null)]
        public void TryExtractSlugFromUrl_RejectsOtherLinks(string? url)
        {
            Assert.False(MetacriticSlug.TryExtractSlugFromUrl(url, out _));
        }

        [Fact]
        public void GetGameUrl_BuildsCanonicalMetacriticGameUrl()
        {
            Assert.Equal(
                "https://www.metacritic.com/game/baldurs-gate-3/",
                MetacriticSlug.GetGameUrl("baldurs-gate-3"));
        }

        [Fact]
        public void GetGameUrl_WithPlatform_IncludesPlatformQueryParameter()
        {
            Assert.Equal(
                "https://www.metacritic.com/game/baldurs-gate-3/?platform=pc",
                MetacriticSlug.GetGameUrl("baldurs-gate-3", "pc"));
        }

        [Theory]
        [InlineData("")]
        [InlineData("Not A Slug")]
        [InlineData("../search")]
        public void GetGameUrl_RejectsInvalidSlug(string slug)
        {
            Assert.Throws<System.ArgumentException>(() => MetacriticSlug.GetGameUrl(slug));
        }

        [Theory]
        [InlineData("PC")]
        [InlineData("Not A Platform")]
        [InlineData("../pc")]
        public void GetGameUrl_RejectsInvalidPlatform(string platform)
        {
            Assert.Throws<System.ArgumentException>(() => MetacriticSlug.GetGameUrl("balatro", platform));
        }

        [Theory]
        [InlineData("https://www.metacritic.com/game/balatro/?platform=pc", "balatro", "pc")]
        [InlineData("https://www.metacritic.com/game/balatro/critic-reviews/?platform=playstation-5", "balatro", "playstation-5")]
        [InlineData("https://www.metacritic.com/game/pc/balatro/", "balatro", "pc")]
        [InlineData("https://www.metacritic.com/game/pc/balatro/critic-reviews/", "balatro", "pc")]
        [InlineData("https://www.metacritic.com/game/balatro/", "balatro", null)]
        public void TryParseGameLink_ExtractsSlugAndPlatform(
            string url,
            string expectedSlug,
            string? expectedPlatform)
        {
            Assert.True(MetacriticSlug.TryParseGameLink(url, out var slug, out var platform));
            Assert.Equal(expectedSlug, slug);
            Assert.Equal(expectedPlatform, platform);
        }

        [Theory]
        [InlineData("https://www.metacritic.com/game/balatro/?platform=pc", "pc")]
        [InlineData("https://www.metacritic.com/game/pc/balatro/", "pc")]
        [InlineData("https://www.metacritic.com/game/xbox-one/balatro/critic-reviews/", "xbox-one")]
        public void TryExtractPlatformFromUrl_AcceptsExplicitPlatforms(string url, string expectedPlatform)
        {
            Assert.True(MetacriticSlug.TryExtractPlatformFromUrl(url, out var platform));
            Assert.Equal(expectedPlatform, platform);
        }

        [Theory]
        [InlineData("https://www.metacritic.com/game/balatro/")]
        [InlineData("https://example.com/game/pc/balatro/")]
        [InlineData("")]
        [InlineData(null)]
        public void TryExtractPlatformFromUrl_RejectsLinksWithoutExplicitPlatform(string? url)
        {
            Assert.False(MetacriticSlug.TryExtractPlatformFromUrl(url, out _));
        }

        [Fact]
        public void GetCandidates_PrioritizesLinksAndDeduplicatesTitleSlug()
        {
            var candidates = MetacriticSlug.GetCandidates(
                "Balatro",
                new List<string>
                {
                    "https://store.steampowered.com/app/2379780/Balatro/",
                    "https://www.metacritic.com/game/balatro/",
                    "https://www.metacritic.com/game/pc/balatro/"
                });

            Assert.Equal(new[] { "balatro" }, candidates);
        }

        [Fact]
        public void GetCandidates_UsesMultipleLinksThenDerivedTitle()
        {
            var candidates = MetacriticSlug.GetCandidates(
                "Test Game",
                new[] { "https://www.metacritic.com/game/override-slug/" });

            Assert.Equal(new[] { "override-slug", "test-game" }, candidates);
        }
    }
}
