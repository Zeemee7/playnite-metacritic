using System;
using System.IO;
using System.Threading.Tasks;
using MetacriticScore.Core;
using Xunit;

namespace MetacriticScore.Core.Tests
{
    public class ScoreCacheTests : IDisposable
    {
        private readonly string directory;
        private readonly string cachePath;

        public ScoreCacheTests()
        {
            directory = Path.Combine(Path.GetTempPath(), "metacritic-score-tests", Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            cachePath = Path.Combine(directory, "score-cache.json");
        }

        public void Dispose()
        {
            if (Directory.Exists(directory))
            {
                Directory.Delete(directory, true);
            }
        }

        [Fact]
        public void StoreAndReload_ReturnsCachedFoundResult()
        {
            var log = new FakeLog();
            var now = new DateTimeOffset(2026, 12, 25, 12, 0, 0, TimeSpan.Zero);
            var cache = new ScoreCache(cachePath, log);
            cache.Store("balatro", null, 90, 8.4, now);

            var reloaded = new ScoreCache(cachePath, log);

            Assert.True(reloaded.TryGet("BALATRO", null, now.AddDays(1), TimeSpan.FromDays(7), out var result));
            Assert.Equal(ScoreLookupOutcome.Found, result.Outcome);
            Assert.Equal(90, result.CriticScore);
            Assert.Equal(8.4, result.UserScore);
            Assert.Equal(84, result.CommunityScore);
            Assert.True(result.FromCache);
            Assert.Equal("balatro", result.Slug);
        }

        [Fact]
        public void LegacyNegativeEntries_AreIgnoredWhenLoading()
        {
            var now = new DateTimeOffset(2026, 12, 25, 12, 0, 0, TimeSpan.Zero);
            var ticks = now.UtcTicks;
            File.WriteAllText(
                cachePath,
                "{\"entries\":[{\"slug\":\"hello-neighbor\",\"found\":false,\"criticScore\":null,\"userScore\":null,\"retrievedAtUtcTicks\":" +
                ticks +
                "}]}");
            var log = new FakeLog();
            var cache = new ScoreCache(cachePath, log);

            Assert.False(cache.TryGet("hello-neighbor", null, now.AddDays(1), TimeSpan.FromDays(7), out _));

            cache.Store("hello-neighbor", null, 38, 5.5, now);

            var reloaded = new ScoreCache(cachePath, log);
            Assert.True(reloaded.TryGet("hello-neighbor", null, now.AddDays(1), TimeSpan.FromDays(7), out var result));
            Assert.Equal(38, result.CriticScore);
            Assert.Equal(5.5, result.UserScore);
        }

        [Fact]
        public void StoreAndReload_PreservesTbdFlags()
        {
            var log = new FakeLog();
            var now = new DateTimeOffset(2026, 12, 25, 12, 0, 0, TimeSpan.Zero);
            var cache = new ScoreCache(cachePath, log);
            cache.Store("balatro", null, null, 8.1, now, criticScoreIsTbd: true);

            var reloaded = new ScoreCache(cachePath, log);

            Assert.True(reloaded.TryGet("balatro", null, now.AddDays(1), TimeSpan.FromDays(7), out var result));
            Assert.True(result.CriticScoreIsTbd);
            Assert.False(result.UserScoreIsTbd);
            Assert.Null(result.CriticScore);
            Assert.Equal(8.1, result.UserScore);
        }

        [Fact]
        public void TryGet_ExpiresEntriesAfterMaxAge()
        {
            var log = new FakeLog();
            var now = new DateTimeOffset(2026, 12, 25, 12, 0, 0, TimeSpan.Zero);
            var cache = new ScoreCache(cachePath, log);
            cache.Store("balatro", null, 90, 8.4, now);

            Assert.False(cache.TryGet("balatro", null, now.AddDays(8), TimeSpan.FromDays(7), out _));
            Assert.False(cache.TryGet("balatro", null, now.AddSeconds(-1), TimeSpan.FromDays(7), out _));
        }

        [Fact]
        public void CorruptCacheFile_IsIgnoredWithWarning()
        {
            File.WriteAllText(cachePath, "{not valid json");
            var log = new FakeLog();
            var cache = new ScoreCache(cachePath, log);

            Assert.False(cache.TryGet("balatro", null, DateTimeOffset.UtcNow, TimeSpan.FromDays(7), out _));
            Assert.NotEmpty(log.WarnMessages);
        }

        [Fact]
        public async Task Store_OnlyPersistsAggregateScoresNotHtml()
        {
            var log = new FakeLog();
            var cache = new ScoreCache(cachePath, log);
            var now = DateTimeOffset.UtcNow;
            cache.Store("balatro", null, 90, 8.4, now);

            var content = await File.ReadAllTextAsync(cachePath);

            Assert.Contains("criticScore", content);
            Assert.DoesNotContain("<html", content, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("review", content, StringComparison.OrdinalIgnoreCase);
        }

        [Fact]
        public void StoreAndReload_SeparatesEntriesBySlugAndPlatform()
        {
            var log = new FakeLog();
            var now = new DateTimeOffset(2026, 12, 25, 12, 0, 0, TimeSpan.Zero);
            var cache = new ScoreCache(cachePath, log);
            cache.Store("balatro", "pc", 90, 8.4, now);
            cache.Store("balatro", "playstation-5", 80, 7.5, now);
            cache.Store("balatro", null, 70, 6.0, now);

            var reloaded = new ScoreCache(cachePath, log);

            Assert.True(reloaded.TryGet("balatro", "pc", now.AddDays(1), TimeSpan.FromDays(7), out var pc));
            Assert.Equal("pc", pc.Platform);
            Assert.Equal(84, pc.CommunityScore);
            Assert.Equal("https://www.metacritic.com/game/balatro/?platform=pc", pc.MetacriticUrl);

            Assert.True(
                reloaded.TryGet("balatro", "playstation-5", now.AddDays(1), TimeSpan.FromDays(7), out var ps5));
            Assert.Equal("playstation-5", ps5.Platform);
            Assert.Equal(75, ps5.CommunityScore);
            Assert.Equal(
                "https://www.metacritic.com/game/balatro/?platform=playstation-5",
                ps5.MetacriticUrl);

            Assert.True(reloaded.TryGet("balatro", null, now.AddDays(1), TimeSpan.FromDays(7), out var platformless));
            Assert.Null(platformless.Platform);
            Assert.Equal(60, platformless.CommunityScore);
            Assert.Equal("https://www.metacritic.com/game/balatro/", platformless.MetacriticUrl);

            Assert.False(
                reloaded.TryGet("balatro", "xbox-series-x", now.AddDays(1), TimeSpan.FromDays(7), out _));
        }

        [Fact]
        public void LegacyPlatformlessEntries_OnlyApplyToPlatformlessLookups()
        {
            var now = new DateTimeOffset(2026, 12, 25, 12, 0, 0, TimeSpan.Zero);
            File.WriteAllText(
                cachePath,
                "{\"entries\":[{\"slug\":\"balatro\",\"found\":true,\"criticScore\":90,\"userScore\":8.4," +
                "\"retrievedAtUtcTicks\":" +
                now.UtcTicks +
                "}]}");
            var log = new FakeLog();
            var cache = new ScoreCache(cachePath, log);

            Assert.True(cache.TryGet("balatro", null, now.AddDays(1), TimeSpan.FromDays(7), out var platformless));
            Assert.Equal(90, platformless.CriticScore);
            Assert.Null(platformless.Platform);
            Assert.False(cache.TryGet("balatro", "pc", now.AddDays(1), TimeSpan.FromDays(7), out _));

            cache.Store("balatro", "pc", 80, 7.5, now);
            var reloaded = new ScoreCache(cachePath, log);

            Assert.True(reloaded.TryGet("balatro", null, now.AddDays(1), TimeSpan.FromDays(7), out var oldEntry));
            Assert.Equal(90, oldEntry.CriticScore);
            Assert.True(reloaded.TryGet("balatro", "pc", now.AddDays(1), TimeSpan.FromDays(7), out var pcEntry));
            Assert.Equal(80, pcEntry.CriticScore);
        }

        [Fact]
        public void Store_NormalizesPlatformKeyCase()
        {
            var now = new DateTimeOffset(2026, 12, 25, 12, 0, 0, TimeSpan.Zero);
            var cache = new ScoreCache(cachePath, new FakeLog());
            cache.Store("balatro", "PC", 90, 8.4, now);

            Assert.True(cache.TryGet("balatro", "pc", now.AddDays(1), TimeSpan.FromDays(7), out var result));
            Assert.Equal("pc", result.Platform);
            Assert.Equal("https://www.metacritic.com/game/balatro/?platform=pc", result.MetacriticUrl);
        }
    }
}
