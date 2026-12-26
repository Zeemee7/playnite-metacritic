using System;
using System.Collections.ObjectModel;
using System.Linq;
using MetacriticScore.Core;
using Playnite.SDK;
using Playnite.SDK.Models;

namespace MetacriticScore.Plugin.Adapters
{
    internal sealed class PlayniteGameScoreWriter : IGameScoreWriter, IGameLinkWriter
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
            var game = FindGame(gameId);
            if (game == null)
            {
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
                Save(game);
            }

            return changed;
        }

        public bool AddMetacriticLink(string gameId, string metacriticUrl)
        {
            if (string.IsNullOrWhiteSpace(metacriticUrl))
            {
                return false;
            }

            var game = FindGame(gameId);
            if (game == null)
            {
                return false;
            }

            if (game.Links != null && game.Links.Any(link => MetacriticSlug.TryExtractSlugFromUrl(link.Url, out _)))
            {
                return false;
            }

            game.Links = game.Links ?? new ObservableCollection<Link>();
            game.Links.Add(new Link("Metacritic", metacriticUrl));
            Save(game);
            return true;
        }

        private Game? FindGame(string gameId)
        {
            if (!Guid.TryParse(gameId, out var id))
            {
                return null;
            }

            var game = api.Database.Games.Get(id);
            if (game == null)
            {
                log.Warn($"Game {gameId} no longer exists; Metacritic data was not written.");
            }

            return game;
        }

        private void Save(Game game)
        {
            game.Modified = DateTime.Now;
            api.Database.Games.Update(game);
        }
    }
}
