using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Text;
using System.Text.RegularExpressions;

namespace MetacriticScore.Core
{
    /// <summary>
    /// Provides known Metacritic platform identifiers, page platform marker normalization
    /// and configuration-driven platform resolution for lookups.
    /// </summary>
    public static class MetacriticPlatform
    {
        private static readonly Regex ValidPlatformPattern =
            new Regex("^[a-z0-9]+(?:-[a-z0-9]+)*$", RegexOptions.Compiled);

        /// <summary>
        /// Gets the built-in list of known Metacritic platform identifiers offered in the settings UI.
        /// </summary>
        public static IReadOnlyList<string> KnownPlatformIds { get; } = new ReadOnlyCollection<string>(
            new[]
            {
                "pc",
                "mac",
                "linux",
                "playstation-5",
                "playstation-4",
                "playstation-3",
                "playstation-2",
                "playstation",
                "playstation-vita",
                "psp",
                "xbox-series-x",
                "xbox-one",
                "xbox-360",
                "xbox",
                "nintendo-switch",
                "nintendo-switch-2",
                "wii-u",
                "wii",
                "gamecube",
                "nintendo-64",
                "game-boy-advance",
                "nintendo-ds",
                "nintendo-3ds",
                "virtual-boy",
                "ios-iphoneipad",
                "android",
                "stadia",
                "meta-quest-3",
                "meta-quest-2",
                "meta-quest",
                "dreamcast",
                "game-gear",
                "sega-genesis",
                "sega-saturn",
                "playdate",
                "browser"
            });

        public static bool IsValidPlatformId(string? platform)
        {
            return !string.IsNullOrEmpty(platform) && ValidPlatformPattern.IsMatch(platform!);
        }

        /// <summary>
        /// Resolves the Metacritic platform for a game using the configured mapping: an
        /// explicit platform in an attached Metacritic link wins, otherwise the highest-priority
        /// mapped Playnite platform of the game is used, otherwise the configured default
        /// (or the platformless default page when the default is none).
        /// </summary>
        public static string? ResolvePlatform(GameScoreTarget game, PluginSettings settings)
        {
            if (game == null)
            {
                throw new ArgumentNullException(nameof(game));
            }

            if (settings == null)
            {
                throw new ArgumentNullException(nameof(settings));
            }

            foreach (var link in game.Links)
            {
                if (MetacriticSlug.TryExtractPlatformFromUrl(link, out var linkPlatform))
                {
                    return linkPlatform;
                }
            }

            if (settings.PlatformMappings != null)
            {
                foreach (var mapping in settings.PlatformMappings)
                {
                    if (mapping == null || string.IsNullOrWhiteSpace(mapping.PlaynitePlatform))
                    {
                        continue;
                    }

                    var mappedPlatform = NormalizeConfiguredPlatformId(mapping.MetacriticPlatform);
                    if (mappedPlatform == null || !GameHasPlatform(game, mapping.PlaynitePlatform))
                    {
                        continue;
                    }

                    return mappedPlatform;
                }
            }

            return NormalizeConfiguredPlatformId(settings.DefaultMetacriticPlatform);
        }

        internal static string? NormalizePagePlatformMarker(string? marker)
        {
            var slug = SlugifyPlatformMarker(marker);
            if (slug == null)
            {
                return null;
            }

            foreach (var known in KnownPlatformIds)
            {
                if (string.Equals(known, slug, StringComparison.OrdinalIgnoreCase))
                {
                    return known;
                }
            }

            var compactSlug = slug.Replace("-", string.Empty);
            foreach (var known in KnownPlatformIds)
            {
                if (string.Equals(
                    known.Replace("-", string.Empty),
                    compactSlug,
                    StringComparison.OrdinalIgnoreCase))
                {
                    return known;
                }
            }

            return IsValidPlatformId(slug) ? slug : null;
        }

        private static bool GameHasPlatform(GameScoreTarget game, string configuredPlatform)
        {
            var normalizedConfigured = configuredPlatform.Trim();
            foreach (var gamePlatform in game.Platforms)
            {
                if (string.Equals(gamePlatform.Trim(), normalizedConfigured, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }

            return false;
        }

        private static string? NormalizeConfiguredPlatformId(string? value)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                return null;
            }

            var normalized = value!.Trim().ToLowerInvariant();
            return IsValidPlatformId(normalized) ? normalized : null;
        }

        private static string? SlugifyPlatformMarker(string? marker)
        {
            if (string.IsNullOrWhiteSpace(marker))
            {
                return null;
            }

            var builder = new StringBuilder(marker!.Length);
            var lastWasHyphen = false;
            foreach (var rawCharacter in marker.Trim())
            {
                var character = rawCharacter == '\u00A0' ? ' ' : rawCharacter;
                var lower = char.ToLowerInvariant(character);
                if ((lower >= 'a' && lower <= 'z') || (lower >= '0' && lower <= '9'))
                {
                    builder.Append(lower);
                    lastWasHyphen = false;
                }
                else if (!lastWasHyphen && builder.Length > 0)
                {
                    builder.Append('-');
                    lastWasHyphen = true;
                }
            }

            var slug = builder.ToString().Trim('-');
            return IsValidPlatformId(slug) ? slug : null;
        }
    }
}
