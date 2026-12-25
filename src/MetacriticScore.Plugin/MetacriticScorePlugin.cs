using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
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
            MetadataField.CommunityScore
        };

        public override OnDemandMetadataProvider GetMetadataProvider(MetadataRequestOptions options)
        {
            return new MetacriticScoreProvider(
                options,
                scoreService,
                settingsViewModel.Settings,
                notificationSink,
                log);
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

        private void StartSync(IEnumerable<Game> games)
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

            var targets = games
                .Where(game => game != null)
                .Select(game => new GameScoreTarget(
                    game.Id.ToString(),
                    game.Name ?? string.Empty,
                    game.Links?.Select(link => link.Url)))
                .ToList();

            Task.Run(async () =>
            {
                try
                {
                    var runner = new ScoreSyncRunner(scoreService, scoreWriter, progress, notificationSink, log);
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
    }
}
