using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using MetacriticScore.Core;
using MetacriticScore.Plugin.Adapters;
using MetacriticScore.Plugin.Settings;
using Playnite.SDK;
using Playnite.SDK.Events;
using Playnite.SDK.Models;
using Playnite.SDK.Plugins;

namespace MetacriticScore.Plugin
{
    public sealed class MetacriticScorePlugin : MetadataPlugin
    {
        private const string MenuSectionName = "Metacritic Score";
        private static readonly ILogger logger = LogManager.GetLogger();
        private static readonly Guid PluginId = new Guid("6f0d7a52-3c1e-4b8a-9d2f-5a6b7c8d9e0f");

        private readonly IPluginLog log;
        private readonly PlayniteNotificationSink notificationSink;
        private readonly PluginSettingsViewModel settingsViewModel;
        private readonly MetacriticClient metacriticClient;
        private readonly MetacriticScoreService scoreService;
        private readonly PlayniteStatusBarProgress progress;
        private readonly PlayniteGameScoreWriter scoreWriter;
        private int syncInProgress;

        public MetacriticScorePlugin(IPlayniteAPI playniteApi) : base(playniteApi)
        {
            log = new PlayniteLog(logger);
            log.Info("Metacritic Score plugin loaded.");

            Properties = new MetadataPluginProperties
            {
                HasSettings = true
            };

            settingsViewModel = new PluginSettingsViewModel(this);
            notificationSink = new PlayniteNotificationSink(playniteApi.Notifications, OpenPluginSettings);
            scoreWriter = new PlayniteGameScoreWriter(playniteApi, log);
            progress = new PlayniteStatusBarProgress(playniteApi, log);

            var handler = new HttpClientHandler
            {
                AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate
            };
            var httpClient = new HttpClient(handler)
            {
                Timeout = TimeSpan.FromSeconds(30)
            };
            metacriticClient = new MetacriticClient(httpClient, log);

            var cachePath = Path.Combine(GetPluginUserDataPath(), "score-cache.json");
            var cache = new ScoreCache(cachePath, log);
            scoreService = new MetacriticScoreService(metacriticClient, cache, log);
        }

        public override Guid Id => PluginId;

        public override string Name => "Metacritic Score";

        public override List<MetadataField> SupportedFields { get; } = new List<MetadataField>
        {
            MetadataField.CriticScore,
            MetadataField.CommunityScore,
            MetadataField.Links
        };

        public override OnDemandMetadataProvider GetMetadataProvider(MetadataRequestOptions options)
        {
            return new MetacriticScoreProvider(
                options,
                scoreService,
                settingsViewModel.Settings,
                notificationSink,
                log,
                GetPlatformNames);
        }

        public override ISettings GetSettings(bool firstRunSettings)
        {
            return settingsViewModel;
        }

        public override UserControl GetSettingsView(bool firstRunSettings)
        {
            return new MetacriticScoreSettingsView();
        }

        public override void OnApplicationStarted(OnApplicationStartedEventArgs args)
        {
            if (!settingsViewModel.Settings.OnlineLookupEnabled)
            {
                ShowDisabledSettingsNotification();
            }
        }

        public override IEnumerable<MainMenuItem> GetMainMenuItems(GetMainMenuItemsArgs args)
        {
            yield return new MainMenuItem
            {
                Description = "Sync Metacritic scores for all games",
                MenuSection = "@" + MenuSectionName,
                Action = _ => StartSync(PlayniteApi.Database.Games.ToList())
            };

            yield return new MainMenuItem
            {
                Description = "Sync Metacritic scores for games matching the current filter",
                MenuSection = "@" + MenuSectionName,
                Action = _ => StartSync(PlayniteApi.MainView.FilteredGames?.ToList() ?? new List<Game>())
            };

            yield return new MainMenuItem
            {
                Description = "Sync Metacritic scores for games with missing Metacritic scores",
                MenuSection = "@" + MenuSectionName,
                Action = _ => StartSyncTargets(
                    SyncTargets.WithMissingScores(PlayniteApi.Database.Games.Select(ToTarget)))
            };

            yield return new MainMenuItem
            {
                Description = "Clear Critic and Community scores not fetched from Metacritic",
                MenuSection = "@" + MenuSectionName,
                Action = _ => StartClearNonMetacriticScores()
            };

            yield return new MainMenuItem
            {
                Description = "Remove Metacritic links from all games",
                MenuSection = "@" + MenuSectionName,
                Action = _ => StartRemoveMetacriticLinks()
            };
        }

        public override IEnumerable<GameMenuItem> GetGameMenuItems(GetGameMenuItemsArgs args)
        {
            yield return new GameMenuItem
            {
                Description = "Sync Metacritic scores",
                MenuSection = MenuSectionName,
                Action = menuArgs => StartSync(menuArgs.Games ?? new List<Game>())
            };
        }

