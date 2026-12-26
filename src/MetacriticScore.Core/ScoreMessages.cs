using System;
using System.Collections.Generic;
using System.Linq;

namespace MetacriticScore.Core
{
    /// <summary>
    /// User-facing notification texts shared by the Playnite integration layer and the sync runner.
    /// </summary>
    public static class ScoreMessages
    {
        public const int MaxListedNotFoundGames = 5;
        public const string NotFoundResolutionHint =
            "Add the Metacritic game URL to the game's Links in Playnite to resolve it.";

        public static string FormatGameNotFound(string gameName)
        {
            return $"Metacritic Score: '{CleanName(gameName)}' was not found on Metacritic. {NotFoundResolutionHint}";
        }

        public static string FormatNotFoundGames(IReadOnlyList<string> gameNames)
        {
            if (gameNames == null)
            {
                throw new ArgumentNullException(nameof(gameNames));
            }

            if (gameNames.Count == 0)
            {
                return string.Empty;
            }

            var listed = gameNames.Take(MaxListedNotFoundGames).Select(CleanName).ToList();
            var remaining = gameNames.Count - listed.Count;
            var names = string.Join(", ", listed);
            if (remaining > 0)
            {
                names += $" and {remaining} more";
            }

            return $"Not found on Metacritic: {names}. {NotFoundResolutionHint}";
        }

        private static string CleanName(string? gameName)
        {
            if (string.IsNullOrWhiteSpace(gameName))
            {
                return "(unnamed game)";
            }

            return gameName!.Trim().Replace('\r', ' ').Replace('\n', ' ');
        }
    }
}
