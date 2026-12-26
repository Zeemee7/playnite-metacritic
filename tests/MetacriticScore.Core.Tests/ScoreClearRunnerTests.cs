using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using MetacriticScore.Core;
using Xunit;

namespace MetacriticScore.Core.Tests
{
    public class ScoreClearRunnerTests
    {
        private readonly FakeLog log = new FakeLog();

        private static GameScoreTarget Game(
            string id,
            string? link = null,
            int? criticScore = null,
            int? communityScore = null)
        {
            return new GameScoreTarget(
                id,
                id,
                link == null ? null : new[] { link },
                criticScore,
                communityScore);
        }

        [Fact]
        public async Task RunAsync_ClearsOnlyScoresNotFetchedFromMetacritic()
        {
            var writer = new InMemoryScoreWriter();
            writer.Scores["with-link"] = (90, 84);
            writer.Scores["other-source"] = (40, 50);
            writer.Scores["critic-only"] = (70, null);
            writer.Scores["with-link-legacy"] = (80, 80);
            var notifications = new FakeNotificationSink();
            var runner = new ScoreClearRunner(writer, notifications, log);
            var games = new List<GameScoreTarget>
            {
                Game("with-link", "https://www.metacritic.com/game/with-link/", 90, 84),
                Game("other-source", criticScore: 40, communityScore: 50),
                Game("critic-only", criticScore: 70),
                Game("no-scores"),
                Game("with-link-legacy", "https://www.metacritic.com/game/pc/legacy/", 80, 80)
            };

            var summary = await runner.RunAsync(games, CancellationToken.None);

            Assert.Equal(2, summary.Total);
            Assert.Equal(2, summary.Processed);
            Assert.Equal(2, summary.Cleared);
            Assert.Equal(0, summary.Failed);
            Assert.False(summary.Stopped);
            Assert.Equal(2, writer.UpdateCallCount);
            Assert.Equal(((int?)90, (int?)84), writer.Scores["with-link"]);
            Assert.Equal(((int?)null, (int?)null), writer.Scores["other-source"]);
            Assert.Equal(((int?)null, (int?)null), writer.Scores["critic-only"]);
            Assert.Equal(((int?)80, (int?)80), writer.Scores["with-link-legacy"]);
            Assert.False(writer.Scores.ContainsKey("no-scores"));
            var notification = notifications.Active[ScoreClearRunner.NotificationId];
            Assert.Equal(NotificationSeverity.Info, notification.Severity);
            Assert.Contains("2 of 2 games", notification.Message);
            Assert.Contains("not fetched from Metacritic", notification.Message);
            Assert.Contains(log.InfoMessages, message => message.Contains("2 of 2 games"));
        }

        [Fact]
        public async Task RunAsync_NoNonMetacriticScores_ShowsInfoWithoutCallingWriter()
        {
            var writer = new InMemoryScoreWriter();
            writer.Scores["with-link"] = (90, 84);
            var notifications = new FakeNotificationSink();
            var runner = new ScoreClearRunner(writer, notifications, log);
            var games = new List<GameScoreTarget>
            {
                Game("with-link", "https://www.metacritic.com/game/with-link/", 90, 84),
                Game("no-scores")
            };

            var summary = await runner.RunAsync(games, CancellationToken.None);

            Assert.Equal(0, summary.Total);
            Assert.Equal(0, writer.UpdateCallCount);
            var notification = notifications.Active[ScoreClearRunner.NotificationId];
            Assert.Equal(NotificationSeverity.Info, notification.Severity);
            Assert.Equal(ScoreClearRunner.NoScoresMessage, notification.Message);
        }

        [Fact]
        public async Task RunAsync_Cancelled_StopsAndShowsErrorNotification()
        {
            var writer = new InMemoryScoreWriter();
            writer.Scores["other-source"] = (40, 50);
            var notifications = new FakeNotificationSink();
            var runner = new ScoreClearRunner(writer, notifications, log);
            var games = new List<GameScoreTarget> { Game("other-source", criticScore: 40, communityScore: 50) };
            using (var source = new CancellationTokenSource())
            {
                source.Cancel();

                var summary = await runner.RunAsync(games, source.Token);

                Assert.True(summary.Stopped);
                Assert.Equal(0, summary.Processed);
                Assert.Equal(((int?)40, (int?)50), writer.Scores["other-source"]);
                var notification = notifications.Active[ScoreClearRunner.NotificationId];
                Assert.Equal(NotificationSeverity.Error, notification.Severity);
                Assert.Contains("cancelled", notification.Message, StringComparison.OrdinalIgnoreCase);
            }
        }

        [Fact]
        public void FormatCompletionMessage_IncludesFailureCountWhenPresent()
        {
            var summary = new ClearSummary { Total = 3, Cleared = 2, Failed = 1 };

            var message = ScoreClearRunner.FormatCompletionMessage(summary);

            Assert.Contains("2 of 3 games", message);
            Assert.Contains("1 games could not be updated", message);
        }
    }
}
