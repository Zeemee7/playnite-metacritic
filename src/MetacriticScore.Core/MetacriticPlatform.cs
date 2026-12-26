using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;

namespace MetacriticScore.Core
{
    /// <summary>
    /// Maps Playnite platform names and Metacritic page platform labels to Metacritic
    /// platform identifiers and resolves which platform a lookup should use.
    /// </summary>
    public static class MetacriticPlatform
    {
        private static readonly Regex ValidPlatformPattern =
            new Regex("^[a-z0-9]+(?:-[a-z0-9]+)*$", RegexOptions.Compiled);

        private static readonly Dictionary<string, string> PlatformAliases = CreateAliases();

        public static bool IsValidPlatformId(string? platform)
        {
            return !string.IsNullOrEmpty(platform) && ValidPlatformPattern.IsMatch(platform!);
        }

        /// <summary>
        /// Maps a Playnite platform name (including common aliases and vendor groups) to
        /// a Metacritic platform identifier.
        /// </summary>
        public static bool TryGetPlatformId(string? platformName, out string platformId)
        {
            platformId = string.Empty;
            var normalized = NormalizeName(platformName);
            if (normalized == null)
            {
                return false;
            }

            if (PlatformAliases.TryGetValue(normalized, out var mapped))
            {
                platformId = mapped;
                return true;
            }

            return false;
        }

        /// <summary>
        /// Resolves the Metacritic platform for a game: an explicit platform in an attached
        /// Metacritic link wins, otherwise the first mapped Playnite platform, otherwise none.
        /// </summary>
        public static string? ResolvePlatform(GameScoreTarget game)
        {
            if (game == null)
            {
                throw new ArgumentNullException(nameof(game));
            }

            foreach (var link in game.Links)
            {
                if (MetacriticSlug.TryExtractPlatformFromUrl(link, out var linkPlatform))
                {
                    return linkPlatform;
                }
            }

            foreach (var platformName in game.Platforms)
            {
                if (TryGetPlatformId(platformName, out var platformId))
                {
                    return platformId;
                }
            }

            return null;
        }

