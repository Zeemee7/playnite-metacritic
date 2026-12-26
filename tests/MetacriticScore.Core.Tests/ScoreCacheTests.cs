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
            cache.Store("balatro", 90, 8.4, now);

            var reloaded = new ScoreCache(cachePath, log);

            Assert.True(reloaded.TryGet("BALATRO", now.AddDays(1), TimeSpan.FromDays(7), out var result));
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

            Assert.False(cache.TryGet("hello-neighbor", now.AddDays(1), TimeSpan.FromDays(7), out _));

            cache.Store("hello-neighbor", 38, 5.5, now);

            var reloaded = new ScoreCache(cachePath, log);
            Assert.True(reloaded.TryGet("hello-neighbor", now.AddDays(1), TimeSpan.FromDays(7), out var result));
            Assert.Equal(38, result.CriticScore);
            Assert.Equal(5.5, result.UserScore);
        }

        [Fact]
        public void StoreAndReload_PreservesTbdFlags()
        {
            var log = new FakeLog();
            var now = new DateTimeOffset(2026, 12, 25, 12, 0, 0, TimeSpan.Zero);
            var cache = new ScoreCache(cachePath, log);
            cache.Store("balatro", null, 8.1, now, criticScoreIsTbd: true);

            var reloaded = new ScoreCache(cachePath, log);

            Assert.True(reloaded.TryGet("balatro", now.AddDays(1), TimeSpan.FromDays(7), out var result));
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
            cache.Store("balatro", 90, 8.4, now);

            Assert.False(cache.TryGet("balatro", now.AddDays(8), TimeSpan.FromDays(7), out _));
            Assert.False(cache.TryGet("balatro", now.AddSeconds(-1), TimeSpan.FromDays(7), out _));
        }

        [Fact]
        public void CorruptCacheFile_IsIgnoredWithWarning()
        {
            File.WriteAllText(cachePath, "{not valid json");
            var log = new FakeLog();
            var cache = new ScoreCache(cachePath, log);

            Assert.False(cache.TryGet("balatro", DateTimeOffset.UtcNow, TimeSpan.FromDays(7), out _));
            Assert.NotEmpty(log.WarnMessages);
        }

        [Fact]
        public async Task Store_OnlyPersistsAggregateScoresNotHtml()
        {
            var log = new FakeLog();
            var cache = new ScoreCache(cachePath, log);
            var now = DateTimeOffset.UtcNow;
            cache.Store("balatro", 90, 8.4, now);

            var content = await File.ReadAllTextAsync(cachePath);

            Assert.Contains("criticScore", content);
            Assert.DoesNotContain("<html", content, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("review", content, StringComparison.OrdinalIgnoreCase);
        }
    }
}
