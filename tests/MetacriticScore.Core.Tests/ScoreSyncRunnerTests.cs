using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using MetacriticScore.Core;
using Xunit;

namespace MetacriticScore.Core.Tests
{
    public class ScoreSyncRunnerTests : IDisposable
    {
        private readonly string directory;
        private readonly FakeLog log = new FakeLog();
        private readonly FakeClock clock = new FakeClock();

        public ScoreSyncRunnerTests()
        {
            directory = Path.Combine(Path.GetTempPath(), "metacritic-score-tests", Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
        }

        public void Dispose()
        {
            if (Directory.Exists(directory))
            {
                Directory.Delete(directory, true);
            }
        }

        private static PluginSettings EnabledSettings()
        {
            var settings = new PluginSettings
            {
                OnlineLookupEnabled = true,
                RequestIntervalSeconds = 2,
                CacheRetentionDays = 7
            };
            settings.PlatformMappings.Add(
                new PlatformMapping { PlaynitePlatform = "PC (Windows)", MetacriticPlatform = "pc" });
            settings.PlatformMappings.Add(
                new PlatformMapping { PlaynitePlatform = "Xbox Series X|S", MetacriticPlatform = "xbox-series-x" });
            return settings;
        }

        private static string CreatePage(
            int? metascore,
            double? userScore,
            bool criticScoreIsTbd = false,
            bool userScoreIsTbd = false)
        {
            var jsonLd = metascore.HasValue
                ? "<script type=\"application/ld+json\">{\"@type\":\"VideoGame\",\"aggregateRating\":{\"name\":\"Metascore\",\"ratingValue\":" +
                  metascore.Value +
                  "}}</script>"
                : string.Empty;
            var metaBlock = criticScoreIsTbd
                ? "<div data-testid=\"product-score\"><div data-testid=\"global-score-header\">Metascore</div>" +
                  "<span data-testid=\"global-score-tbd\">tbd</span></div>"
                : metascore.HasValue
                    ? "<div data-testid=\"product-score\"><div data-testid=\"global-score-header\">Metascore</div>" +
                      "<span data-testid=\"global-score-value\">" + metascore.Value + "</span></div>"
                    : string.Empty;
            var userBlock = userScoreIsTbd
                ? "<div data-testid=\"product-score\"><div data-testid=\"global-score-header\">User score</div>" +
                  "<span data-testid=\"global-score-tbd\">tbd</span></div>"
                : userScore.HasValue
                    ? "<div data-testid=\"product-score\"><div data-testid=\"global-score-header\">User score</div>" +
                      "<span data-testid=\"global-score-value\">" + userScore.Value.ToString(System.Globalization.CultureInfo.InvariantCulture) + "</span></div>"
                    : string.Empty;
            return "<html><head>" + jsonLd + "</head><body>" + metaBlock + userBlock + "</body></html>";
        }

        private sealed class TestEnvironment
        {
            public FakeHttpMessageHandler Handler { get; init; } = null!;
            public ScoreCache Cache { get; init; } = null!;
            public MetacriticClient Client { get; init; } = null!;
            public MetacriticScoreService Service { get; init; } = null!;
        }

        private TestEnvironment CreateEnvironment(
            Dictionary<string, HttpResponseMessage> pageResponses,
            string? robotsContent = null)
        {
            var robots = robotsContent ?? TestData.LoadFixture("robots.txt");
            var handler = new FakeHttpMessageHandler(request =>
            {
                if (request.RequestUri!.AbsolutePath == "/robots.txt")
                {
                    return HttpResponses.Html(robots);
                }

                var slug = request.RequestUri.AbsolutePath.Trim('/').Split('/').Last();
                string? platform = null;
                if (MetacriticSlug.TryParseGameLink(request.RequestUri.AbsoluteUri, out var parsedSlug, out var parsedPlatform))
                {
                    slug = parsedSlug;
                    platform = parsedPlatform;
                }

                var key = platform == null ? slug : slug + "|" + platform;
                if (pageResponses.TryGetValue(key, out var response))
                {
                    return response;
                }

                if (pageResponses.TryGetValue(slug, out response))
                {
                    return response;
                }

                return HttpResponses.Status(HttpStatusCode.NotFound);
            });
            var client = new MetacriticClient(new HttpClient(handler), log, clock.Reader, clock.Delay);
            var cache = new ScoreCache(Path.Combine(directory, "score-cache.json"), log);
            var service = new MetacriticScoreService(client, cache, log, clock.Reader);
            return new TestEnvironment { Handler = handler, Cache = cache, Client = client, Service = service };
        }

        private ScoreSyncRunner CreateRunner(
            MetacriticScoreService service,
            IGameScoreWriter writer,
            ISyncProgress progress,
            INotificationSink notifications)
        {
            return new ScoreSyncRunner(service, writer, progress, notifications, log);
        }

        [Fact]
        public async Task RunAsync_SynchronizesGames_UpdatesProgressAndCache()
        {
            var pages = new Dictionary<string, HttpResponseMessage>
            {
                ["balatro"] = HttpResponses.Html(TestData.LoadFixture("game-page.html")),
                ["baldurs-gate-3"] = HttpResponses.Html(CreatePage(96, 8.9))
            };
            var env = CreateEnvironment(pages);
            var writer = new InMemoryScoreWriter();
            var progress = new RecordingProgress();
            var notifications = new FakeNotificationSink();
            var runner = CreateRunner(env.Service, writer, progress, notifications);
            var games = new List<GameScoreTarget>
            {
                new GameScoreTarget("id-1", "Balatro"),
                new GameScoreTarget("id-2", "Baldur's Gate 3"),
                new GameScoreTarget("id-3", "Missing Game")
            };

            var summary = await runner.RunAsync(games, EnabledSettings(), CancellationToken.None);

            Assert.Equal(3, summary.Total);
            Assert.Equal(3, summary.Processed);
            Assert.Equal(2, summary.Fetched);
            Assert.Equal(2, summary.Updated);
            Assert.Equal(1, summary.NotFound);
            Assert.False(summary.Stopped);
            Assert.Equal((90, 84), (writer.Scores["id-1"].Critic, writer.Scores["id-1"].Community));
            Assert.Equal((96, 89), (writer.Scores["id-2"].Critic, writer.Scores["id-2"].Community));
            Assert.False(writer.Scores.ContainsKey("id-3"));
            Assert.Equal("https://www.metacritic.com/game/balatro/", writer.Links["id-1"]);
            Assert.Equal("https://www.metacritic.com/game/baldurs-gate-3/", writer.Links["id-2"]);
            Assert.False(writer.Links.ContainsKey("id-3"));
            Assert.Equal(new[] { 3 }, progress.StartedTotals);
            Assert.Equal(new[] { (1, 3), (2, 3), (3, 3) }, progress.Reports);
            Assert.Equal(
                new[]
                {
                    "Fetched 1/3 scores from Metacritic",
                    "Fetched 2/3 scores from Metacritic",
                    "Fetched 3/3 scores from Metacritic"
                },
                progress.Messages);
            Assert.Equal(1, progress.StopCount);
            Assert.Equal(3, env.Handler.PageRequests.Count());
            var notification = notifications.Active[ScoreSyncRunner.SyncNotificationId];
            Assert.Equal(NotificationSeverity.Info, notification.Severity);
            Assert.Contains("fetched 2 of 3 scores", notification.Message);
            Assert.Contains("2 updated", notification.Message);
            Assert.Contains("1 not found", notification.Message);
            Assert.Contains("Not found on Metacritic: Missing Game", notification.Message);
            Assert.Contains(ScoreMessages.NotFoundResolutionHint, notification.Message);
            Assert.Equal(new[] { "Missing Game" }, summary.NotFoundGames);
            Assert.Equal(3, clock.Delays.Count);
            Assert.All(clock.Delays, delay => Assert.Equal(TimeSpan.FromSeconds(2), delay));

            var secondSummary = await runner.RunAsync(games, EnabledSettings(), CancellationToken.None);

            Assert.Equal(3, secondSummary.Processed);
            Assert.Equal(2, secondSummary.Fetched);
            Assert.Equal(0, secondSummary.Updated);
            Assert.Equal(1, secondSummary.NotFound);
            Assert.Equal("https://www.metacritic.com/game/balatro/", writer.Links["id-1"]);
            // Successful lookups come from the cache; the "not found" game is checked again.
            Assert.Equal(4, env.Handler.PageRequests.Count());
            Assert.Equal(5, env.Handler.Requests.Count);
            Assert.Single(env.Handler.Requests, r => r.Uri.AbsolutePath == "/robots.txt");
            Assert.Equal(4, clock.Delays.Count);
        }

        [Fact]
        public async Task MissingScoresScope_FetchesScoresNotFetchedFromMetacritic()
        {
            var pages = new Dictionary<string, HttpResponseMessage>
            {
                ["balatro"] = HttpResponses.Html(TestData.LoadFixture("game-page.html")),
                ["other-source"] = HttpResponses.Html(CreatePage(77, 7.7))
            };
            var env = CreateEnvironment(pages);
            var writer = new InMemoryScoreWriter();
            writer.Scores["id-1"] = (90, 84);
            writer.Links["id-1"] = "https://www.metacritic.com/game/balatro/";
            var progress = new RecordingProgress();
            var notifications = new FakeNotificationSink();
            var runner = CreateRunner(env.Service, writer, progress, notifications);
            var games = new List<GameScoreTarget>
            {
                new GameScoreTarget(
                    "id-1",
                    "Balatro",
                    new[] { "https://www.metacritic.com/game/balatro/" },
                    criticScore: 90,
                    communityScore: 84),
                new GameScoreTarget("id-2", "Other Source", criticScore: 40, communityScore: 50)
            };

            var targets = SyncTargets.WithMissingScores(games);
            var summary = await runner.RunAsync(targets, EnabledSettings(), CancellationToken.None);

            Assert.Equal(new[] { "id-2" }, targets.Select(game => game.Id).ToArray());
            Assert.Equal(1, summary.Total);
            Assert.Equal(1, summary.Fetched);
            Assert.Equal(1, summary.Updated);
            Assert.Equal((90, 84), writer.Scores["id-1"]);
            Assert.Equal((77, 77), writer.Scores["id-2"]);
            Assert.Equal("https://www.metacritic.com/game/other-source/", writer.Links["id-2"]);
            Assert.Equal(
                new[] { "/game/other-source/" },
                env.Handler.PageRequests.Select(r => r.Uri.AbsolutePath).ToArray());
        }

        [Fact]
        public async Task RunAsync_AccessBlocked_StopsAndSurfacesErrorNotification()
        {
            var pages = new Dictionary<string, HttpResponseMessage>
            {
                ["balatro"] = HttpResponses.Html(TestData.LoadFixture("game-page.html")),
                ["blocked-game"] = HttpResponses.Status((HttpStatusCode)429),
                ["third-game"] = HttpResponses.Html(CreatePage(70, 6.0))
            };
            var env = CreateEnvironment(pages);
            var writer = new InMemoryScoreWriter();
            writer.Scores["id-2"] = (88, 77);
            var progress = new RecordingProgress();
            var notifications = new FakeNotificationSink();
            var runner = CreateRunner(env.Service, writer, progress, notifications);
            var games = new List<GameScoreTarget>
            {
                new GameScoreTarget("id-1", "Balatro"),
                new GameScoreTarget("id-2", "Blocked Game", criticScore: 88, communityScore: 77),
                new GameScoreTarget("id-3", "Third Game")
            };

            var summary = await runner.RunAsync(games, EnabledSettings(), CancellationToken.None);

            Assert.True(summary.Stopped);
            Assert.Equal(2, summary.Processed);
            Assert.Equal(1, summary.Fetched);
            Assert.Equal(1, summary.Updated);
            Assert.Contains("429", summary.ErrorMessage);
            Assert.Equal(new[] { (1, 3), (2, 3) }, progress.Reports);
            Assert.Equal(1, progress.StopCount);
            Assert.Equal(2, env.Handler.PageRequests.Count());
            Assert.DoesNotContain(env.Handler.PageRequests, r => r.Uri.AbsolutePath.Contains("third-game"));
            Assert.Equal((88, 77), writer.Scores["id-2"]);
            Assert.False(writer.Links.ContainsKey("id-2"));
            Assert.False(writer.Scores.ContainsKey("id-3"));
            var notification = notifications.Active[ScoreSyncRunner.SyncNotificationId];
            Assert.Equal(NotificationSeverity.Error, notification.Severity);
            Assert.Contains("429", notification.Message);
            Assert.Equal(NotificationAction.None, notification.Action);
        }

        [Fact]
        public async Task RunAsync_RobotsDisallowed_StopsWithoutFetchingPages()
        {
            var env = CreateEnvironment(
                new Dictionary<string, HttpResponseMessage>(),
                "User-agent: *\nDisallow: /game/\n");
            var writer = new InMemoryScoreWriter();
            var progress = new RecordingProgress();
            var notifications = new FakeNotificationSink();
            var runner = CreateRunner(env.Service, writer, progress, notifications);
            var games = new List<GameScoreTarget> { new GameScoreTarget("id-1", "Balatro") };

            var summary = await runner.RunAsync(games, EnabledSettings(), CancellationToken.None);

            Assert.True(summary.Stopped);
            Assert.Contains("robots.txt", summary.ErrorMessage);
            Assert.Empty(env.Handler.PageRequests);
            Assert.Equal(1, progress.StopCount);
            Assert.Equal(NotificationSeverity.Error, notifications.Active[ScoreSyncRunner.SyncNotificationId].Severity);
        }

        [Fact]
        public async Task RunAsync_DisabledSettings_DoesNotStartProgressOrContactMetacritic()
        {
            var env = CreateEnvironment(new Dictionary<string, HttpResponseMessage>());
            var writer = new InMemoryScoreWriter();
            var progress = new RecordingProgress();
            var notifications = new FakeNotificationSink();
            var runner = CreateRunner(env.Service, writer, progress, notifications);
            var games = new List<GameScoreTarget> { new GameScoreTarget("id-1", "Balatro") };

            var summary = await runner.RunAsync(games, new PluginSettings(), CancellationToken.None);

            Assert.True(summary.Stopped);
            Assert.Equal(ScoreSyncRunner.DisabledMessage, summary.ErrorMessage);
            Assert.Empty(progress.StartedTotals);
            Assert.Equal(0, progress.StopCount);
            Assert.Empty(env.Handler.Requests);
            var notification = notifications.Active[ScoreSyncRunner.SyncNotificationId];
            Assert.Equal(NotificationSeverity.Error, notification.Severity);
            Assert.Equal(NotificationAction.OpenPluginSettings, notification.Action);
            Assert.Contains("disabled", notification.Message, StringComparison.OrdinalIgnoreCase);
        }

        [Fact]
        public async Task RunAsync_NoGames_ShowsInfoNotificationWithoutProgress()
        {
            var env = CreateEnvironment(new Dictionary<string, HttpResponseMessage>());
            var progress = new RecordingProgress();
            var notifications = new FakeNotificationSink();
            var runner = CreateRunner(env.Service, new InMemoryScoreWriter(), progress, notifications);

            var summary = await runner.RunAsync(Array.Empty<GameScoreTarget>(), EnabledSettings(), CancellationToken.None);

            Assert.Equal(0, summary.Total);
            Assert.False(summary.Stopped);
            Assert.Empty(progress.StartedTotals);
            Assert.Empty(env.Handler.Requests);
            var notification = notifications.Active[ScoreSyncRunner.SyncNotificationId];
            Assert.Equal(NotificationSeverity.Info, notification.Severity);
            Assert.Equal(ScoreSyncRunner.NoGamesMessage, notification.Message);
        }

        [Fact]
        public async Task RunAsync_GameWithoutUserScore_UpdatesCriticScoreOnly()
        {
            var pages = new Dictionary<string, HttpResponseMessage>
            {
                ["critic-only"] = HttpResponses.Html(CreatePage(80, null))
            };
            var env = CreateEnvironment(pages);
            var writer = new InMemoryScoreWriter();
            var progress = new RecordingProgress();
            var notifications = new FakeNotificationSink();
            var runner = CreateRunner(env.Service, writer, progress, notifications);

            var summary = await runner.RunAsync(
                new[] { new GameScoreTarget("id-1", "Critic Only") },
                EnabledSettings(),
                CancellationToken.None);

            Assert.Equal(1, summary.Fetched);
            Assert.Equal((80, (int?)null), (writer.Scores["id-1"].Critic, writer.Scores["id-1"].Community));
        }

        [Fact]
        public async Task RunAsync_TbdScores_ClearRespectiveExistingScores()
        {
            var pages = new Dictionary<string, HttpResponseMessage>
            {
                ["upcoming"] = HttpResponses.Html(TestData.LoadFixture("game-page-tbd.html")),
                ["partial"] = HttpResponses.Html(CreatePage(null, 7.5, criticScoreIsTbd: true)),
                ["critic-only"] = HttpResponses.Html(CreatePage(80, null))
            };
            var env = CreateEnvironment(pages);
            var writer = new InMemoryScoreWriter();
            writer.Scores["id-1"] = (85, 70);
            writer.Scores["id-2"] = (90, 70);
            writer.Scores["id-3"] = (null, 60);
            var progress = new RecordingProgress();
            var notifications = new FakeNotificationSink();
            var runner = CreateRunner(env.Service, writer, progress, notifications);
            var games = new List<GameScoreTarget>
            {
                new GameScoreTarget("id-1", "Upcoming", criticScore: 85, communityScore: 70),
                new GameScoreTarget("id-2", "Partial", criticScore: 90, communityScore: 70),
                new GameScoreTarget("id-3", "Critic Only", criticScore: null, communityScore: 60)
            };

            var summary = await runner.RunAsync(games, EnabledSettings(), CancellationToken.None);

            Assert.Equal(3, summary.Processed);
            Assert.Equal(2, summary.Fetched);
            Assert.Equal(3, summary.Updated);
            Assert.Equal(((int?)null, (int?)null), writer.Scores["id-1"]);
            Assert.Equal(((int?)null, (int?)75), writer.Scores["id-2"]);
            Assert.Equal(((int?)80, (int?)60), writer.Scores["id-3"]);
            Assert.Equal("https://www.metacritic.com/game/upcoming/", writer.Links["id-1"]);
            Assert.Equal("https://www.metacritic.com/game/partial/", writer.Links["id-2"]);
        }

        [Fact]
        public async Task RunAsync_EditionTitle_RetriesBaseGameSlugAndUpdatesScores()
        {
            var pages = new Dictionary<string, HttpResponseMessage>
            {
                ["hello-neighbor"] = HttpResponses.Html(TestData.LoadFixture("game-page.html"))
            };
            var env = CreateEnvironment(pages);
            var writer = new InMemoryScoreWriter();
            var progress = new RecordingProgress();
            var notifications = new FakeNotificationSink();
            var runner = CreateRunner(env.Service, writer, progress, notifications);

            var summary = await runner.RunAsync(
                new[] { new GameScoreTarget("id-1", "Hello Neighbor Alpha Version") },
                EnabledSettings(),
                CancellationToken.None);

            Assert.False(summary.Stopped);
            Assert.Equal(1, summary.Fetched);
            Assert.Equal(1, summary.Updated);
            Assert.Equal(0, summary.NotFound);
            Assert.Equal((90, 84), (writer.Scores["id-1"].Critic, writer.Scores["id-1"].Community));
            Assert.Equal("https://www.metacritic.com/game/hello-neighbor/", writer.Links["id-1"]);
            Assert.Equal(
                new[] { "/game/hello-neighbor-alpha-version/", "/game/hello-neighbor/" },
                env.Handler.PageRequests.Select(r => r.Uri.AbsolutePath).ToArray());
        }

        [Fact]
        public async Task RunAsync_FoundPageWithoutScores_StillAddsMetacriticLink()
        {
            var pages = new Dictionary<string, HttpResponseMessage>
            {
                ["balatro"] = HttpResponses.Html(TestData.LoadFixture("game-page-tbd.html"))
            };
            var env = CreateEnvironment(pages);
            var writer = new InMemoryScoreWriter();
            var progress = new RecordingProgress();
            var notifications = new FakeNotificationSink();
            var runner = CreateRunner(env.Service, writer, progress, notifications);

            var summary = await runner.RunAsync(
                new[] { new GameScoreTarget("id-1", "Balatro") },
                EnabledSettings(),
                CancellationToken.None);

            Assert.Equal(0, summary.Fetched);
            Assert.Equal(1, summary.Updated);
            Assert.Equal("https://www.metacritic.com/game/balatro/", writer.Links["id-1"]);
        }

        [Fact]
        public async Task RunAsync_FoundPageWithoutScoresOrTbd_AddsNoLinkAndKeepsExistingScores()
        {
            var pages = new Dictionary<string, HttpResponseMessage>
            {
                ["out-of-range"] = HttpResponses.Html(TestData.LoadFixture("game-page-out-of-range.html"))
            };
            var env = CreateEnvironment(pages);
            var writer = new InMemoryScoreWriter();
            writer.Scores["id-1"] = (77, 66);
            var progress = new RecordingProgress();
            var notifications = new FakeNotificationSink();
            var runner = CreateRunner(env.Service, writer, progress, notifications);

            var summary = await runner.RunAsync(
                new[] { new GameScoreTarget("id-1", "Out of Range", criticScore: 77, communityScore: 66) },
                EnabledSettings(),
                CancellationToken.None);

            Assert.Equal(0, summary.Fetched);
            Assert.Equal(0, summary.Updated);
            Assert.Equal(0, writer.UpdateCallCount);
            Assert.Equal(0, writer.LinkCallCount);
            Assert.Equal((77, 66), writer.Scores["id-1"]);
            Assert.False(writer.Links.ContainsKey("id-1"));
        }

        [Fact]
        public async Task RunAsync_TbdClearedScoreStillCountsAsMissingForLaterSync()
        {
            var pages = new Dictionary<string, HttpResponseMessage>
            {
                ["upcoming"] = HttpResponses.Html(CreatePage(null, 7.5, criticScoreIsTbd: true))
            };
            var env = CreateEnvironment(pages);
            var writer = new InMemoryScoreWriter();
            writer.Scores["id-1"] = (85, 75);
            var progress = new RecordingProgress();
            var notifications = new FakeNotificationSink();
            var runner = CreateRunner(env.Service, writer, progress, notifications);

            await runner.RunAsync(
                new[] { new GameScoreTarget("id-1", "Upcoming", criticScore: 85, communityScore: 75) },
                EnabledSettings(),
                CancellationToken.None);

            Assert.Equal(((int?)null, (int?)75), writer.Scores["id-1"]);
            var link = writer.Links["id-1"];
            var afterSync = new GameScoreTarget(
                "id-1",
                "Upcoming",
                new[] { link },
                criticScore: null,
                communityScore: 75);

            Assert.True(SyncTargets.HasMissingScore(afterSync));
            Assert.Contains(SyncTargets.WithMissingScores(new[] { afterSync }), game => game.Id == "id-1");
        }

        [Fact]
        public async Task RunAsync_NotFound_KeepsExistingScoresAndDoesNotAddLink()
        {
            var env = CreateEnvironment(new Dictionary<string, HttpResponseMessage>());
            var writer = new InMemoryScoreWriter();
            writer.Scores["id-1"] = (88, 77);
            var progress = new RecordingProgress();
            var notifications = new FakeNotificationSink();
            var runner = CreateRunner(env.Service, writer, progress, notifications);

            var summary = await runner.RunAsync(
                new[] { new GameScoreTarget("id-1", "Missing Game", criticScore: 88, communityScore: 77) },
                EnabledSettings(),
                CancellationToken.None);

            Assert.Equal(1, summary.NotFound);
            Assert.Equal(0, writer.UpdateCallCount);
            Assert.Equal(0, writer.LinkCallCount);
            Assert.Equal((88, 77), writer.Scores["id-1"]);
            Assert.False(writer.Links.ContainsKey("id-1"));
        }

        [Fact]
        public async Task RunAsync_NetworkError_KeepsExistingScoresAndStops()
        {
            var pages = new Dictionary<string, HttpResponseMessage>
            {
                ["failing-game"] = HttpResponses.Status(HttpStatusCode.InternalServerError)
            };
            var env = CreateEnvironment(pages);
            var writer = new InMemoryScoreWriter();
            writer.Scores["id-1"] = (88, 77);
            var progress = new RecordingProgress();
            var notifications = new FakeNotificationSink();
            var runner = CreateRunner(env.Service, writer, progress, notifications);

            var summary = await runner.RunAsync(
                new[] { new GameScoreTarget("id-1", "Failing Game", criticScore: 88, communityScore: 77) },
                EnabledSettings(),
                CancellationToken.None);

            Assert.True(summary.Stopped);
            Assert.Equal(0, writer.UpdateCallCount);
            Assert.Equal(0, writer.LinkCallCount);
            Assert.Equal((88, 77), writer.Scores["id-1"]);
            Assert.False(writer.Links.ContainsKey("id-1"));
        }

        [Fact]
        public async Task RunAsync_AlreadyAttachedMetacriticLink_DoesNotAddAnotherLink()
        {
            var pages = new Dictionary<string, HttpResponseMessage>
            {
                ["balatro"] = HttpResponses.Html(TestData.LoadFixture("game-page.html"))
            };
            var env = CreateEnvironment(pages);
            var writer = new InMemoryScoreWriter();
            var progress = new RecordingProgress();
            var notifications = new FakeNotificationSink();
            var runner = CreateRunner(env.Service, writer, progress, notifications);
            var game = new GameScoreTarget(
                "id-1",
                "Balatro",
                new[] { "https://www.metacritic.com/game/balatro/" });

            var summary = await runner.RunAsync(new[] { game }, EnabledSettings(), CancellationToken.None);

            Assert.Equal(1, summary.Updated);
            Assert.Equal(0, writer.LinkCallCount);
            Assert.False(writer.Links.ContainsKey("id-1"));
        }

        [Fact]
        public async Task RunAsync_ManyNotFoundGames_ListsNamesInBellNotificationWithResolutionHint()
        {
            var env = CreateEnvironment(new Dictionary<string, HttpResponseMessage>());
            var writer = new InMemoryScoreWriter();
            var progress = new RecordingProgress();
            var notifications = new FakeNotificationSink();
            var runner = CreateRunner(env.Service, writer, progress, notifications);
            var games = Enumerable.Range(1, 7)
                .Select(index => new GameScoreTarget($"id-{index}", $"Missing Game {index}"))
                .ToList();

            var summary = await runner.RunAsync(games, EnabledSettings(), CancellationToken.None);

            Assert.Equal(7, summary.NotFound);
            Assert.Equal(7, summary.NotFoundGames.Count);
            var message = notifications.Active[ScoreSyncRunner.SyncNotificationId].Message;
            Assert.Contains("Missing Game 1", message);
            Assert.Contains("Missing Game 5", message);
            Assert.Contains("and 2 more", message);
            Assert.DoesNotContain("Missing Game 6", message);
            Assert.Contains(ScoreMessages.NotFoundResolutionHint, message);
            Assert.Contains(log.InfoMessages, info => info.Contains("Missing Game 6"));
        }

        [Fact]
        public async Task RunAsync_ResolvesGameViaNumberConversionFallbackAndSavesCanonicalLink()
        {
            var pages = new Dictionary<string, HttpResponseMessage>
            {
                ["spellforce-iii"] = HttpResponses.Html(CreatePage(82, 8.1))
            };
            var env = CreateEnvironment(pages);
            var writer = new InMemoryScoreWriter();
            var progress = new RecordingProgress();
            var notifications = new FakeNotificationSink();
            var runner = CreateRunner(env.Service, writer, progress, notifications);

            var summary = await runner.RunAsync(
                new[] { new GameScoreTarget("id-1", "Spellforce 3") },
                EnabledSettings(),
                CancellationToken.None);

            Assert.Equal(1, summary.Fetched);
            Assert.Equal(1, summary.Updated);
            Assert.Equal(0, summary.NotFound);
            Assert.Equal((82, 81), (writer.Scores["id-1"].Critic, writer.Scores["id-1"].Community));
            Assert.Equal("https://www.metacritic.com/game/spellforce-iii/", writer.Links["id-1"]);
            Assert.Equal(
                new[] { "/game/spellforce-3/", "/game/spellforce-iii/" },
                env.Handler.PageRequests.Select(r => r.Uri.AbsolutePath).ToArray());
        }

        [Fact]
        public async Task RunAsync_NotFoundCanBeResolvedByAddingMetacriticLink()
        {
            var pages = new Dictionary<string, HttpResponseMessage>
            {
                ["linked-slug"] = HttpResponses.Html(CreatePage(88, 8.8))
            };
            var env = CreateEnvironment(pages);
            var writer = new InMemoryScoreWriter();
            var progress = new RecordingProgress();
            var notifications = new FakeNotificationSink();
            var runner = CreateRunner(env.Service, writer, progress, notifications);
            var unmatched = new GameScoreTarget("id-1", "Unmatched Title");

            var first = await runner.RunAsync(new[] { unmatched }, EnabledSettings(), CancellationToken.None);

            Assert.Equal(1, first.NotFound);
            var notFoundMessage = notifications.Active[ScoreSyncRunner.SyncNotificationId].Message;
            Assert.Contains("Unmatched Title", notFoundMessage);
            Assert.Contains(ScoreMessages.NotFoundResolutionHint, notFoundMessage);

            var linked = new GameScoreTarget(
                "id-1",
                "Unmatched Title",
                new[] { "https://www.metacritic.com/game/linked-slug/" });
            var second = await runner.RunAsync(new[] { linked }, EnabledSettings(), CancellationToken.None);

            Assert.Equal(0, second.NotFound);
            Assert.Equal(1, second.Fetched);
            Assert.Equal(1, second.Updated);
            Assert.Equal((88, 88), (writer.Scores["id-1"].Critic, writer.Scores["id-1"].Community));
            Assert.Equal(
                new[] { "/game/unmatched-title/", "/game/linked-slug/" },
                env.Handler.PageRequests.Select(r => r.Uri.AbsolutePath).ToArray());
        }

        [Fact]
        public async Task RunAsync_ExistingScoresUnchanged_ReportsNoUpdates()
        {
            var pages = new Dictionary<string, HttpResponseMessage>
            {
                ["balatro"] = HttpResponses.Html(TestData.LoadFixture("game-page.html"))
            };
            var env = CreateEnvironment(pages);
            var writer = new InMemoryScoreWriter();
            writer.Scores["id-1"] = (90, 84);
            writer.Links["id-1"] = "https://www.metacritic.com/game/balatro/";
            var progress = new RecordingProgress();
            var notifications = new FakeNotificationSink();
            var runner = CreateRunner(env.Service, writer, progress, notifications);

            var summary = await runner.RunAsync(
                new[] { new GameScoreTarget("id-1", "Balatro") },
                EnabledSettings(),
                CancellationToken.None);

            Assert.Equal(1, summary.Fetched);
            Assert.Equal(0, summary.Updated);
            Assert.Contains("0 updated", notifications.Active[ScoreSyncRunner.SyncNotificationId].Message);
        }

        [Fact]
        public async Task RunAsync_GameWithPlatform_FetchesPlatformPageAndSavesCanonicalPlatformLink()
        {
            var pages = new Dictionary<string, HttpResponseMessage>
            {
                ["balatro|pc"] = HttpResponses.Html(CreatePlatformPage(90, 8.4, "PC"))
            };
            var env = CreateEnvironment(pages);
            var writer = new InMemoryScoreWriter();
            var progress = new RecordingProgress();
            var notifications = new FakeNotificationSink();
            var runner = CreateRunner(env.Service, writer, progress, notifications);
            var game = new GameScoreTarget("id-1", "Balatro", platforms: new[] { "PC (Windows)" });

            var summary = await runner.RunAsync(new[] { game }, EnabledSettings(), CancellationToken.None);

            Assert.Equal(1, summary.Fetched);
            Assert.Equal(1, summary.Updated);
            Assert.Equal(0, summary.NotFound);
            Assert.Equal((90, 84), (writer.Scores["id-1"].Critic, writer.Scores["id-1"].Community));
            Assert.Equal("https://www.metacritic.com/game/balatro/?platform=pc", writer.Links["id-1"]);
            var pageRequest = Assert.Single(env.Handler.PageRequests);
            Assert.Equal("/game/balatro/", pageRequest.Uri.AbsolutePath);
            Assert.Equal("?platform=pc", pageRequest.Uri.Query);

            var secondSummary = await runner.RunAsync(new[] { game }, EnabledSettings(), CancellationToken.None);

            Assert.Equal(1, secondSummary.Fetched);
            Assert.Equal(0, secondSummary.Updated);
            Assert.Single(env.Handler.PageRequests);
        }

        [Fact]
        public async Task RunAsync_PlatformPageContentMismatch_ReportsNotFoundAndKeepsExistingScores()
        {
            var pages = new Dictionary<string, HttpResponseMessage>
            {
                ["balatro|pc"] = HttpResponses.Html(CreatePlatformPage(90, 8.4, "PlayStation 5"))
            };
            var env = CreateEnvironment(pages);
            var writer = new InMemoryScoreWriter();
            writer.Scores["id-1"] = (55, 44);
            var progress = new RecordingProgress();
            var notifications = new FakeNotificationSink();
            var runner = CreateRunner(env.Service, writer, progress, notifications);
            var game = new GameScoreTarget(
                "id-1",
                "Balatro",
                criticScore: 55,
                communityScore: 44,
                platforms: new[] { "PC (Windows)" });

            var summary = await runner.RunAsync(new[] { game }, EnabledSettings(), CancellationToken.None);

            Assert.Equal(1, summary.NotFound);
            Assert.Equal(0, summary.Fetched);
            Assert.Equal(0, summary.Updated);
            Assert.Equal(0, writer.UpdateCallCount);
            Assert.Equal(0, writer.LinkCallCount);
            Assert.Equal((55, 44), (writer.Scores["id-1"].Critic, writer.Scores["id-1"].Community));
            Assert.False(writer.Links.ContainsKey("id-1"));
            var message = notifications.Active[ScoreSyncRunner.SyncNotificationId].Message;
            Assert.Contains("1 not found", message);
            Assert.Contains("Balatro", message);
        }

        [Fact]
        public async Task MissingScoresScope_UsesGamePlatformForLookupAndCanonicalLink()
        {
            var pages = new Dictionary<string, HttpResponseMessage>
            {
                ["other-source|xbox-series-x"] =
                    HttpResponses.Html(CreatePlatformPage(77, 7.7, "Xbox Series X"))
            };
            var env = CreateEnvironment(pages);
            var writer = new InMemoryScoreWriter();
            writer.Scores["id-2"] = (40, 50);
            var progress = new RecordingProgress();
            var notifications = new FakeNotificationSink();
            var runner = CreateRunner(env.Service, writer, progress, notifications);
            var game = new GameScoreTarget(
                "id-2",
                "Other Source",
                criticScore: 40,
                communityScore: 50,
                platforms: new[] { "Xbox Series X|S" });

            var targets = SyncTargets.WithMissingScores(new[] { game });
            var summary = await runner.RunAsync(targets, EnabledSettings(), CancellationToken.None);

            Assert.Single(targets);
            Assert.Equal(1, summary.Fetched);
            Assert.Equal(1, summary.Updated);
            Assert.Equal((77, 77), (writer.Scores["id-2"].Critic, writer.Scores["id-2"].Community));
            Assert.Equal(
                "https://www.metacritic.com/game/other-source/?platform=xbox-series-x",
                writer.Links["id-2"]);
            var pageRequest = Assert.Single(env.Handler.PageRequests);
            Assert.Equal("?platform=xbox-series-x", pageRequest.Uri.Query);
        }

        [Fact]
        public async Task RunAsync_AttachedLinkWithoutPlatform_UsesPlaynitePlatformAndKeepsExistingLink()
        {
            var pages = new Dictionary<string, HttpResponseMessage>
            {
                ["balatro|pc"] = HttpResponses.Html(CreatePlatformPage(90, 8.4, "PC"))
            };
            var env = CreateEnvironment(pages);
            var writer = new InMemoryScoreWriter();
            var progress = new RecordingProgress();
            var notifications = new FakeNotificationSink();
            var runner = CreateRunner(env.Service, writer, progress, notifications);
            var game = new GameScoreTarget(
                "id-1",
                "Balatro",
                new[] { "https://www.metacritic.com/game/balatro/" },
                platforms: new[] { "PC (Windows)" });

            var summary = await runner.RunAsync(new[] { game }, EnabledSettings(), CancellationToken.None);

            Assert.Equal(1, summary.Fetched);
            Assert.Equal(1, summary.Updated);
            Assert.Equal((90, 84), (writer.Scores["id-1"].Critic, writer.Scores["id-1"].Community));
            Assert.Equal(0, writer.LinkCallCount);
            Assert.False(writer.Links.ContainsKey("id-1"));
            var pageRequest = Assert.Single(env.Handler.PageRequests);
            Assert.Equal("?platform=pc", pageRequest.Uri.Query);
        }

        private static string CreatePlatformPage(int? metascore, double? userScore, string platformTitle)
        {
            return CreatePage(metascore, userScore)
                .Replace(
                    "<body>",
                    "<body><div data-testid=\"platform-selector\"><span title=\"" +
                    platformTitle +
                    "\"></span></div>");
        }
    }
}
