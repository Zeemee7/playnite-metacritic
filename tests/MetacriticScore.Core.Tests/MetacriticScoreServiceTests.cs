using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using MetacriticScore.Core;
using Xunit;

namespace MetacriticScore.Core.Tests
{
    public class MetacriticScoreServiceTests : IDisposable
    {
        private readonly string directory;
        private readonly FakeLog log = new FakeLog();
        private readonly FakeClock clock = new FakeClock();

        public MetacriticScoreServiceTests()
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

        private ScoreCache CreateCache()
        {
            return new ScoreCache(Path.Combine(directory, "cache.json"), log);
        }

        private static PluginSettings EnabledSettings(int interval = 2, int cacheDays = 7)
        {
            return new PluginSettings
            {
                OnlineLookupEnabled = true,
                RequestIntervalSeconds = interval,
                CacheRetentionDays = cacheDays
            };
        }

        private MetacriticScoreService CreateService(FakePageClient client, IScoreCache? cache = null)
        {
            return new MetacriticScoreService(client, cache ?? CreateCache(), log, clock.Reader);
        }

        [Fact]
        public async Task LookupAsync_DisabledSetting_DoesNotCallClientOrCache()
        {
            var client = new FakePageClient().With("balatro", PageFetchResult.Found(90, 8.4));
            var service = CreateService(client);

            var result = await service.LookupAsync(
                new GameScoreTarget("1", "Balatro"),
                new PluginSettings(),
                CancellationToken.None);

            Assert.Equal(ScoreLookupOutcome.Disabled, result.Outcome);
            Assert.Empty(client.RequestedSlugs);
        }

        [Fact]
        public async Task LookupAsync_Found_StoresInCacheAndNormalizesUserScore()
        {
            var client = new FakePageClient().With("balatro", PageFetchResult.Found(90, 8.4));
            var cache = CreateCache();
            var service = CreateService(client, cache);

            var result = await service.LookupAsync(
                new GameScoreTarget("1", "Balatro"),
                EnabledSettings(),
                CancellationToken.None);

            Assert.Equal(ScoreLookupOutcome.Found, result.Outcome);
            Assert.Equal(90, result.CriticScore);
            Assert.Equal(8.4, result.UserScore);
            Assert.Equal(84, result.CommunityScore);
            Assert.Equal("balatro", result.Slug);
            Assert.Equal("https://www.metacritic.com/game/balatro/", result.MetacriticUrl);
            Assert.False(result.FromCache);
            Assert.Equal(new[] { "balatro" }, client.RequestedSlugs);
            Assert.Equal(TimeSpan.FromSeconds(2), client.RequestedIntervals[0]);
            Assert.True(cache.TryGet("balatro", clock.Now, TimeSpan.FromDays(7), out var cached));
            Assert.Equal(90, cached.CriticScore);
        }

        [Fact]
        public async Task LookupAsync_CacheHit_DoesNotCallClient()
        {
            var client = new FakePageClient().With("balatro", PageFetchResult.Found(90, 8.4));
            var cache = CreateCache();
            var service = CreateService(client, cache);
            var game = new GameScoreTarget("1", "Balatro");

            await service.LookupAsync(game, EnabledSettings(), CancellationToken.None);
            var second = await service.LookupAsync(game, EnabledSettings(), CancellationToken.None);

            Assert.Single(client.RequestedSlugs);
            Assert.True(second.FromCache);
            Assert.Equal(90, second.CriticScore);
            Assert.Equal(84, second.CommunityScore);
        }

        [Fact]
        public async Task LookupAsync_TbdScores_PropagateFlagsAndAreCached()
        {
            var client = new FakePageClient()
                .With("upcoming", PageFetchResult.Found(null, 8.1, criticScoreIsTbd: true));
            var service = CreateService(client);
            var game = new GameScoreTarget("1", "Upcoming");

            var first = await service.LookupAsync(game, EnabledSettings(), CancellationToken.None);
            var second = await service.LookupAsync(game, EnabledSettings(), CancellationToken.None);

            Assert.Equal(ScoreLookupOutcome.Found, first.Outcome);
            Assert.True(first.CriticScoreIsTbd);
            Assert.False(first.CommunityScoreIsTbd);
            Assert.Null(first.CriticScore);
            Assert.Equal(81, first.CommunityScore);
            Assert.True(second.FromCache);
            Assert.True(second.CriticScoreIsTbd);
            Assert.Equal(81, second.CommunityScore);
            Assert.Single(client.RequestedSlugs);
        }

