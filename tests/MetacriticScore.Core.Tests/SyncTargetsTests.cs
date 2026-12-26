using System;
using System.Linq;
using MetacriticScore.Core;
using Xunit;

namespace MetacriticScore.Core.Tests
{
    public class SyncTargetsTests
    {
        [Theory]
        [InlineData(0, false)]
        [InlineData(1, false)]
        [InlineData(50, false)]
        [InlineData(51, true)]
        [InlineData(3222, true)]
        public void RequiresConfirmation_OnlyAboveFiftyGames(int gameCount, bool expected)
        {
            Assert.Equal(expected, SyncTargets.RequiresConfirmation(gameCount));
        }

        [Fact]
        public void RequiresConfirmation_RejectsNegativeCount()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => SyncTargets.RequiresConfirmation(-1));
        }

        [Fact]
        public void FormatConfirmationMessage_IncludesGameCount()
        {
            var message = SyncTargets.FormatConfirmationMessage(3222);

            Assert.Contains("3222", message);
            Assert.Contains("Metacritic", message);
            Assert.Contains("?", message);
        }

        [Fact]
        public void WithMissingScores_SelectsGamesWithoutMetacriticSourcedCompleteScores()
        {
            var metacriticLink = new[] { "https://www.metacritic.com/game/complete/" };
            var legacyMetacriticLink = new[] { "https://www.metacritic.com/game/pc/legacy/" };
            var games = new[]
            {
                new GameScoreTarget("complete", "Complete", metacriticLink, criticScore: 90, communityScore: 84),
                new GameScoreTarget("legacy", "Legacy", legacyMetacriticLink, criticScore: 90, communityScore: 84),
                new GameScoreTarget("other-source", "Other Source", criticScore: 90, communityScore: 84),
                new GameScoreTarget("no-critic", "No Critic", metacriticLink, criticScore: null, communityScore: 84),
                new GameScoreTarget("no-community", "No Community", metacriticLink, criticScore: 90, communityScore: null),
                new GameScoreTarget("no-scores", "No Scores")
            };

            var missing = SyncTargets.WithMissingScores(games);

            Assert.Equal(
                new[] { "other-source", "no-critic", "no-community", "no-scores" },
                missing.Select(game => game.Id).ToArray());
        }

        [Fact]
        public void HasMissingScore_CompleteScoresWithNonMetacriticLinkAreMissing()
        {
            var game = new GameScoreTarget(
                "id",
                "Game",
                new[] { "https://example.com/game" },
                criticScore: 90,
                communityScore: 84);

            Assert.True(SyncTargets.HasMissingScore(game));
        }

        [Fact]
        public void HasMissingScore_NullGameThrows()
        {
            Assert.Throws<ArgumentNullException>(() => SyncTargets.HasMissingScore(null!));
        }

        [Fact]
        public void FormatClearConfirmationMessage_IncludesGameCountAndConsequence()
        {
            var message = SyncTargets.FormatClearConfirmationMessage(42);

            Assert.Contains("42", message);
            Assert.Contains("Metacritic", message);
            Assert.Contains("?", message);
        }

        [Fact]
        public void WithNonMetacriticScores_SelectsOnlyGamesWithoutMetacriticLinkThatHaveScores()
        {
            var metacriticLink = new[] { "https://www.metacritic.com/game/complete/" };
            var games = new[]
            {
                new GameScoreTarget("metacritic", "Metacritic", metacriticLink, criticScore: 90, communityScore: 84),
                new GameScoreTarget("other-critic", "Other Critic", criticScore: 90, communityScore: null),
                new GameScoreTarget("other-community", "Other Community", criticScore: null, communityScore: 84),
                new GameScoreTarget("other-both", "Other Both", new[] { "https://example.com/game" }, criticScore: 70, communityScore: 60),
                new GameScoreTarget("empty", "Empty")
            };

            var targets = SyncTargets.WithNonMetacriticScores(games);

            Assert.Equal(
                new[] { "other-critic", "other-community", "other-both" },
                targets.Select(game => game.Id).ToArray());
        }

        [Fact]
        public void HasNonMetacriticScores_NullGameThrows()
        {
            Assert.Throws<ArgumentNullException>(() => SyncTargets.HasNonMetacriticScores(null!));
        }

        [Fact]
        public void WithMetacriticLinks_SelectsCanonicalLegacyAndSubpageLinks()
        {
            var games = new[]
            {
                new GameScoreTarget(
                    "canonical",
                    "Canonical",
                    new[] { "https://www.metacritic.com/game/canonical/?platform=pc" }),
                new GameScoreTarget(
                    "legacy",
                    "Legacy",
                    new[] { "https://www.metacritic.com/game/pc/legacy/" }),
                new GameScoreTarget(
                    "subpage",
                    "Subpage",
                    new[] { "https://www.metacritic.com/game/subpage/critic-reviews/?platform=playstation-5" }),
                new GameScoreTarget("other", "Other", new[] { "https://example.com/game/other/" }),
                new GameScoreTarget("no-links", "No Links")
            };

            var targets = SyncTargets.WithMetacriticLinks(games);

            Assert.Equal(
                new[] { "canonical", "legacy", "subpage" },
                targets.Select(game => game.Id).ToArray());
        }

        [Fact]
        public void WithMetacriticLinks_NullThrows()
        {
            Assert.Throws<ArgumentNullException>(() => SyncTargets.WithMetacriticLinks(null!));
        }

        [Fact]
        public void FormatRemoveLinksConfirmationMessage_IncludesGameCountAndConsequence()
        {
            var message = SyncTargets.FormatRemoveLinksConfirmationMessage(12);

            Assert.Contains("12", message);
            Assert.Contains("Metacritic", message);
            Assert.Contains("scores", message);
            Assert.Contains("missing Metacritic scores", message);
            Assert.Contains("?", message);
        }
    }
}
