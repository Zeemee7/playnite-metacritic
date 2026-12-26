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
            bool criticScoreIsTbd,
            bool userScoreIsTbd,
            string? message,
            string? platform)
        {
            Outcome = outcome;
            CriticScore = criticScore;
            UserScore = userScore;
            Slug = slug;
            FromCache = fromCache;
            CriticScoreIsTbd = criticScoreIsTbd;
            UserScoreIsTbd = userScoreIsTbd;
            Message = message;
            Platform = platform;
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

        /// <summary>
        /// Gets a value indicating whether Metacritic explicitly reports the Metascore as "tbd".
        /// </summary>
        public bool CriticScoreIsTbd { get; }

        /// <summary>
        /// Gets a value indicating whether Metacritic explicitly reports the User Score as "tbd".
        /// </summary>
        public bool UserScoreIsTbd { get; }

        /// <summary>
        /// Gets a value indicating whether Metacritic explicitly reports the Community Score as "tbd".
        /// </summary>
        public bool CommunityScoreIsTbd => UserScoreIsTbd;

        /// <summary>
        /// Gets a value indicating whether the lookup returned at least one score or an explicit
        /// "tbd" marker. Only such successful matches update scores and record the canonical link.
        /// </summary>
        public bool ProvidesOrClearsScore =>
            CriticScore.HasValue || CommunityScore.HasValue || CriticScoreIsTbd || CommunityScoreIsTbd;

        public string? Slug { get; }

        /// <summary>
        /// Gets the Metacritic platform identifier used for the lookup, or <c>null</c> when the
        /// default platformless game page was used.
        /// </summary>
        public string? Platform { get; }

        /// <summary>
        /// Gets the canonical Metacritic page URL for the matched game, including the platform
        /// query parameter when a platform was used, if a slug is known.
        /// </summary>
        public string? MetacriticUrl =>
            string.IsNullOrEmpty(Slug) ? null : MetacriticSlug.GetGameUrl(Slug!, Platform);

        public bool FromCache { get; }

        public string? Message { get; }

        public static ScoreLookupResult Found(
            int? criticScore,
            double? userScore,
            string slug,
            bool fromCache = false,
            bool criticScoreIsTbd = false,
            bool userScoreIsTbd = false,
            string? platform = null)
        {
            return new ScoreLookupResult(
                ScoreLookupOutcome.Found,
                criticScore,
                userScore,
                slug,
                fromCache,
                criticScoreIsTbd,
                userScoreIsTbd,
                null,
                platform);
        }

        public static ScoreLookupResult NotFound(string? message = null, string? slug = null, bool fromCache = false)
        {
            return new ScoreLookupResult(ScoreLookupOutcome.NotFound, null, null, slug, fromCache, false, false, message, null);
        }

        public static ScoreLookupResult Disabled()
        {
            return new ScoreLookupResult(
                ScoreLookupOutcome.Disabled,
                null,
                null,
                null,
                false,
                false,
                false,
                "Online lookups are disabled.",
                null);
        }

        public static ScoreLookupResult Blocked(string message, string? slug = null)
        {
            return new ScoreLookupResult(ScoreLookupOutcome.Blocked, null, null, slug, false, false, false, message, null);
        }

        public static ScoreLookupResult Error(string message, string? slug = null)
        {
            return new ScoreLookupResult(ScoreLookupOutcome.Error, null, null, slug, false, false, false, message, null);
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