        internal static string? NormalizePagePlatformMarker(string? marker)
        {
            if (string.IsNullOrWhiteSpace(marker))
            {
                return null;
            }

            if (TryGetPlatformId(marker, out var mapped))
            {
                return mapped;
            }

            var normalized = NormalizeName(marker);
            if (normalized == null)
            {
                return null;
            }

            var builder = new StringBuilder(normalized.Length);
            var lastWasHyphen = false;
            foreach (var character in normalized)
            {
                if ((character >= 'a' && character <= 'z') ||
                    (character >= '0' && character <= '9'))
                {
                    builder.Append(character);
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

        private static string? NormalizeName(string? value)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                return null;
            }

            var builder = new StringBuilder(value!.Length);
            var previousSpace = false;
            foreach (var rawCharacter in value.Trim())
            {
                var character = rawCharacter == '\u00A0' ? ' ' : rawCharacter;
                if (char.IsWhiteSpace(character))
                {
                    if (!previousSpace)
                    {
                        builder.Append(' ');
                    }

                    previousSpace = true;
                    continue;
                }

                previousSpace = false;
                builder.Append(char.ToLowerInvariant(character));
            }

            var normalized = builder.ToString();
            return normalized.Length == 0 ? null : normalized;
        }

        private static Dictionary<string, string> CreateAliases()
        {
            var aliases = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

            Add(aliases, "pc", "PC", "PC (Windows)", "Windows", "Windows PC", "Microsoft Windows", "Windows 10", "Windows 11");
            Add(aliases, "mac", "Mac", "Macintosh", "macOS", "OS X", "PC (Mac)", "Mac OS");
            Add(aliases, "linux", "Linux", "PC (Linux)", "SteamOS", "Steam Deck");

            Add(aliases, "playstation-5", "PlayStation 5", "PS5", "Sony PlayStation 5", "PlayStation5");
            Add(aliases, "playstation-4", "PlayStation 4", "PS4", "Sony PlayStation 4", "PlayStation4");
            Add(aliases, "playstation-3", "PlayStation 3", "PS3", "Sony PlayStation 3", "PlayStation3");
            Add(aliases, "playstation-2", "PlayStation 2", "PS2", "Sony PlayStation 2", "PlayStation2");
            Add(aliases, "playstation", "PlayStation", "PlayStation 1", "PS1", "PSX", "Sony PlayStation");
            Add(aliases, "playstation-vita", "PlayStation Vita", "PS Vita", "PSVita", "PSV", "Sony PlayStation Vita");
            Add(aliases, "psp", "PSP", "PlayStation Portable", "Sony PSP");

            Add(
                aliases,
                "xbox-series-x",
                "Xbox Series X|S",
                "Xbox Series X/S",
                "Xbox Series X and S",
                "Xbox Series X",
                "Xbox Series S",
                "Xbox Series",
                "Microsoft Xbox Series X|S",
                "Microsoft Xbox Series X");
            Add(aliases, "xbox-one", "Xbox One", "XboxOne", "Xbox One X", "Xbox One S", "Microsoft Xbox One");
            Add(aliases, "xbox-360", "Xbox 360", "Xbox360", "Microsoft Xbox 360");
            Add(aliases, "xbox", "Xbox", "Xbox (Original)", "Xbox Original", "Microsoft Xbox");

            Add(aliases, "nintendo-switch", "Nintendo Switch", "Switch", "Nintendo Switch (Console)", "NSW");
            Add(aliases, "nintendo-switch-2", "Nintendo Switch 2", "Switch 2", "Nintendo Switch II", "NS2");
            Add(aliases, "wii-u", "Wii U", "WiiU", "Nintendo Wii U");
            Add(aliases, "wii", "Wii", "Nintendo Wii");
            Add(aliases, "gamecube", "GameCube", "Nintendo GameCube", "GC", "NGC");
            Add(aliases, "nintendo-64", "Nintendo 64", "N64");
            Add(aliases, "game-boy-advance", "Game Boy Advance", "GBA", "Nintendo Game Boy Advance");
            Add(aliases, "nintendo-ds", "Nintendo DS", "NDS", "DS");
            Add(aliases, "nintendo-3ds", "Nintendo 3DS", "3DS", "N3DS");
            Add(aliases, "virtual-boy", "Virtual Boy");

            Add(aliases, "ios-iphoneipad", "iOS", "iOS (iPhone/iPad)", "iPhone", "iPad", "iPhone/iPad", "Apple iOS");
            Add(aliases, "android", "Android", "Android OS", "Google Android");
            Add(aliases, "stadia", "Stadia", "Google Stadia");
            Add(aliases, "meta-quest-3", "Meta Quest 3", "Oculus Quest 3", "Quest 3");
            Add(aliases, "meta-quest-2", "Meta Quest 2", "Oculus Quest 2", "Quest 2");
            Add(aliases, "meta-quest", "Meta Quest", "Oculus Quest", "Quest");
            Add(aliases, "dreamcast", "Dreamcast", "Sega Dreamcast");
            Add(aliases, "game-gear", "Game Gear", "Sega Game Gear");
            Add(aliases, "sega-genesis", "Sega Genesis", "Genesis", "Mega Drive", "Sega Mega Drive");
            Add(aliases, "sega-saturn", "Sega Saturn", "Saturn");
            Add(aliases, "playdate", "Playdate");
            Add(aliases, "browser", "Browser", "Web");

            return aliases;
        }

        private static void Add(Dictionary<string, string> aliases, string platformId, params string[] names)
        {
            aliases[platformId] = platformId;
            foreach (var name in names)
            {
                var normalized = NormalizeName(name);
                if (normalized != null)
                {
                    aliases[normalized] = platformId;
                }
            }
        }
    }
}
