using System;
using System.Collections.Generic;
using System.Linq;

namespace MetacriticScore.Core
{
    /// <summary>
    /// UI-level policies for choosing and confirming score synchronization targets.
    /// </summary>
    public static class SyncTargets
    {
        public const int ConfirmationThreshold = 50;

        public static bool RequiresConfirmation(int gameCount)
        {
            if (gameCount < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(gameCount));
            }

            return gameCount > ConfirmationThreshold;
        }

        public static string FormatConfirmationMessage(int gameCount)
        {
            return $"Fetch Metacritic scores for {gameCount} games? " +
                   "This will contact Metacritic once per game and may take several minutes.";
        }

        public static string FormatClearConfirmationMessage(int gameCount)
        {
            return $"Clear Critic and Community scores for {gameCount} games that were not fetched from Metacritic? " +
                   "This removes those scores from Playnite.";
        }

        public static string FormatRemoveLinksConfirmationMessage(int gameCount)
        {
            return $"Remove Metacritic links from {gameCount} games? " +
                   "This removes their Metacritic links while keeping other links and scores; " +
                   "those games will count as missing Metacritic scores until synchronized again.";
        }

        /// <summary>
        /// A game is missing Metacritic scores when either score is absent or when the game
        /// has no Metacritic link, which is the persisted marker of a successful Metacritic sync.
        /// Scores on the Playnite game may have been set by another metadata source.
        /// </summary>
        public static bool HasMissingScore(GameScoreTarget game)
        {
            if (game == null)
            {
                throw new ArgumentNullException(nameof(game));
            }

            if (!game.CriticScore.HasValue || !game.CommunityScore.HasValue)
            {
                return true;
            }

            return !HasMetacriticLink(game);
        }

        public static IReadOnlyList<GameScoreTarget> WithMissingScores(IEnumerable<GameScoreTarget> games)
        {
            if (games == null)
            {
                throw new ArgumentNullException(nameof(games));
            }

            return games.Where(HasMissingScore).ToList();
        }

        /// <summary>
        /// A game has scores that were not fetched from Metacritic when it has no Metacritic
        /// link and at least one of its Critic or Community scores is populated.
        /// </summary>
        public static bool HasNonMetacriticScores(GameScoreTarget game)
        {
            if (game == null)
            {
                throw new ArgumentNullException(nameof(game));
            }

            if (HasMetacriticLink(game))
            {
                return false;
            }

            return game.CriticScore.HasValue || game.CommunityScore.HasValue;
        }

        public static IReadOnlyList<GameScoreTarget> WithNonMetacriticScores(IEnumerable<GameScoreTarget> games)
        {
            if (games == null)
            {
                throw new ArgumentNullException(nameof(games));
            }

            return games.Where(HasNonMetacriticScores).ToList();
        }

        public static bool HasMetacriticLink(GameScoreTarget game)
        {
            if (game == null)
            {
                throw new ArgumentNullException(nameof(game));
            }

            return game.Links.Any(link => MetacriticSlug.TryExtractSlugFromUrl(link, out _));
        }

        public static IReadOnlyList<GameScoreTarget> WithMetacriticLinks(IEnumerable<GameScoreTarget> games)
        {
            if (games == null)
            {
                throw new ArgumentNullException(nameof(games));
            }

            return games.Where(HasMetacriticLink).ToList();
        }
    }
}
