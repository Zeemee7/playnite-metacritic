using System;

namespace MetacriticScore.Core
{
    public enum ScoreLookupOutcome
    {
        Found,
        NotFound,
        Disabled,
        Blocked,
        Error
    }

    /// <summary>
    /// Result of a single score lookup. Critic scores use Metacritic's 0-100 Metascore scale;
    /// Community Score exposes Metacritic's User Score on Playnite's 0-100 scale as well.
    /// </summary>
    public sealed class ScoreLookupResult
    {
        private ScoreLookupResult(
            ScoreLookupOutcome outcome,
            int? criticScore,
            double? userScore,
            string? slug,
            bool fromCache,
            string? message)
        {
            Outcome = outcome;
            CriticScore = criticScore;
            UserScore = userScore;
            Slug = slug;
            FromCache = fromCache;
            Message = message;
        }

        public ScoreLookupOutcome Outcome { get; }

        /// <summary>
        /// Gets Metacritic's Metascore (0-100), if present.
        /// </summary>
        public int? CriticScore { get; }

        /// <summary>
        /// Gets Metacritic's User Score on its original 0-10 scale, if present.
        /// </summary>
        public double? UserScore { get; }

        /// <summary>
        /// Gets Metacritic's User Score converted to Playnite's Community Score scale (0-100).
        /// </summary>
        public int? CommunityScore => NormalizeUserScore(UserScore);

        public string? Slug { get; }

        /// <summary>
        /// Gets the canonical Metacritic page URL for the matched game, if a slug is known.
        /// </summary>
        public string? MetacriticUrl =>
            string.IsNullOrEmpty(Slug) ? null : MetacriticSlug.GetGameUrl(Slug!);

        public bool FromCache { get; }

        public string? Message { get; }

        public static ScoreLookupResult Found(int? criticScore, double? userScore, string slug, bool fromCache = false)
        {
            return new ScoreLookupResult(ScoreLookupOutcome.Found, criticScore, userScore, slug, fromCache, null);
        }

        public static ScoreLookupResult NotFound(string? message = null, string? slug = null, bool fromCache = false)
        {
            return new ScoreLookupResult(ScoreLookupOutcome.NotFound, null, null, slug, fromCache, message);
        }

        public static ScoreLookupResult Disabled()
        {
            return new ScoreLookupResult(
                ScoreLookupOutcome.Disabled,
                null,
                null,
                null,
                false,
                "Online lookups are disabled.");
        }

        public static ScoreLookupResult Blocked(string message, string? slug = null)
        {
            return new ScoreLookupResult(ScoreLookupOutcome.Blocked, null, null, slug, false, message);
        }

        public static ScoreLookupResult Error(string message, string? slug = null)
        {
            return new ScoreLookupResult(ScoreLookupOutcome.Error, null, null, slug, false, message);
        }

        public static int? NormalizeUserScore(double? userScore)
        {
            if (!userScore.HasValue || double.IsNaN(userScore.Value) || double.IsInfinity(userScore.Value))
            {
                return null;
            }

            var clamped = Math.Max(0d, Math.Min(10d, userScore.Value));
            return (int)Math.Max(0d, Math.Min(100d, Math.Round(clamped * 10d, MidpointRounding.AwayFromZero)));
        }
    }
}
