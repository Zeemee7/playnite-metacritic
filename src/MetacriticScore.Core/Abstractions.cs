using System;
using System.Threading;
using System.Threading.Tasks;

namespace MetacriticScore.Core
{
    public interface IPluginLog
    {
        void Debug(string message);
        void Info(string message);
        void Warn(string message);
        void Error(string message);
        void Error(Exception exception, string message);
    }

    public enum NotificationSeverity
    {
        Info,
        Error
    }

    public enum NotificationAction
    {
        None,
        OpenPluginSettings
    }

    public interface INotificationSink
    {
        void Show(string id, string message, NotificationSeverity severity, NotificationAction action = NotificationAction.None);

        void Remove(string id);
    }

    public interface ISyncProgress
    {
        void Start(int total);

        void Report(int processed, int total);

        void Stop();
    }

    public interface IGameScoreWriter
    {
        /// <summary>
        /// Writes the game's critic and community scores to the supplied values; a <c>null</c>
        /// value clears the respective score. Returns whether anything changed.
        /// </summary>
        bool UpdateScores(string gameId, int? criticScore, int? communityScore);
    }

    public interface IGameLinkWriter
    {
        /// <summary>
        /// Adds the Metacritic game URL to the game's links unless it already has a Metacritic link.
        /// Returns whether the game was changed.
        /// </summary>
        bool AddMetacriticLink(string gameId, string metacriticUrl);

        /// <summary>
        /// Removes all Metacritic links from the game while keeping other links.
        /// Returns whether the game was changed.
        /// </summary>
        bool RemoveMetacriticLinks(string gameId);
    }

    public interface IScoreCache
    {
        bool TryGet(
            string slug,
            string? platform,
            DateTimeOffset now,
            TimeSpan maxAge,
            out ScoreLookupResult result);

        /// <summary>
        /// Stores the aggregate scores of a successful lookup for a slug and optional platform,
        /// including whether each score was reported as "tbd". Negative results are deliberately
        /// not cached.
        /// </summary>
        void Store(
            string slug,
            string? platform,
            int? criticScore,
            double? userScore,
            DateTimeOffset now,
            bool criticScoreIsTbd = false,
            bool userScoreIsTbd = false);
    }

    public interface IMetacriticPageClient
    {
        Task<PageFetchResult> FetchPageAsync(
            string slug,
            string? platform,
            TimeSpan minimumRequestInterval,
            CancellationToken cancellationToken);
    }

    public enum PageFetchOutcome
    {
        Found,
        NotFound,
        DisallowedByRobots,
        AccessBlocked,
        Error
    }

    public sealed class PageFetchResult
    {
        private PageFetchResult(
            PageFetchOutcome outcome,
            int? criticScore,
            double? userScore,
            bool criticScoreIsTbd,
            bool userScoreIsTbd,
            string? message)
        {
            Outcome = outcome;
            CriticScore = criticScore;
            UserScore = userScore;
            CriticScoreIsTbd = criticScoreIsTbd;
            UserScoreIsTbd = userScoreIsTbd;
            Message = message;
        }

        public PageFetchOutcome Outcome { get; }

        public int? CriticScore { get; }

        public double? UserScore { get; }

        public bool CriticScoreIsTbd { get; }

        public bool UserScoreIsTbd { get; }

        public string? Message { get; }

        public static PageFetchResult Found(
            int? criticScore,
            double? userScore,
            bool criticScoreIsTbd = false,
            bool userScoreIsTbd = false)
        {
            return new PageFetchResult(
                PageFetchOutcome.Found,
                criticScore,
                userScore,
                criticScoreIsTbd,
                userScoreIsTbd,
                null);
        }

        public static PageFetchResult NotFound()
        {
            return new PageFetchResult(PageFetchOutcome.NotFound, null, null, false, false, null);
        }

        public static PageFetchResult DisallowedByRobots(string path)
        {
            return new PageFetchResult(
                PageFetchOutcome.DisallowedByRobots,
                null,
                null,
                false,
                false,
                $"Metacritic's robots.txt does not allow automated access to {path}.");
        }

        public static PageFetchResult AccessBlocked(string message)
        {
            return new PageFetchResult(PageFetchOutcome.AccessBlocked, null, null, false, false, message);
        }

        public static PageFetchResult Error(string message)
        {
            return new PageFetchResult(PageFetchOutcome.Error, null, null, false, false, message);
        }
    }
}
