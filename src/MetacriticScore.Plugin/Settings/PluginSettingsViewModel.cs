using System.Collections.Generic;
using MetacriticScore.Core;
using Playnite.SDK;

namespace MetacriticScore.Plugin.Settings
{
    public sealed class PluginSettingsViewModel : ObservableObject, ISettings
    {
        private readonly MetacriticScorePlugin plugin;
        private PluginSettings editingClone;
        private PluginSettings settings;

        public PluginSettingsViewModel(MetacriticScorePlugin plugin)
        {
            this.plugin = plugin;
            var saved = plugin.LoadPluginSettings<PluginSettings>();
            settings = saved ?? new PluginSettings();
            editingClone = settings.Clone();
        }

        public PluginSettings Settings
        {
            get => settings;
            set
            {
                settings = value;
                OnPropertyChanged();
            }
        }

        public void BeginEdit()
        {
            editingClone = Settings.Clone();
        }

        public void CancelEdit()
        {
            Settings = editingClone.Clone();
        }

        public void EndEdit()
        {
            plugin.SavePluginSettings(Settings);
            plugin.OnSettingsSaved();
        }

        public bool VerifySettings(out List<string> errors)
        {
            errors = Settings.Validate();
            return errors.Count == 0;
        }
    }
}
