using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using MetacriticScore.Core;
using Playnite.SDK.Models;
using Playnite.SDK.Plugins;

namespace MetacriticScore.Plugin
{
    internal sealed class MetacriticScoreProvider : OnDemandMetadataProvider
    {
        public const string LookupNotificationId = "metacritic-score-lookup";

        private readonly MetadataRequestOptions options;
        private readonly MetacriticScoreService scoreService;
        private readonly PluginSettings settings;
        private readonly INotificationSink notifications;
        private readonly IPluginLog log;
        private readonly Func<Game, IEnumerable<string>>? platformNameProvider;
        private ScoreLookupResult? lookup;
        private bool lookupAttempted;

        public MetacriticScoreProvider(
            MetadataRequestOptions options,
            MetacriticScoreService scoreService,
            PluginSettings settings,
            INotificationSink notifications,
            IPluginLog log,
            Func<Game, IEnumerable<string>>? platformNameProvider = null)
        {
            this.options = options ?? throw new ArgumentNullException(nameof(options));
            this.scoreService = scoreService ?? throw new ArgumentNullException(nameof(scoreService));
            this.settings = settings ?? throw new ArgumentNullException(nameof(settings));
            this.notifications = notifications ?? throw new ArgumentNullException(nameof(notifications));
            this.log = log ?? throw new ArgumentNullException(nameof(log));
            this.platformNameProvider = platformNameProvider;
        }

        public override List<MetadataField> AvailableFields => new List<MetadataField>
        {
            MetadataField.CriticScore,
            MetadataField.CommunityScore,
            MetadataField.Links
        };

        public override int? GetCriticScore(GetMetadataFieldArgs args)
        {
            return GetLookup(args.CancelToken).CriticScore;
        }

        public override int? GetCommunityScore(GetMetadataFieldArgs args)
        {
            return GetLookup(args.CancelToken).CommunityScore;
        }

        public override IEnumerable<Link> GetLinks(GetMetadataFieldArgs args)
        {
            var links = options.GameData?.Links?.ToList() ?? new List<Link>();
            var result = GetLookup(args.CancelToken);
            if (result.Outcome == ScoreLookupOutcome.Found &&
                result.ProvidesOrClearsScore &&
                result.MetacriticUrl != null &&
                !links.Any(link => MetacriticSlug.TryExtractSlugFromUrl(link.Url, out _)))
            {
                links.Add(new Link("Metacritic", result.MetacriticUrl));
            }

            return links;
        }

        private ScoreLookupResult GetLookup(CancellationToken cancellationToken)
        {
            if (lookupAttempted && lookup != null)
            {
                return lookup;
            }

            lookupAttempted = true;

            try
            {
                var game = options.GameData;
                var platforms = platformNameProvider != null
                    ? platformNameProvider(game)
                    : game.Platforms?.Select(platform => platform.Name);
                var target = new GameScoreTarget(
                    game.Id.ToString(),
                    game.Name ?? string.Empty,
                    game.Links?.Select(link => link.Url),
                    platforms: platforms);

                var result = scoreService.LookupAsync(target, settings, cancellationToken).GetAwaiter().GetResult();
                lookup = result;

                switch (result.Outcome)
                {
                    case ScoreLookupOutcome.Disabled:
                        notifications.Show(
                            ScoreSyncRunner.SettingsNotificationId,
                            ScoreSyncRunner.DisabledMessage,
                            NotificationSeverity.Info,
                            NotificationAction.OpenPluginSettings);
                        break;

                    case ScoreLookupOutcome.Blocked:
                    case ScoreLookupOutcome.Error:
                        log.Warn($"Metacritic lookup for '{game.Name}' failed: {result.Message}");
                        notifications.Show(
                            LookupNotificationId,
                            $"Metacritic Score: {result.Message}",
                            NotificationSeverity.Error);
                        break;

                    case ScoreLookupOutcome.NotFound:
                        log.Info($"No Metacritic page was found for '{game.Name}'.");
                        notifications.Show(
                            LookupNotificationId,
                            ScoreMessages.FormatGameNotFound(game.Name ?? string.Empty),
                            NotificationSeverity.Info);
                        break;

                    default:
                        log.Debug(
                            $"Metacritic scores for '{game.Name}': critic={result.CriticScore?.ToString() ?? "-"}, " +
                            $"community={result.CommunityScore?.ToString() ?? "-"}.");
                        break;
                }
            }
            catch (OperationCanceledException)
            {
                lookup = ScoreLookupResult.Error("Lookup was cancelled.");
            }
            catch (Exception exception)
            {
                log.Error(exception, $"Unexpected error while looking up Metacritic scores for '{options.GameData?.Name}'.");
                notifications.Show(
                    LookupNotificationId,
                    $"Metacritic Score: Lookup failed: {exception.Message}",
                    NotificationSeverity.Error);
                lookup = ScoreLookupResult.Error(exception.Message);
            }

            return lookup;
        }
    }
}
