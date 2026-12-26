using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace MetacriticScore.Core
{
    public sealed class LinkRemoveSummary
    {
        public int Total { get; set; }

        public int Processed { get; set; }

        public int Removed { get; set; }

        public int Failed { get; set; }

        public bool Stopped { get; set; }

        public string? ErrorMessage { get; set; }
    }

    /// <summary>
    /// Removes Metacritic links from all games that have one, keeping other links and scores.
    /// </summary>
    public sealed class LinkRemoveRunner
    {
        public const string NotificationId = "metacritic-score-remove-links";
        public const string NoLinksMessage = "There are no Metacritic links to remove.";

        private readonly IGameLinkWriter linkWriter;
        private readonly INotificationSink notifications;
        private readonly IPluginLog log;

        public LinkRemoveRunner(
            IGameLinkWriter linkWriter,
            INotificationSink notifications,
            IPluginLog log)
        {
            this.linkWriter = linkWriter ?? throw new ArgumentNullException(nameof(linkWriter));
            this.notifications = notifications ?? throw new ArgumentNullException(nameof(notifications));
            this.log = log ?? throw new ArgumentNullException(nameof(log));
        }

        public static string FormatCompletionMessage(LinkRemoveSummary summary)
        {
            if (summary == null)
            {
                throw new ArgumentNullException(nameof(summary));
            }

            var message = $"Removed Metacritic links from {summary.Removed} of {summary.Total} games.";
            if (summary.Failed > 0)
            {
                message += $" {summary.Failed} games could not be updated.";
            }

            return message;
        }

        public Task<LinkRemoveSummary> RunAsync(
            IReadOnlyList<GameScoreTarget> games,
            CancellationToken cancellationToken)
        {
            if (games == null)
            {
                throw new ArgumentNullException(nameof(games));
            }

            var targets = SyncTargets.WithMetacriticLinks(games);
            var summary = new LinkRemoveSummary { Total = targets.Count };

            notifications.Remove(NotificationId);
            if (targets.Count == 0)
            {
                notifications.Show(NotificationId, NoLinksMessage, NotificationSeverity.Info);
                log.Info(NoLinksMessage);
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
                        if (linkWriter.RemoveMetacriticLinks(game.Id))
                        {
                            summary.Removed++;
                        }
                    }
                    catch (Exception exception)
                    {
                        summary.Failed++;
                        log.Error(exception, $"Could not remove Metacritic links from '{game.Name}'.");
                    }

                    summary.Processed++;
                }
            }
            catch (OperationCanceledException)
            {
                summary.Stopped = true;
                summary.ErrorMessage = "Removing Metacritic links was cancelled.";
                log.Info("Removing Metacritic links was cancelled.");
            }

            if (summary.Stopped)
            {
                var message = $"Removing Metacritic links stopped: {summary.ErrorMessage}";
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
