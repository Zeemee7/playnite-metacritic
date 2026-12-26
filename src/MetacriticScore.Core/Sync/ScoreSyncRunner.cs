using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace MetacriticScore.Core
{
    public sealed class SyncSummary
    {
        public int Total { get; set; }

        public int Processed { get; set; }

        public int Fetched { get; set; }

        public int Updated { get; set; }

        public int NotFound { get; set; }

        public List<string> NotFoundGames { get; } = new List<string>();

        public bool Stopped { get; set; }

        public string? ErrorMessage { get; set; }
    }

    /// <summary>
    /// Synchronizes scores for an explicit list of games, reporting progress and surfacing
    /// anything that needs attention through the notification sink.
    /// </summary>
    public sealed class ScoreSyncRunner
    {
        public const string SyncNotificationId = "metacritic-score-sync";
        public const string SettingsNotificationId = "metacritic-score-settings";
        public const string NoGamesMessage = "There are no games to synchronize.";
        public const string DisabledMessage =
            "Online lookups are disabled. Open the Metacritic Score plugin settings to enable them.";

        private readonly MetacriticScoreService service;
        private readonly IGameScoreWriter writer;
        private readonly IGameLinkWriter? linkWriter;
        private readonly ISyncProgress progress;
        private readonly INotificationSink notifications;
        private readonly IPluginLog log;

        public ScoreSyncRunner(
            MetacriticScoreService service,
            IGameScoreWriter writer,
            ISyncProgress progress,
            INotificationSink notifications,
            IPluginLog log,
            IGameLinkWriter? linkWriter = null)
        {
            this.service = service ?? throw new ArgumentNullException(nameof(service));
            this.writer = writer ?? throw new ArgumentNullException(nameof(writer));
            this.linkWriter = linkWriter ?? writer as IGameLinkWriter;
            this.progress = progress ?? throw new ArgumentNullException(nameof(progress));
            this.notifications = notifications ?? throw new ArgumentNullException(nameof(notifications));
            this.log = log ?? throw new ArgumentNullException(nameof(log));
        }

        public static string FormatProgress(int processed, int total)
        {
            return $"Fetched {processed}/{total} scores from Metacritic";
        }

        public async Task<SyncSummary> RunAsync(
            IReadOnlyList<GameScoreTarget> games,
            PluginSettings settings,
            CancellationToken cancellationToken)
        {
            if (games == null)
            {
                throw new ArgumentNullException(nameof(games));
            }

            if (settings == null)
            {
                throw new ArgumentNullException(nameof(settings));
            }

            var summary = new SyncSummary { Total = games.Count };

            if (!settings.OnlineLookupEnabled)
            {
                summary.Stopped = true;
                summary.ErrorMessage = DisabledMessage;
                notifications.Remove(SyncNotificationId);
                notifications.Show(SyncNotificationId, DisabledMessage, NotificationSeverity.Error, NotificationAction.OpenPluginSettings);
                log.Info("Score synchronization requested while online lookups are disabled.");
                return summary;
            }

            if (games.Count == 0)
            {
                notifications.Remove(SyncNotificationId);
                notifications.Show(SyncNotificationId, NoGamesMessage, NotificationSeverity.Info);
                log.Info(NoGamesMessage);
                return summary;
            }

            progress.Start(games.Count);
            try
            {
                for (var index = 0; index < games.Count; index++)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    var game = games[index];

                    ScoreLookupResult result;
                    try
                    {
                        result = await service.LookupAsync(game, settings, cancellationToken).ConfigureAwait(false);
                    }
                    catch (OperationCanceledException)
                    {
                        throw;
                    }
                    catch (Exception exception)
                    {
                        log.Error(exception, $"Unexpected error while looking up Metacritic scores for '{game.Name}'.");
                        result = ScoreLookupResult.Error("Unexpected error while looking up Metacritic scores.");
                    }

                    summary.Processed++;

                    switch (result.Outcome)
                    {
                        case ScoreLookupOutcome.Found:
                            var changed = false;
                            if (result.CriticScore.HasValue || result.CommunityScore.HasValue)
                            {
                                summary.Fetched++;
                                if (writer.UpdateScores(game.Id, result.CriticScore, result.CommunityScore))
                                {
                                    changed = true;
                                }
                            }

                            if (linkWriter != null &&
                                result.MetacriticUrl != null &&
                                !HasMetacriticLink(game))
                            {
                                if (linkWriter.AddMetacriticLink(game.Id, result.MetacriticUrl))
                                {
                                    changed = true;
                                }
                            }

                            if (changed)
                            {
                                summary.Updated++;
                            }

                            log.Debug(
                                $"Metacritic scores for '{game.Name}': critic={result.CriticScore?.ToString() ?? "-"}, " +
                                $"community={result.CommunityScore?.ToString() ?? "-"}{(result.FromCache ? " (cached)" : string.Empty)}.");
                            break;

                        case ScoreLookupOutcome.NotFound:
                            summary.NotFound++;
                            summary.NotFoundGames.Add(game.Name);
                            log.Debug($"No Metacritic page found for '{game.Name}'.");
                            break;

                        case ScoreLookupOutcome.Disabled:
                            summary.Stopped = true;
                            summary.ErrorMessage = DisabledMessage;
                            break;

                        case ScoreLookupOutcome.Blocked:
                            summary.Stopped = true;
                            summary.ErrorMessage = result.Message ?? "Metacritic refused automated access.";
                            break;

                        default:
                            summary.Stopped = true;
                            summary.ErrorMessage = result.Message ?? "Metacritic lookup failed.";
                            break;
                    }

                    progress.Report(summary.Processed, summary.Total);
                    if (summary.Stopped)
                    {
                        break;
                    }
                }
            }
            catch (OperationCanceledException)
            {
                summary.Stopped = true;
                summary.ErrorMessage = "Synchronization was cancelled.";
                log.Info("Metacritic score synchronization was cancelled.");
            }
            finally
            {
                progress.Stop();
            }

            notifications.Remove(SyncNotificationId);
            var notFoundDetails = summary.NotFound > 0
                ? " " + ScoreMessages.FormatNotFoundGames(summary.NotFoundGames)
                : string.Empty;

            if (summary.Stopped)
            {
                var message = $"Metacritic score synchronization stopped: {summary.ErrorMessage}{notFoundDetails}";
                log.Warn(message);
                notifications.Show(
                    SyncNotificationId,
                    message,
                    NotificationSeverity.Error,
                    summary.ErrorMessage == DisabledMessage ? NotificationAction.OpenPluginSettings : NotificationAction.None);
            }
            else
            {
                var message =
                    $"Metacritic score synchronization finished: fetched {summary.Fetched} of {summary.Total} scores " +
                    $"({summary.Updated} updated, {summary.NotFound} not found).{notFoundDetails}";
                log.Info(message);
                notifications.Show(SyncNotificationId, message, NotificationSeverity.Info);
            }

            if (summary.NotFoundGames.Count > 0)
            {
                log.Info($"Games not found on Metacritic: {string.Join(", ", summary.NotFoundGames)}.");
            }

            return summary;
        }

        private static bool HasMetacriticLink(GameScoreTarget game)
        {
            return game.Links.Any(link => MetacriticSlug.TryExtractSlugFromUrl(link, out _));
        }
    }
}
