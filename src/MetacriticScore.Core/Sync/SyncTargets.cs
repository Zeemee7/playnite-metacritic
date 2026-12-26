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

        public static bool HasMissingScore(GameScoreTarget game)
        {
            if (game == null)
            {
                throw new ArgumentNullException(nameof(game));
            }

            return !game.CriticScore.HasValue || !game.CommunityScore.HasValue;
        }

        public static IReadOnlyList<GameScoreTarget> WithMissingScores(IEnumerable<GameScoreTarget> games)
        {
            if (games == null)
            {
                throw new ArgumentNullException(nameof(games));
            }

            return games.Where(HasMissingScore).ToList();
        }
    }
}
