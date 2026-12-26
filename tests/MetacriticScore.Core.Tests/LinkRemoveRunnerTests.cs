using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using MetacriticScore.Core;
using Xunit;

namespace MetacriticScore.Core.Tests
{
    public class LinkRemoveRunnerTests
    {
        private readonly FakeLog log = new FakeLog();

        private static GameScoreTarget Game(string id, params string[] links)
        {
            return new GameScoreTarget(id, id, links);
        }

        [Fact]
        public async Task RunAsync_RemovesMetacriticLinksFromAllSelectedGames()
        {
            var writer = new InMemoryScoreWriter();
            writer.Scores["canonical"] = (90, 84);
            writer.Scores["legacy"] = (80, 80);
            writer.Links["canonical"] = "https://www.metacritic.com/game/canonical/?platform=pc";
            writer.Links["legacy"] = "https://www.metacritic.com/game/pc/legacy/";
            writer.Links["other"] = "https://example.com/game/other/";
            var notifications = new FakeNotificationSink();
            var runner = new LinkRemoveRunner(writer, notifications, log);
            var games = new List<GameScoreTarget>
            {
                Game("canonical", "https://www.metacritic.com/game/canonical/?platform=pc"),
                Game("legacy", "https://www.metacritic.com/game/pc/legacy/"),
                Game("other", "https://example.com/game/other/"),
                Game("empty")
            };

            var summary = await runner.RunAsync(games, CancellationToken.None);

            Assert.Equal(2, summary.Total);
            Assert.Equal(2, summary.Processed);
            Assert.Equal(2, summary.Removed);
            Assert.Equal(0, summary.Failed);
            Assert.False(summary.Stopped);
            Assert.Equal(2, writer.RemoveLinkCallCount);
            Assert.Equal(new[] { "canonical", "legacy" }, writer.RemovedLinkGameIds.ToArray());
            Assert.False(writer.Links.ContainsKey("canonical"));
            Assert.False(writer.Links.ContainsKey("legacy"));
            Assert.Equal("https://example.com/game/other/", writer.Links["other"]);
            Assert.Equal((90, 84), writer.Scores["canonical"]);
            Assert.Equal((80, 80), writer.Scores["legacy"]);
            var notification = notifications.Active[LinkRemoveRunner.NotificationId];
            Assert.Equal(NotificationSeverity.Info, notification.Severity);
            Assert.Contains("2 of 2 games", notification.Message);
            Assert.Contains(log.InfoMessages, message => message.Contains("2 of 2 games"));
        }

        [Fact]
        public async Task RunAsync_NoMetacriticLinks_ShowsInfoWithoutCallingWriter()
        {
            var writer = new InMemoryScoreWriter();
            writer.Links["other"] = "https://example.com/game/other/";
            var notifications = new FakeNotificationSink();
            var runner = new LinkRemoveRunner(writer, notifications, log);
            var games = new List<GameScoreTarget>
            {
                Game("other", "https://example.com/game/other/"),
                Game("empty")
            };

            var summary = await runner.RunAsync(games, CancellationToken.None);

            Assert.Equal(0, summary.Total);
            Assert.Equal(0, writer.RemoveLinkCallCount);
            var notification = notifications.Active[LinkRemoveRunner.NotificationId];
            Assert.Equal(NotificationSeverity.Info, notification.Severity);
            Assert.Equal(LinkRemoveRunner.NoLinksMessage, notification.Message);
        }

        [Fact]
        public async Task RunAsync_Cancelled_StopsAndShowsErrorNotification()
        {
            var writer = new InMemoryScoreWriter();
            writer.Links["game"] = "https://www.metacritic.com/game/game/";
            var notifications = new FakeNotificationSink();
            var runner = new LinkRemoveRunner(writer, notifications, log);
            var games = new List<GameScoreTarget>
            {
                Game("game", "https://www.metacritic.com/game/game/")
            };
            using (var source = new CancellationTokenSource())
            {
                source.Cancel();

                var summary = await runner.RunAsync(games, source.Token);

                Assert.True(summary.Stopped);
                Assert.Equal(0, summary.Processed);
                Assert.Equal(0, writer.RemoveLinkCallCount);
                Assert.True(writer.Links.ContainsKey("game"));
                var notification = notifications.Active[LinkRemoveRunner.NotificationId];
                Assert.Equal(NotificationSeverity.Error, notification.Severity);
                Assert.Contains("cancelled", notification.Message, StringComparison.OrdinalIgnoreCase);
            }
        }

        [Fact]
        public void FormatCompletionMessage_IncludesFailureCountWhenPresent()
        {
            var summary = new LinkRemoveSummary { Total = 3, Removed = 2, Failed = 1 };

            var message = LinkRemoveRunner.FormatCompletionMessage(summary);

            Assert.Contains("2 of 3 games", message);
            Assert.Contains("1 games could not be updated", message);
        }
    }
}
