using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Text;

namespace MetacriticScore.Core
{
    /// <summary>
    /// File-backed cache that avoids repeat lookups of successfully resolved Metacritic pages.
    /// Only aggregate scores and retrieval metadata are stored, never page content.
    /// "Not found" results are never cached so transient failures cannot stick to a game.
    /// </summary>
    public sealed class ScoreCache : IScoreCache
    {
        private readonly object syncRoot = new object();
        private readonly string filePath;
        private readonly IPluginLog log;
        private readonly Dictionary<string, CachedEntry> entries;
        private bool loaded;

        public ScoreCache(string filePath, IPluginLog log)
        {
            this.filePath = filePath ?? throw new ArgumentNullException(nameof(filePath));
            this.log = log ?? throw new ArgumentNullException(nameof(log));
            entries = new Dictionary<string, CachedEntry>(StringComparer.OrdinalIgnoreCase);
        }

        public bool TryGet(
            string slug,
            string? platform,
            DateTimeOffset now,
            TimeSpan maxAge,
            out ScoreLookupResult result)
        {
            lock (syncRoot)
            {
                EnsureLoaded();
                if (!entries.TryGetValue(BuildKey(slug, NormalizePlatform(platform)), out var entry))
                {
                    result = null!;
                    return false;
                }

                var age = now - new DateTimeOffset(entry.RetrievedAtUtcTicks, TimeSpan.Zero);
                if (!entry.Found || age < TimeSpan.Zero || age > maxAge)
                {
                    result = null!;
                    return false;
                }

                result = ScoreLookupResult.Found(
                    entry.CriticScore,
                    entry.UserScore,
                    entry.Slug ?? slug,
                    true,
                    entry.CriticScoreIsTbd,
                    entry.UserScoreIsTbd,
                    entry.Platform);
                return true;
            }
        }

        public void Store(
            string slug,
            string? platform,
            int? criticScore,
            double? userScore,
            DateTimeOffset now,
            bool criticScoreIsTbd = false,
            bool userScoreIsTbd = false)
        {
            lock (syncRoot)
            {
                EnsureLoaded();
                var normalizedPlatform = NormalizePlatform(platform);
                entries[BuildKey(slug, normalizedPlatform)] = new CachedEntry
                {
                    Slug = slug,
                    Platform = normalizedPlatform,
                    Found = true,
                    CriticScore = criticScore,
                    UserScore = userScore,
                    CriticScoreIsTbd = criticScoreIsTbd,
                    UserScoreIsTbd = userScoreIsTbd,
                    RetrievedAtUtcTicks = now.UtcTicks
                };

                Save();
            }
        }

        private static string? NormalizePlatform(string? platform)
        {
            return string.IsNullOrEmpty(platform) ? null : platform!.ToLowerInvariant();
        }

        private static string BuildKey(string slug, string? platform)
        {
            return string.IsNullOrEmpty(platform) ? slug : slug + "\n" + platform;
        }

        private void EnsureLoaded()
        {
            if (loaded)
            {
                return;
            }

            loaded = true;
            if (!File.Exists(filePath))
            {
                return;
            }

            try
            {
                using (var stream = File.OpenRead(filePath))
                {
                    var serializer = new DataContractJsonSerializer(typeof(CacheFile));
                    var file = serializer.ReadObject(stream) as CacheFile;
                    if (file?.Entries != null)
                    {
                        foreach (var entry in file.Entries)
                        {
                            // Ignore legacy negative cache entries written by older plugin versions.
                            // Existing entries without a platform remain platformless cache entries.
                            if (entry.Found && !string.IsNullOrEmpty(entry.Slug))
                            {
                                entry.Platform = NormalizePlatform(entry.Platform);
                                entries[BuildKey(entry.Slug!, entry.Platform)] = entry;
                            }
                        }
                    }
                }
            }
            catch (Exception exception)
            {
                log.Warn($"Could not read Metacritic score cache at '{filePath}': {exception.Message}");
                entries.Clear();
            }
        }

        private void Save()
        {
            try
            {
                var directory = Path.GetDirectoryName(filePath);
                if (!string.IsNullOrEmpty(directory) && !Directory.Exists(directory))
                {
                    Directory.CreateDirectory(directory);
                }

                var file = new CacheFile();
                file.Entries.AddRange(entries.Values);
                var serializer = new DataContractJsonSerializer(typeof(CacheFile));
                using (var stream = new MemoryStream())
                {
                    serializer.WriteObject(stream, file);
                    var tempPath = filePath + ".tmp";
                    File.WriteAllBytes(tempPath, stream.ToArray());
                    if (File.Exists(filePath))
                    {
                        File.Delete(filePath);
                    }

                    File.Move(tempPath, filePath);
                }
            }
            catch (Exception exception)
            {
                log.Warn($"Could not write Metacritic score cache at '{filePath}': {exception.Message}");
            }
        }

        [DataContract]
        private sealed class CacheFile
        {
            [DataMember(Name = "entries")]
            public List<CachedEntry> Entries { get; set; } = new List<CachedEntry>();
        }

        [DataContract]
        private sealed class CachedEntry
        {
            [DataMember(Name = "slug")]
            public string? Slug { get; set; }

            [DataMember(Name = "platform")]
            public string? Platform { get; set; }

            [DataMember(Name = "found")]
            public bool Found { get; set; }

            [DataMember(Name = "criticScore")]
            public int? CriticScore { get; set; }

            [DataMember(Name = "userScore")]
            public double? UserScore { get; set; }

            [DataMember(Name = "criticScoreIsTbd")]
            public bool CriticScoreIsTbd { get; set; }

            [DataMember(Name = "userScoreIsTbd")]
            public bool UserScoreIsTbd { get; set; }

            [DataMember(Name = "retrievedAtUtcTicks")]
            public long RetrievedAtUtcTicks { get; set; }
        }
    }
}
