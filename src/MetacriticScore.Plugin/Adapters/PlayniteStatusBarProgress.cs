using System;
using System.Reflection;
using MetacriticScore.Core;
using Playnite.SDK;

namespace MetacriticScore.Plugin.Adapters
{
    /// <summary>
    /// Shows synchronization progress in Playnite's status bar. Playnite 10 does not expose a
    /// public status bar API, so this adapter sets the main view model's existing progress
    /// properties through reflection and degrades to a no-op if the layout ever changes.
    /// </summary>
    internal sealed class PlayniteStatusBarProgress : ISyncProgress
    {
        private readonly IPlayniteAPI api;
        private readonly IPluginLog log;
        private readonly object initLock = new object();
        private bool initialized;
        private object? mainModel;
        private PropertyInfo? progressStatusProperty;
        private PropertyInfo? progressValueProperty;
        private PropertyInfo? progressTotalProperty;
        private PropertyInfo? progressActiveProperty;

        public PlayniteStatusBarProgress(IPlayniteAPI api, IPluginLog log)
        {
            this.api = api ?? throw new ArgumentNullException(nameof(api));
            this.log = log ?? throw new ArgumentNullException(nameof(log));
        }

        public void Start(int total)
        {
            Post(() =>
            {
                if (!EnsureInitialized())
                {
                    return;
                }

                Set(progressTotalProperty, (double)total);
                Set(progressValueProperty, 0d);
                Set(progressStatusProperty, ScoreSyncRunner.FormatProgress(0, total));
                Set(progressActiveProperty, true);
            });
        }

        public void Report(int processed, int total)
        {
            Post(() =>
            {
                if (!EnsureInitialized())
                {
                    return;
                }

                Set(progressTotalProperty, (double)total);
                Set(progressValueProperty, (double)processed);
                Set(progressStatusProperty, ScoreSyncRunner.FormatProgress(processed, total));
                Set(progressActiveProperty, true);
            });
        }

        public void Stop()
        {
            Post(() =>
            {
                if (!EnsureInitialized())
                {
                    return;
                }

                Set(progressActiveProperty, false);
                Set(progressStatusProperty, string.Empty);
                Set(progressValueProperty, 0d);
                Set(progressTotalProperty, 0d);
            });
        }

        private void Post(Action action)
        {
            try
            {
                var dispatcher = api.MainView?.UIDispatcher;
                if (dispatcher != null && !dispatcher.CheckAccess())
                {
                    dispatcher.InvokeAsync(action);
                }
                else
                {
                    action();
                }
            }
            catch (Exception exception)
            {
                log.Warn($"Could not update Playnite's status bar: {exception.Message}");
            }
        }

        private bool EnsureInitialized()
        {
            if (initialized)
            {
                return mainModel != null;
            }

            lock (initLock)
            {
                if (initialized)
                {
                    return mainModel != null;
                }

                initialized = true;
                try
                {
                    var mainView = api.MainView;
                    if (mainView == null)
                    {
                        return false;
                    }

                    var field = mainView.GetType().GetField("mainModel", BindingFlags.Instance | BindingFlags.NonPublic);
                    mainModel = field?.GetValue(mainView);
                    if (mainModel == null)
                    {
                        log.Warn("Playnite's status bar is not accessible; synchronization progress will not be displayed.");
                        return false;
                    }

                    var modelType = mainModel.GetType();
                    progressStatusProperty = modelType.GetProperty("ProgressStatus", BindingFlags.Instance | BindingFlags.Public);
                    progressValueProperty = modelType.GetProperty("ProgressValue", BindingFlags.Instance | BindingFlags.Public);
                    progressTotalProperty = modelType.GetProperty("ProgressTotal", BindingFlags.Instance | BindingFlags.Public);
                    progressActiveProperty = modelType.GetProperty("ProgressActive", BindingFlags.Instance | BindingFlags.Public);

                    if (progressStatusProperty == null ||
                        progressValueProperty == null ||
                        progressTotalProperty == null ||
                        progressActiveProperty == null)
                    {
                        mainModel = null;
                        log.Warn("Playnite's status bar properties are not available; synchronization progress will not be displayed.");
                        return false;
                    }

                    return true;
                }
                catch (Exception exception)
                {
                    mainModel = null;
                    log.Warn($"Playnite's status bar is not accessible: {exception.Message}");
                    return false;
                }
            }
        }

        private void Set(PropertyInfo? property, object value)
        {
            if (mainModel == null || property == null || !property.CanWrite)
            {
                return;
            }

            property.SetValue(mainModel, value, null);
        }
    }
}
