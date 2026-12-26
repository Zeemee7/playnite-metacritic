using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using MetacriticScore.Core;
using Playnite.SDK;

namespace MetacriticScore.Plugin.Settings
{
    public sealed class PlatformChoice
    {
        public PlatformChoice(string? id, string label)
        {
            Id = id;
            Label = label;
        }

        public string? Id { get; }

        public string Label { get; }
    }

    public sealed class PlatformMappingRow : ObservableObject
    {
        private readonly IReadOnlyList<PlatformChoice> choices;
        private PlatformChoice selectedChoice;

        public PlatformMappingRow(
            string playnitePlatform,
            IReadOnlyList<PlatformChoice> choices,
            string? selectedPlatformId)
        {
            PlaynitePlatform = playnitePlatform;
            this.choices = choices;
            selectedChoice = FindChoice(choices, selectedPlatformId) ?? choices[0];
        }

        public string PlaynitePlatform { get; }

        public IReadOnlyList<PlatformChoice> Choices => choices;

        public PlatformChoice SelectedChoice
        {
            get => selectedChoice;
            set
            {
                if (value == null || ReferenceEquals(selectedChoice, value))
                {
                    return;
                }

                selectedChoice = value;
                OnPropertyChanged();
            }
        }

        public string? SelectedPlatformId => SelectedChoice.Id;

        private static PlatformChoice? FindChoice(IReadOnlyList<PlatformChoice> choices, string? id)
        {
            if (string.IsNullOrWhiteSpace(id))
            {
                return choices.FirstOrDefault(choice => choice.Id == null);
            }

            return choices.FirstOrDefault(
                choice => string.Equals(choice.Id, id!.Trim(), StringComparison.OrdinalIgnoreCase));
        }
    }

    public sealed class PluginSettingsViewModel : ObservableObject, ISettings
    {
        private readonly MetacriticScorePlugin plugin;
        private readonly IReadOnlyList<PlatformChoice> defaultPlatformChoices;
        private PluginSettings editingClone;
        private PluginSettings settings;
        private PlatformChoice selectedDefaultChoice;

        public PluginSettingsViewModel(MetacriticScorePlugin plugin)
        {
            this.plugin = plugin;
            var saved = plugin.LoadPluginSettings<PluginSettings>();
            settings = saved ?? new PluginSettings();
            if (settings.PlatformMappings == null)
            {
                settings.PlatformMappings = new List<PlatformMapping>();
            }

            defaultPlatformChoices = CreateChoices(
                "None (Metacritic's default game page)",
                settings.DefaultMetacriticPlatform);
            selectedDefaultChoice = FindChoice(defaultPlatformChoices, settings.DefaultMetacriticPlatform)
                ?? defaultPlatformChoices[0];
            editingClone = settings.Clone();

            RefreshPlatformMappings();
        }

        public PluginSettings Settings
        {
            get => settings;
            set
            {
                settings = value;
                OnPropertyChanged();
                selectedDefaultChoice = FindChoice(defaultPlatformChoices, settings.DefaultMetacriticPlatform)
                    ?? defaultPlatformChoices[0];
                OnPropertyChanged(nameof(SelectedDefaultChoice));
            }
        }

        public ObservableCollection<PlatformMappingRow> PlatformMappings { get; } =
            new ObservableCollection<PlatformMappingRow>();

        public IReadOnlyList<PlatformChoice> DefaultPlatformChoices => defaultPlatformChoices;

        public PlatformChoice SelectedDefaultChoice
        {
            get => selectedDefaultChoice;
            set
            {
                if (value == null || ReferenceEquals(selectedDefaultChoice, value))
                {
                    return;
                }

                selectedDefaultChoice = value;
                Settings.DefaultMetacriticPlatform = value.Id;
                OnPropertyChanged();
            }
        }

        public void BeginEdit()
        {
            RefreshPlatformMappings();
            editingClone = Settings.Clone();
        }

        public void CancelEdit()
        {
            Settings = editingClone.Clone();
            RefreshPlatformMappings();
        }

        public void EndEdit()
        {
            ApplyPlatformMappingsToSettings();
            plugin.SavePluginSettings(Settings);
            plugin.OnSettingsSaved();
        }

        public bool VerifySettings(out List<string> errors)
        {
            ApplyPlatformMappingsToSettings();
            errors = Settings.Validate();
            return errors.Count == 0;
        }

        public void MoveMapping(PlatformMappingRow row, int offset)
        {
            var index = PlatformMappings.IndexOf(row);
            var newIndex = index + offset;
            if (index < 0 || newIndex < 0 || newIndex >= PlatformMappings.Count)
            {
                return;
            }

            PlatformMappings.Move(index, newIndex);
        }

        private void RefreshPlatformMappings()
        {
            PlatformMappings.Clear();
            var libraryPlatforms = plugin.GetLibraryPlatformNames();
            var canonicalNames = libraryPlatforms.ToDictionary(
                name => name,
                name => name,
                StringComparer.OrdinalIgnoreCase);
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            if (Settings.PlatformMappings != null)
            {
                foreach (var mapping in Settings.PlatformMappings)
                {
                    if (mapping == null || string.IsNullOrWhiteSpace(mapping.PlaynitePlatform))
                    {
                        continue;
                    }

                    var savedName = mapping.PlaynitePlatform.Trim();
                    if (!canonicalNames.TryGetValue(savedName, out var canonicalName) || !seen.Add(canonicalName))
                    {
                        continue;
                    }

                    PlatformMappings.Add(CreateRow(canonicalName, mapping.MetacriticPlatform));
                }
            }

            foreach (var platformName in libraryPlatforms)
            {
                if (seen.Add(platformName))
                {
                    PlatformMappings.Add(CreateRow(platformName, null));
                }
            }
        }

        private PlatformMappingRow CreateRow(string playnitePlatform, string? selectedPlatformId)
        {
            return new PlatformMappingRow(
                playnitePlatform,
                CreateChoices("Unmapped", selectedPlatformId),
                selectedPlatformId);
        }

        private static IReadOnlyList<PlatformChoice> CreateChoices(string noneLabel, string? currentId)
        {
            var choices = new List<PlatformChoice> { new PlatformChoice(null, noneLabel) };
            var seenIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var id in MetacriticPlatform.KnownPlatformIds)
            {
                if (seenIds.Add(id))
                {
                    choices.Add(new PlatformChoice(id, id));
                }
            }

            if (!string.IsNullOrWhiteSpace(currentId))
            {
                var normalizedId = currentId!.Trim().ToLowerInvariant();
                if (MetacriticPlatform.IsValidPlatformId(normalizedId) && seenIds.Add(normalizedId))
                {
                    choices.Add(new PlatformChoice(normalizedId, normalizedId));
                }
            }

            return choices;
        }

        private static PlatformChoice? FindChoice(IReadOnlyList<PlatformChoice> choices, string? id)
        {
            if (string.IsNullOrWhiteSpace(id))
            {
                return choices.FirstOrDefault(choice => choice.Id == null);
            }

            var normalizedId = id!.Trim().ToLowerInvariant();
            return choices.FirstOrDefault(
                choice => string.Equals(choice.Id, normalizedId, StringComparison.OrdinalIgnoreCase));
        }

        private void ApplyPlatformMappingsToSettings()
        {
            var mappings = new List<PlatformMapping>(PlatformMappings.Count);
            foreach (var row in PlatformMappings)
            {
                mappings.Add(new PlatformMapping
                {
                    PlaynitePlatform = row.PlaynitePlatform,
                    MetacriticPlatform = row.SelectedPlatformId
                });
            }

            Settings.PlatformMappings = mappings;
        }
    }
}
