using System;
using System.Collections.Concurrent;
using MetacriticScore.Core;
using Playnite.SDK;

namespace MetacriticScore.Plugin.Adapters
{
    /// <summary>
    /// Publishes messages through Playnite's bell notifications. It never opens dialogs.
    /// </summary>
    internal sealed class PlayniteNotificationSink : INotificationSink
    {
        private readonly INotificationsAPI notifications;
        private readonly Action openSettings;
        private readonly ConcurrentDictionary<string, string> lastMessages =
            new ConcurrentDictionary<string, string>(StringComparer.Ordinal);

        public PlayniteNotificationSink(INotificationsAPI notifications, Action openSettings)
        {
            this.notifications = notifications ?? throw new ArgumentNullException(nameof(notifications));
            this.openSettings = openSettings ?? throw new ArgumentNullException(nameof(openSettings));
        }

        public void Show(
            string id,
            string message,
            NotificationSeverity severity,
            NotificationAction action = NotificationAction.None)
        {
            if (lastMessages.TryGetValue(id, out var previous) && string.Equals(previous, message, StringComparison.Ordinal))
            {
                return;
            }

            lastMessages[id] = message;
            notifications.Remove(id);

            var type = severity == NotificationSeverity.Error ? NotificationType.Error : NotificationType.Info;
            if (action == NotificationAction.OpenPluginSettings)
            {
                notifications.Add(new NotificationMessage(id, message, type, openSettings));
            }
            else
            {
                notifications.Add(new NotificationMessage(id, message, type));
            }
        }

        public void Remove(string id)
        {
            lastMessages.TryRemove(id, out _);
            notifications.Remove(id);
        }
    }
}
