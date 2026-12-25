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

        public PluginSettings Clone()
        {
            return new PluginSettings
            {
                OnlineLookupEnabled = OnlineLookupEnabled,
                RequestIntervalSeconds = RequestIntervalSeconds,
                CacheRetentionDays = CacheRetentionDays
            };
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
