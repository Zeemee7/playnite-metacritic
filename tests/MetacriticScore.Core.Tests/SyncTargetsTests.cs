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
    }
}
