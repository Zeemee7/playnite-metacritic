using System;
using MetacriticScore.Core;
using Playnite.SDK;

namespace MetacriticScore.Plugin.Adapters
{
    internal sealed class PlayniteGameScoreWriter : IGameScoreWriter
    {
        private readonly IPlayniteAPI api;
        private readonly IPluginLog log;

        public PlayniteGameScoreWriter(IPlayniteAPI api, IPluginLog log)
        {
            this.api = api ?? throw new ArgumentNullException(nameof(api));
            this.log = log ?? throw new ArgumentNullException(nameof(log));
        }

        public bool UpdateScores(string gameId, int? criticScore, int? communityScore)
        {
            if (!Guid.TryParse(gameId, out var id))
            {
                return false;
            }

            var game = api.Database.Games.Get(id);
            if (game == null)
            {
                log.Warn($"Game {gameId} no longer exists; Metacritic scores were not written.");
                return false;
            }

            var changed = false;
            if (criticScore.HasValue && game.CriticScore != criticScore.Value)
            {
                game.CriticScore = criticScore.Value;
                changed = true;
            }

            if (communityScore.HasValue && game.CommunityScore != communityScore.Value)
            {
                game.CommunityScore = communityScore.Value;
                changed = true;
            }

            if (changed)
            {
                game.Modified = DateTime.Now;
                api.Database.Games.Update(game);
            }

            return changed;
        }
    }
}
