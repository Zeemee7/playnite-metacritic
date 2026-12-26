using MetacriticScore.Core;
using Xunit;

namespace MetacriticScore.Core.Tests
{
    public class PluginSettingsTests
    {
        [Fact]
        public void NewSettings_DefaultPlatformIsNoneAndMappingsAreEmpty()
        {
            var settings = new PluginSettings();

            Assert.Null(settings.DefaultMetacriticPlatform);
            Assert.Empty(settings.PlatformMappings);
        }

        [Fact]
        public void Clone_DeepCopiesPlatformMappingsAndDefault()
        {
            var settings = new PluginSettings
            {
                DefaultMetacriticPlatform = "pc",
                PlatformMappings =
                {
                    new PlatformMapping { PlaynitePlatform = "PC (Windows)", MetacriticPlatform = "pc" }
                }
            };

            var clone = settings.Clone();
            clone.DefaultMetacriticPlatform = "playstation-5";
            clone.PlatformMappings[0].MetacriticPlatform = "playstation-5";
            clone.PlatformMappings.Add(
                new PlatformMapping { PlaynitePlatform = "PlayStation 5", MetacriticPlatform = "playstation-5" });

            Assert.Equal("pc", settings.DefaultMetacriticPlatform);
            var originalMapping = Assert.Single(settings.PlatformMappings);
            Assert.Equal("pc", originalMapping.MetacriticPlatform);
            Assert.Equal(2, clone.PlatformMappings.Count);
        }

        [Fact]
        public void Validate_AcceptsValidMappingsDefaultAndUnmappedEntries()
        {
            var settings = new PluginSettings
            {
                DefaultMetacriticPlatform = "nintendo-switch",
                PlatformMappings =
                {
                    new PlatformMapping { PlaynitePlatform = "PC (Windows)", MetacriticPlatform = "pc" },
                    new PlatformMapping { PlaynitePlatform = "Unknown Platform", MetacriticPlatform = null },
                    new PlatformMapping { PlaynitePlatform = "Future Platform", MetacriticPlatform = "future-platform" }
                }
            };

            Assert.Empty(settings.Validate());
        }

        [Fact]
        public void Validate_RejectsInvalidDefaultPlatform()
        {
            var settings = new PluginSettings { DefaultMetacriticPlatform = "not a platform" };

            Assert.Contains(settings.Validate(), error => error.Contains("Default platform"));
        }

        [Fact]
        public void Validate_RejectsInvalidMappedPlatform()
        {
            var settings = new PluginSettings
            {
                PlatformMappings =
                {
                    new PlatformMapping { PlaynitePlatform = "PC (Windows)", MetacriticPlatform = "not a platform" }
                }
            };

            Assert.Contains(settings.Validate(), error => error.Contains("Metacritic platform"));
        }

        [Fact]
        public void Validate_RejectsBlankAndDuplicatePlaynitePlatforms()
        {
            var settings = new PluginSettings
            {
                PlatformMappings =
                {
                    new PlatformMapping { PlaynitePlatform = " ", MetacriticPlatform = "pc" },
                    new PlatformMapping { PlaynitePlatform = "PC", MetacriticPlatform = "pc" },
                    new PlatformMapping { PlaynitePlatform = "pc", MetacriticPlatform = "mac" }
                }
            };

            var errors = settings.Validate();
            Assert.Contains(errors, error => error.Contains("must name a Playnite platform"));
            Assert.Contains(errors, error => error.Contains("mapped more than once"));
        }
    }
}