        public override void Dispose()
        {
            metacriticClient.Dispose();
            base.Dispose();
        }

        internal void OnSettingsSaved()
        {
            if (settingsViewModel.Settings.OnlineLookupEnabled)
            {
                notificationSink.Remove(ScoreSyncRunner.SettingsNotificationId);
                log.Info("Plugin settings saved; online lookups are enabled.");
            }
            else
            {
                log.Info("Plugin settings saved; online lookups are disabled.");
                ShowDisabledSettingsNotification();
            }
        }

        private void ShowDisabledSettingsNotification()
        {
            notificationSink.Show(
                ScoreSyncRunner.SettingsNotificationId,
                ScoreSyncRunner.DisabledMessage,
                NotificationSeverity.Info,
                NotificationAction.OpenPluginSettings);
        }

        private void OpenPluginSettings()
        {
            try
            {
                OpenSettingsView();
            }
            catch (Exception exception)
            {
                log.Warn($"Could not open plugin settings: {exception.Message}");
            }
        }

        private GameScoreTarget ToTarget(Game game)
        {
            return new GameScoreTarget(
                game.Id.ToString(),
                game.Name ?? string.Empty,
                game.Links?.Select(link => link.Url),
                game.CriticScore,
                game.CommunityScore,
                GetPlatformNames(game));
        }

        internal IReadOnlyList<string> GetLibraryPlatformNames()
        {
            return PlayniteApi.Database.Games
                .Where(game => game != null)
                .SelectMany(GetPlatformNames)
                .Where(name => !string.IsNullOrWhiteSpace(name))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(name => name, StringComparer.OrdinalIgnoreCase)
                .ToList();
        }

        private IEnumerable<string> GetPlatformNames(Game game)
        {
            if (game.Platforms != null && game.Platforms.Count > 0)
            {
                return game.Platforms
                    .Where(platform => platform != null && !string.IsNullOrWhiteSpace(platform.Name))
                    .Select(platform => platform.Name);
            }

            if (game.PlatformIds == null || game.PlatformIds.Count == 0)
            {
                return Enumerable.Empty<string>();
            }

            var names = new List<string>(game.PlatformIds.Count);
            foreach (var platformId in game.PlatformIds)
            {
                var platform = PlayniteApi.Database.Platforms.Get(platformId);
                if (platform != null && !string.IsNullOrWhiteSpace(platform.Name))
                {
                    names.Add(platform.Name);
                }
            }

            return names;
        }

        private void StartSync(IEnumerable<Game> games)
        {
            StartSyncTargets(games
                .Where(game => game != null)
                .Select(ToTarget)
                .ToList());
        }

        private void StartSyncTargets(IReadOnlyList<GameScoreTarget> targets)
        {
            var settings = settingsViewModel.Settings;
            if (!settings.OnlineLookupEnabled)
            {
                log.Info("Score synchronization requested while online lookups are disabled.");
                notificationSink.Show(
                    ScoreSyncRunner.SyncNotificationId,
                    ScoreSyncRunner.DisabledMessage,
                    NotificationSeverity.Error,
                    NotificationAction.OpenPluginSettings);
                return;
            }

            if (Interlocked.CompareExchange(ref syncInProgress, 1, 0) != 0)
            {
                notificationSink.Show(
                    ScoreSyncRunner.SyncNotificationId,
                    "A Metacritic score synchronization is already running.",
                    NotificationSeverity.Info);
                return;
            }

            if (SyncTargets.RequiresConfirmation(targets.Count) && !ConfirmLargeSync(targets.Count))
            {
                log.Info($"Metacritic score synchronization for {targets.Count} games was cancelled by the user.");
                Interlocked.Exchange(ref syncInProgress, 0);
                return;
            }

            Task.Run(async () =>
            {
                try
                {
                    var runner = new ScoreSyncRunner(scoreService, scoreWriter, progress, notificationSink, log, scoreWriter);
                    await runner.RunAsync(targets, settings, CancellationToken.None).ConfigureAwait(false);
                }
                catch (Exception exception)
                {
                    log.Error(exception, "Metacritic score synchronization failed unexpectedly.");
                    progress.Stop();
                    notificationSink.Show(
                        ScoreSyncRunner.SyncNotificationId,
                        $"Metacritic Score: Synchronization failed: {exception.Message}",
                        NotificationSeverity.Error);
                }
                finally
                {
                    Interlocked.Exchange(ref syncInProgress, 0);
                }
            });
        }

        private bool ConfirmLargeSync(int gameCount)
        {
            try
            {
                var result = PlayniteApi.Dialogs.ShowMessage(
                    SyncTargets.FormatConfirmationMessage(gameCount),
                    "Metacritic Score",
                    MessageBoxButton.YesNo,
                    MessageBoxImage.Question);
                return result == MessageBoxResult.Yes;
            }
            catch (Exception exception)
            {
                log.Warn($"Could not show Metacritic score confirmation dialog: {exception.Message}");
                return false;
            }
        }

