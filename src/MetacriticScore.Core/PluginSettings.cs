using System;
using System.Collections.Generic;

namespace MetacriticScore.Core
{
    /// <summary>
    /// User-configurable plugin settings. Persisted by Playnite as JSON.
    /// </summary>
    public sealed class PluginSettings
    {
        public const int DefaultRequestIntervalSeconds = 2;
        public const int MinRequestIntervalSeconds = 1;
        public const int MaxRequestIntervalSeconds = 30;

        public const int DefaultCacheRetentionDays = 7;
        public const int MinCacheRetentionDays = 1;
        public const int MaxCacheRetentionDays = 365;

        /// <summary>
        /// Gets or sets a value indicating whether the plugin may contact Metacritic.
        /// Disabled by default so that no automated requests happen without explicit consent.
        /// </summary>
        public bool OnlineLookupEnabled { get; set; } = false;

        /// <summary>
        /// Gets or sets the minimum delay between two HTTP requests to Metacritic.
        /// </summary>
        public int RequestIntervalSeconds { get; set; } = DefaultRequestIntervalSeconds;

        /// <summary>
        /// Gets or sets how long fetched scores are reused before they are looked up again.
        /// </summary>
        public int CacheRetentionDays { get; set; } = DefaultCacheRetentionDays;

        /// <summary>
        /// Gets or sets the user-configured Playnite-to-Metacritic platform mappings in
        /// priority order (highest priority first).
        /// </summary>
        public List<PlatformMapping> PlatformMappings { get; set; } = new List<PlatformMapping>();

        /// <summary>
        /// Gets or sets the Metacritic platform identifier used when none of a game's
        /// Playnite platforms is mapped. <c>null</c> (also the default) uses Metacritic's
        /// platformless default game page.
        /// </summary>
        public string? DefaultMetacriticPlatform { get; set; }

        public PluginSettings Clone()
        {
            var clone = new PluginSettings
            {
                OnlineLookupEnabled = OnlineLookupEnabled,
                RequestIntervalSeconds = RequestIntervalSeconds,
                CacheRetentionDays = CacheRetentionDays,
                DefaultMetacriticPlatform = DefaultMetacriticPlatform
            };

            if (PlatformMappings != null)
            {
                foreach (var mapping in PlatformMappings)
                {
                    if (mapping != null)
                    {
                        clone.PlatformMappings.Add(new PlatformMapping
                        {
                            PlaynitePlatform = mapping.PlaynitePlatform,
                            MetacriticPlatform = mapping.MetacriticPlatform
                        });
                    }
                }
            }

            return clone;
        }

        public List<string> Validate()
        {
            var errors = new List<string>();
            if (RequestIntervalSeconds < MinRequestIntervalSeconds || RequestIntervalSeconds > MaxRequestIntervalSeconds)
            {
                errors.Add($"Request interval must be between {MinRequestIntervalSeconds} and {MaxRequestIntervalSeconds} seconds.");
            }

            if (CacheRetentionDays < MinCacheRetentionDays || CacheRetentionDays > MaxCacheRetentionDays)
            {
                errors.Add($"Cache retention must be between {MinCacheRetentionDays} and {MaxCacheRetentionDays} days.");
            }

            if (!string.IsNullOrWhiteSpace(DefaultMetacriticPlatform) &&
                !MetacriticPlatform.IsValidPlatformId(DefaultMetacriticPlatform!.Trim().ToLowerInvariant()))
            {
                errors.Add(
                    $"Default platform must be a valid Metacritic platform identifier or none (was '{DefaultMetacriticPlatform}').");
            }

            var seenPlatforms = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (PlatformMappings != null)
            {
                foreach (var mapping in PlatformMappings)
                {
                    if (mapping == null || string.IsNullOrWhiteSpace(mapping.PlaynitePlatform))
                    {
                        errors.Add("Every platform mapping must name a Playnite platform.");
                        continue;
                    }

                    var playnitePlatform = mapping.PlaynitePlatform.Trim();
                    if (!seenPlatforms.Add(playnitePlatform))
                    {
                        errors.Add($"Playnite platform '{playnitePlatform}' is mapped more than once.");
                    }

                    if (!string.IsNullOrWhiteSpace(mapping.MetacriticPlatform) &&
                        !MetacriticPlatform.IsValidPlatformId(mapping.MetacriticPlatform!.Trim().ToLowerInvariant()))
                    {
                        errors.Add(
                            $"Metacritic platform '{mapping.MetacriticPlatform}' for Playnite platform '{playnitePlatform}' is invalid.");
                    }
                }
            }

            return errors;
        }

        public TimeSpan GetRequestInterval()
        {
            var seconds = Math.Max(MinRequestIntervalSeconds, Math.Min(MaxRequestIntervalSeconds, RequestIntervalSeconds));
            return TimeSpan.FromSeconds(seconds);
        }

        public TimeSpan GetCacheRetention()
        {
            var days = Math.Max(MinCacheRetentionDays, Math.Min(MaxCacheRetentionDays, CacheRetentionDays));
            return TimeSpan.FromDays(days);
        }
    }
}