        [Fact]
        public async Task LookupAsync_CacheExpiry_CallsClientAgain()
        {
            var client = new FakePageClient().With("balatro", PageFetchResult.Found(90, 8.4));
            var service = CreateService(client);
            var game = new GameScoreTarget("1", "Balatro");

            await service.LookupAsync(game, EnabledSettings(cacheDays: 7), CancellationToken.None);
            clock.Now += TimeSpan.FromDays(8);
            await service.LookupAsync(game, EnabledSettings(cacheDays: 7), CancellationToken.None);

            Assert.Equal(2, client.RequestedSlugs.Count);
        }

        [Fact]
        public async Task LookupAsync_NotFound_TriesAlternativeCandidatesInOrder()
        {
            var client = new FakePageClient()
                .With("dungeons-and-dragons-dark-alliance", PageFetchResult.NotFound())
                .With("dungeons-dragons-dark-alliance", PageFetchResult.Found(75, 7.2));
            var service = CreateService(client);

            var result = await service.LookupAsync(
                new GameScoreTarget("1", "Dungeons & Dragons: Dark Alliance"),
                EnabledSettings(),
                CancellationToken.None);

            Assert.Equal(ScoreLookupOutcome.Found, result.Outcome);
            Assert.Equal(72, result.CommunityScore);
            Assert.Equal(
                new[] { "dungeons-and-dragons-dark-alliance", "dungeons-dragons-dark-alliance" },
                client.RequestedSlugs);
        }

        [Fact]
        public async Task LookupAsync_TitleWithArabicNumber_FallsBackToRomanSlug()
        {
            var client = new FakePageClient()
                .With("spellforce-3", PageFetchResult.NotFound())
                .With("spellforce-iii", PageFetchResult.Found(82, 8.1));
            var service = CreateService(client);

            var result = await service.LookupAsync(
                new GameScoreTarget("1", "Spellforce 3"),
                EnabledSettings(),
                CancellationToken.None);

            Assert.Equal(ScoreLookupOutcome.Found, result.Outcome);
            Assert.Equal(82, result.CriticScore);
            Assert.Equal(81, result.CommunityScore);
            Assert.Equal("spellforce-iii", result.Slug);
            Assert.Equal(new[] { "spellforce-3", "spellforce-iii" }, client.RequestedSlugs);
        }

        [Fact]
        public async Task LookupAsync_TitleWithRomanNumber_FallsBackToArabicSlug()
        {
            var client = new FakePageClient()
                .With("quake-ii", PageFetchResult.NotFound())
                .With("quake-2", PageFetchResult.Found(79, 7.8));
            var service = CreateService(client);

            var result = await service.LookupAsync(
                new GameScoreTarget("1", "Quake II"),
                EnabledSettings(),
                CancellationToken.None);

            Assert.Equal(ScoreLookupOutcome.Found, result.Outcome);
            Assert.Equal(79, result.CriticScore);
            Assert.Equal(78, result.CommunityScore);
            Assert.Equal("quake-2", result.Slug);
            Assert.Equal(new[] { "quake-ii", "quake-2" }, client.RequestedSlugs);
        }

        [Fact]
        public async Task LookupAsync_EditionTitle_FallsBackToBaseGameSlug()
        {
            var client = new FakePageClient()
                .With("hello-neighbor-alpha-version", PageFetchResult.NotFound())
                .With("hello-neighbor", PageFetchResult.Found(38, 5.5));
            var service = CreateService(client);

            var result = await service.LookupAsync(
                new GameScoreTarget("1", "Hello Neighbor Alpha Version"),
                EnabledSettings(),
                CancellationToken.None);

            Assert.Equal(ScoreLookupOutcome.Found, result.Outcome);
            Assert.Equal(38, result.CriticScore);
            Assert.Equal(55, result.CommunityScore);
            Assert.Equal(new[] { "hello-neighbor-alpha-version", "hello-neighbor" }, client.RequestedSlugs);
        }

        [Fact]
        public async Task LookupAsync_AllCandidatesNotFound_ReturnsNotFoundWithoutCachingNegativeResult()
        {
            var client = new FakePageClient();
            var cache = CreateCache();
            var service = CreateService(client, cache);
            var game = new GameScoreTarget("1", "Hello Neighbor");

            var first = await service.LookupAsync(game, EnabledSettings(), CancellationToken.None);
            Assert.Equal(ScoreLookupOutcome.NotFound, first.Outcome);
            Assert.Equal(new[] { "hello-neighbor" }, client.RequestedSlugs);
            Assert.False(cache.TryGet("hello-neighbor", clock.Now, TimeSpan.FromDays(7), out _));

            client.With("hello-neighbor", PageFetchResult.Found(38, 5.5));
            var second = await service.LookupAsync(game, EnabledSettings(), CancellationToken.None);

            Assert.Equal(ScoreLookupOutcome.Found, second.Outcome);
            Assert.Equal(38, second.CriticScore);
            Assert.Equal(55, second.CommunityScore);
            Assert.Equal(new[] { "hello-neighbor", "hello-neighbor" }, client.RequestedSlugs);
        }