        private void StartClearNonMetacriticScores()
        {
            var targets = PlayniteApi.Database.Games
                .Select(ToTarget)
                .ToList();
            var affectedCount = SyncTargets.WithNonMetacriticScores(targets).Count;

            if (affectedCount == 0)
            {
                notificationSink.Remove(ScoreClearRunner.NotificationId);
                notificationSink.Show(
                    ScoreClearRunner.NotificationId,
                    ScoreClearRunner.NoScoresMessage,
                    NotificationSeverity.Info);
                log.Info(ScoreClearRunner.NoScoresMessage);
                return;
            }

            if (Interlocked.CompareExchange(ref syncInProgress, 1, 0) != 0)
            {
                notificationSink.Show(
                    ScoreSyncRunner.SyncNotificationId,
                    "A Metacritic Score operation is already running.",
                    NotificationSeverity.Info);
                return;
            }

            if (!ConfirmClearScores(affectedCount))
            {
                log.Info($"Clearing scores not fetched from Metacritic for {affectedCount} games was cancelled by the user.");
                Interlocked.Exchange(ref syncInProgress, 0);
                return;
            }

            Task.Run(async () =>
            {
                try
                {
                    var runner = new ScoreClearRunner(scoreWriter, notificationSink, log);
                    await runner.RunAsync(targets, CancellationToken.None).ConfigureAwait(false);
                }
                catch (Exception exception)
                {
                    log.Error(exception, "Clearing scores not fetched from Metacritic failed unexpectedly.");
                    notificationSink.Show(
                        ScoreClearRunner.NotificationId,
                        $"Metacritic Score: Clearing scores failed: {exception.Message}",
                        NotificationSeverity.Error);
                }
                finally
                {
                    Interlocked.Exchange(ref syncInProgress, 0);
                }
            });
        }

        private bool ConfirmClearScores(int gameCount)
        {
            try
            {
                var result = PlayniteApi.Dialogs.ShowMessage(
                    SyncTargets.FormatClearConfirmationMessage(gameCount),
                    "Metacritic Score",
                    MessageBoxButton.YesNo,
                    MessageBoxImage.Warning);
                return result == MessageBoxResult.Yes;
            }
            catch (Exception exception)
            {
                log.Warn($"Could not show Metacritic score clearing confirmation dialog: {exception.Message}");
                return false;
            }
        }

        private void StartRemoveMetacriticLinks()
        {
            var targets = PlayniteApi.Database.Games
                .Select(ToTarget)
                .ToList();
            var affectedCount = SyncTargets.WithMetacriticLinks(targets).Count;

            if (affectedCount == 0)
            {
                notificationSink.Remove(LinkRemoveRunner.NotificationId);
                notificationSink.Show(
                    LinkRemoveRunner.NotificationId,
                    LinkRemoveRunner.NoLinksMessage,
                    NotificationSeverity.Info);
                log.Info(LinkRemoveRunner.NoLinksMessage);
                return;
            }

            if (Interlocked.CompareExchange(ref syncInProgress, 1, 0) != 0)
            {
                notificationSink.Show(
                    ScoreSyncRunner.SyncNotificationId,
                    "A Metacritic Score operation is already running.",
                    NotificationSeverity.Info);
                return;
            }

            if (!ConfirmRemoveLinks(affectedCount))
            {
                log.Info($"Removing Metacritic links from {affectedCount} games was cancelled by the user.");
                Interlocked.Exchange(ref syncInProgress, 0);
                return;
            }

            Task.Run(async () =>
            {
                try
                {
                    var runner = new LinkRemoveRunner(scoreWriter, notificationSink, log);
                    await runner.RunAsync(targets, CancellationToken.None).ConfigureAwait(false);
                }
                catch (Exception exception)
                {
                    log.Error(exception, "Removing Metacritic links failed unexpectedly.");
                    notificationSink.Show(
                        LinkRemoveRunner.NotificationId,
                        $"Metacritic Score: Removing Metacritic links failed: {exception.Message}",
                        NotificationSeverity.Error);
                }
                finally
                {
                    Interlocked.Exchange(ref syncInProgress, 0);
                }
            });
        }

        private bool ConfirmRemoveLinks(int gameCount)
        {
            try
            {
                var result = PlayniteApi.Dialogs.ShowMessage(
                    SyncTargets.FormatRemoveLinksConfirmationMessage(gameCount),
                    "Metacritic Score",
                    MessageBoxButton.YesNo,
                    MessageBoxImage.Warning);
                return result == MessageBoxResult.Yes;
            }
            catch (Exception exception)
            {
                log.Warn($"Could not show Metacritic link removal confirmation dialog: {exception.Message}");
                return false;
            }
        }
    }
}
