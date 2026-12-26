using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace MetacriticScore.Core
{
    public sealed class ClearSummary
    {
        public int Total { get; set; }

        public int Processed { get; set; }

        public int Cleared { get; set; }

        public int Failed { get; set; }

        public bool Stopped { get; set; }

        public string? ErrorMessage { get; set; }
    }

    /// <summary>
    /// Clears Critic and Community scores for games whose scores were not fetched from Metacritic,
    /// using the absence of a Metacritic link as the persisted provenance marker.
    /// </summary>
    public sealed class ScoreClearRunner
    {
        public const string NotificationId = "metacritic-score-clear";
        public const string NoScoresMessage =
            "There are no Critic or Community scores to clear that were not fetched from Metacritic.";

        private readonly IGameScoreWriter writer;
        private readonly INotificationSink notifications;
        private readonly IPluginLog log;

        public ScoreClearRunner(
            IGameScoreWriter writer,
            INotificationSink notifications,
            IPluginLog log)
        {
            this.writer = writer ?? throw new ArgumentNullException(nameof(writer));
            this.notifications = notifications ?? throw new ArgumentNullException(nameof(notifications));
            this.log = log ?? throw new ArgumentNullException(nameof(log));
        }

        public static string FormatCompletionMessage(ClearSummary summary)
        {
            if (summary == null)
            {
                throw new ArgumentNullException(nameof(summary));
            }

            var message =
                $"Cleared Critic and Community scores for {summary.Cleared} of {summary.Total} games " +
                "that were not fetched from Metacritic.";
            if (summary.Failed > 0)
            {
                message += $" {summary.Failed} games could not be updated.";
            }

            return message;
        }

        public Task<ClearSummary> RunAsync(
            IReadOnlyList<GameScoreTarget> games,
            CancellationToken cancellationToken)
        {
            if (games == null)
            {
                throw new ArgumentNullException(nameof(games));
            }

            var targets = SyncTargets.WithNonMetacriticScores(games);
            var summary = new ClearSummary { Total = targets.Count };

            notifications.Remove(NotificationId);
            if (targets.Count == 0)
            {
                notifications.Show(NotificationId, NoScoresMessage, NotificationSeverity.Info);
                log.Info(NoScoresMessage);
                return Task.FromResult(summary);
            }

            try
            {
                for (var index = 0; index < targets.Count; index++)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    var game = targets[index];
                    try
                    {
                        if (writer.UpdateScores(game.Id, null, null))
                        {
                            summary.Cleared++;
                        }
                    }
                    catch (Exception exception)
                    {
                        summary.Failed++;
                        log.Error(exception, $"Could not clear Metacritic scores for '{game.Name}'.");
                    }

                    summary.Processed++;
                }
            }
            catch (OperationCanceledException)
            {
                summary.Stopped = true;
                summary.ErrorMessage = "Clearing scores was cancelled.";
                log.Info("Clearing scores not fetched from Metacritic was cancelled.");
            }

            if (summary.Stopped)
            {
                var message = $"Metacritic score clearing stopped: {summary.ErrorMessage}";
                log.Warn(message);
                notifications.Show(NotificationId, message, NotificationSeverity.Error);
            }
            else
            {
                var message = FormatCompletionMessage(summary);
                log.Info(message);
                notifications.Show(NotificationId, message, NotificationSeverity.Info);
            }

            return Task.FromResult(summary);
        }
    }
}