        [Fact]
        public async Task LookupAsync_LegacyNegativeCacheEntry_IsIgnoredAndPageIsFetched()
        {
            var ticks = clock.Now.UtcTicks;
            File.WriteAllText(
                Path.Combine(directory, "cache.json"),
                "{\"entries\":[{\"slug\":\"hello-neighbor\",\"found\":false,\"criticScore\":null,\"userScore\":null,\"retrievedAtUtcTicks\":" +
                ticks +
                "}]}");
            var client = new FakePageClient().With("hello-neighbor", PageFetchResult.Found(38, 5.5));
            var service = CreateService(client);

            var result = await service.LookupAsync(
                new GameScoreTarget("1", "Hello Neighbor"),
                EnabledSettings(),
                CancellationToken.None);

            Assert.Equal(ScoreLookupOutcome.Found, result.Outcome);
            Assert.Equal(38, result.CriticScore);
            Assert.Equal(55, result.CommunityScore);
            Assert.Equal(new[] { "hello-neighbor" }, client.RequestedSlugs);
        }

        [Fact]
        public async Task LookupAsync_PrefersMetacriticLinkFromGame()
        {
            var client = new FakePageClient().With("actual-slug", PageFetchResult.Found(80, 8.0));
            var service = CreateService(client);

            var result = await service.LookupAsync(
                new GameScoreTarget("1", "Completely Different Name", new[] { "https://www.metacritic.com/game/actual-slug/" }),
                EnabledSettings(),
                CancellationToken.None);

            Assert.Equal(ScoreLookupOutcome.Found, result.Outcome);
            Assert.Equal(new[] { "actual-slug" }, client.RequestedSlugs);
        }

        [Fact]
        public async Task LookupAsync_BlockedByRobots_StopsWithoutTryingOtherCandidates()
        {
            var client = new FakePageClient()
                .With("dungeons-and-dragons-dark-alliance", PageFetchResult.DisallowedByRobots("/game/dungeons-and-dragons-dark-alliance/"));
            var service = CreateService(client);

            var result = await service.LookupAsync(
                new GameScoreTarget("1", "Dungeons & Dragons: Dark Alliance"),
                EnabledSettings(),
                CancellationToken.None);

            Assert.Equal(ScoreLookupOutcome.Blocked, result.Outcome);
            Assert.Single(client.RequestedSlugs);
        }

        [Fact]
        public async Task LookupAsync_AccessBlocked_ReturnsBlockedWithoutCaching()
        {
            var client = new FakePageClient().With("balatro", PageFetchResult.AccessBlocked("HTTP 429"));
            var cache = CreateCache();
            var service = CreateService(client, cache);

            var result = await service.LookupAsync(
                new GameScoreTarget("1", "Balatro"),
                EnabledSettings(),
                CancellationToken.None);

            Assert.Equal(ScoreLookupOutcome.Blocked, result.Outcome);
            Assert.Equal("HTTP 429", result.Message);
            Assert.False(cache.TryGet("balatro", clock.Now, TimeSpan.FromDays(7), out _));
        }

        [Fact]
        public async Task LookupAsync_Error_ReturnsErrorWithoutTryingOtherCandidates()
        {
            var client = new FakePageClient()
                .With("dungeons-and-dragons-dark-alliance", PageFetchResult.Error("network error"));
            var service = CreateService(client);

            var result = await service.LookupAsync(
                new GameScoreTarget("1", "Dungeons & Dragons: Dark Alliance"),
                EnabledSettings(),
                CancellationToken.None);

            Assert.Equal(ScoreLookupOutcome.Error, result.Outcome);
            Assert.Equal("network error", result.Message);
            Assert.Single(client.RequestedSlugs);
        }

        [Fact]
        public async Task LookupAsync_EmptyTitle_ReturnsNotFoundWithoutRequests()
        {
            var client = new FakePageClient();
            var service = CreateService(client);

            var result = await service.LookupAsync(
                new GameScoreTarget("1", "???"),
                EnabledSettings(),
                CancellationToken.None);

            Assert.Equal(ScoreLookupOutcome.NotFound, result.Outcome);
            Assert.Empty(client.RequestedSlugs);
        }

        [Theory]
        [InlineData(10.0, 100)]
        [InlineData(8.4, 84)]
        [InlineData(8.45, 85)]
        [InlineData(0.0, 0)]
        [InlineData(-1.0, 0)]
        [InlineData(11.0, 100)]
        [InlineData(null, null)]
        public void NormalizeUserScore_UsesPlayniteScaleAndClamps(double? userScore, int? expected)
        {
            Assert.Equal(expected, ScoreLookupResult.NormalizeUserScore(userScore));
        }
    }
}
