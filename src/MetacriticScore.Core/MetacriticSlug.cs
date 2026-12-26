using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace MetacriticScore.Core
{
    /// <summary>
    /// Resolves Metacritic game slugs without using Metacritic's search endpoint (which robots.txt disallows).
    /// Existing Metacritic links attached to a game take precedence over deriving a slug from the title.
    /// </summary>
    public static class MetacriticSlug
    {
        public const string SiteBaseUrl = "https://www.metacritic.com/";
        private const int MaxDerivedCandidates = 5;
        private const int MinConvertibleNumber = 1;
        private const int MaxConvertibleNumber = 50;

        private static readonly Regex ValidSlugPattern = new Regex("^[a-z0-9]+(?:-[a-z0-9]+)*$", RegexOptions.Compiled);
        private static readonly Regex HyphenRunPattern = new Regex("-+", RegexOptions.Compiled);
        private static readonly Regex RomanNumeralPattern = new Regex("^[ivxlcdm]+$", RegexOptions.Compiled);
        private static readonly Regex TrailingBracketPattern = new Regex(
            @"\s*[\(\[\{][^\)\]\}]*[\)\]\}]\s*$",
            RegexOptions.Compiled);

        private static readonly string[] EditionSuffixes =
        {
            "alpha version",
            "beta version",
            "demo version",
            "early access",
            "early access version",
            "original version",
            "original",
            "enhanced version",
            "enhanced",
            "gold edition",
            "deluxe edition",
            "ultimate edition",
            "definitive edition",
            "complete edition",
            "game of the year edition",
            "goty edition",
            "special edition",
            "collector's edition",
            "collectors edition",
            "director's cut",
            "directors cut",
            "remastered version",
            "remastered",
            "remaster",
            "anniversary edition",
            "hd edition",
            "hd remaster",
            "hd",
            "vr edition",
            "vr",
            "alpha",
            "beta",
            "demo",
            "trial",
            "classic version",
            "classic",
            "updated version"
        };

        private static readonly Regex TrailingQualifierPattern = new Regex(
            @"(?:\s*[-\u2013\u2014:]\s*|\s+)(?:" +
            string.Join("|", EditionSuffixes.OrderByDescending(s => s.Length).Select(Regex.Escape)) +
            @")\s*$",
            RegexOptions.IgnoreCase | RegexOptions.Compiled);

        public static string GetGameUrl(string slug, string? platform = null)
        {
            if (string.IsNullOrWhiteSpace(slug) || !ValidSlugPattern.IsMatch(slug))
            {
                throw new ArgumentException("A valid Metacritic game slug is required.", nameof(slug));
            }

            var url = SiteBaseUrl + "game/" + slug + "/";
            if (string.IsNullOrEmpty(platform))
            {
                return url;
            }

            if (!MetacriticPlatform.IsValidPlatformId(platform))
            {
                throw new ArgumentException("A valid Metacritic platform identifier is required.", nameof(platform));
            }

            return url + "?platform=" + Uri.EscapeDataString(platform!);
        }

        public static IReadOnlyList<string> GetCandidates(string? gameName, IEnumerable<string>? links = null)
        {
            var candidates = new List<string>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            if (links != null)
            {
                foreach (var link in links)
                {
                    if (TryExtractSlugFromUrl(link, out var linkSlug))
                    {
                        AddIfNew(candidates, seen, linkSlug);
                    }
                }
            }

            foreach (var slug in DeriveFromTitle(gameName))
            {
                AddIfNew(candidates, seen, slug);
            }

            return candidates;
        }

        public static IReadOnlyList<string> DeriveFromTitle(string? title)
        {
            if (string.IsNullOrWhiteSpace(title))
            {
                return Array.Empty<string>();
            }

            var results = new List<string>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            AddTitleStages(results, seen, title!);

            foreach (var variant in GetTrimmedTitleVariants(title!))
            {
                if (results.Count >= MaxDerivedCandidates)
                {
                    break;
                }

                AddTitleStages(results, seen, variant);
            }

            return results;
        }

        private static void AddTitleStages(List<string> results, HashSet<string> seen, string title)
        {
            var normalizedVariants = GetNormalizedTitleVariants(title);
            foreach (var slug in normalizedVariants)
            {
                AddDerivedCandidate(results, seen, slug);
            }

            foreach (var slug in normalizedVariants)
            {
                AddDerivedCandidate(results, seen, ConvertNumberTokens(slug));
            }
        }

        private static IReadOnlyList<string> GetNormalizedTitleVariants(string title)
        {
            var variants = new List<string>(2);
            var withAnd = Normalize(title, true);
            if (withAnd.Length > 0)
            {
                variants.Add(withAnd);
            }

            if (title.IndexOf('&') >= 0)
            {
                var withoutAnd = Normalize(title, false);
                if (withoutAnd.Length > 0 && !string.Equals(withoutAnd, withAnd, StringComparison.OrdinalIgnoreCase))
                {
                    variants.Add(withoutAnd);
                }
            }

            return variants;
        }

        private static void AddDerivedCandidate(List<string> results, HashSet<string> seen, string slug)
        {
            if (results.Count >= MaxDerivedCandidates)
            {
                return;
            }

            if (!string.IsNullOrEmpty(slug) && ValidSlugPattern.IsMatch(slug) && seen.Add(slug))
            {
                results.Add(slug);
            }
        }

        private static string ConvertNumberTokens(string slug)
        {
            var tokens = slug.Split('-');
            var changed = false;

            for (var index = 0; index < tokens.Length; index++)
            {
                var token = tokens[index];
                if (TryParseConvertibleArabicNumber(token, out var arabicValue))
                {
                    tokens[index] = ToRomanNumeral(arabicValue);
                    changed = true;
                }
                else if (RomanNumeralPattern.IsMatch(token) && TryParseRomanNumeral(token, out var romanValue))
                {
                    tokens[index] = romanValue.ToString(CultureInfo.InvariantCulture);
                    changed = true;
                }
            }

            return changed ? string.Join("-", tokens) : slug;
        }

        private static bool TryParseConvertibleArabicNumber(string token, out int value)
        {
            value = 0;
            if (token.Length == 0 || token[0] == '0')
            {
                return false;
            }

            foreach (var character in token)
            {
                if (character < '0' || character > '9')
                {
                    return false;
                }
            }

            if (!int.TryParse(token, NumberStyles.None, CultureInfo.InvariantCulture, out value))
            {
                value = 0;
                return false;
            }

            if (value < MinConvertibleNumber || value > MaxConvertibleNumber)
            {
                value = 0;
                return false;
            }

            return true;
        }

        private static bool TryParseRomanNumeral(string token, out int value)
        {
            value = 0;
            var total = 0;
            var previous = 0;

            for (var index = token.Length - 1; index >= 0; index--)
            {
                var current = RomanDigitValue(token[index]);
                if (current == 0)
                {
                    return false;
                }

                if (current < previous)
                {
                    total -= current;
                }
                else
                {
                    total += current;
                    previous = current;
                }
            }

            if (total < MinConvertibleNumber ||
                total > MaxConvertibleNumber ||
                !string.Equals(ToRomanNumeral(total), token, StringComparison.Ordinal))
            {
                return false;
            }

            value = total;
            return true;
        }

        private static int RomanDigitValue(char character)
        {
            switch (character)
            {
                case 'i':
                    return 1;
                case 'v':
                    return 5;
                case 'x':
                    return 10;
                case 'l':
                    return 50;
                case 'c':
                    return 100;
                case 'd':
                    return 500;
                case 'm':
                    return 1000;
                default:
                    return 0;
            }
        }

        private static string ToRomanNumeral(int value)
        {
            var builder = new StringBuilder(8);
            AppendRomanNumeral(builder, ref value, 50, "l");
            AppendRomanNumeral(builder, ref value, 40, "xl");
            AppendRomanNumeral(builder, ref value, 10, "x");
            AppendRomanNumeral(builder, ref value, 9, "ix");
            AppendRomanNumeral(builder, ref value, 5, "v");
            AppendRomanNumeral(builder, ref value, 4, "iv");
            AppendRomanNumeral(builder, ref value, 1, "i");
            return builder.ToString();
        }

        private static void AppendRomanNumeral(StringBuilder builder, ref int value, int amount, string numeral)
        {
            while (value >= amount)
            {
                builder.Append(numeral);
                value -= amount;
            }
        }

        private static IEnumerable<string> GetTrimmedTitleVariants(string title)
        {
            var current = title.Trim();
            for (var step = 0; step < 3; step++)
            {
                var next = TrailingBracketPattern.Replace(current, string.Empty).Trim();
                if (string.Equals(next, current, StringComparison.Ordinal))
                {
                    next = TrailingQualifierPattern.Replace(current, string.Empty).Trim();
                }

                if (next.Length == 0 || string.Equals(next, current, StringComparison.Ordinal))
                {
                    yield break;
                }

                current = next;
                yield return current;
            }
        }

        public static bool TryParseGameLink(string? url, out string slug, out string? platform)
        {
            slug = string.Empty;
            platform = null;
            if (string.IsNullOrWhiteSpace(url) || !Uri.TryCreate(url, UriKind.Absolute, out var uri))
            {
                return false;
            }

            if (!string.Equals(uri.Scheme, Uri.UriSchemeHttp, StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            var host = uri.Host;
            if (!string.Equals(host, "metacritic.com", StringComparison.OrdinalIgnoreCase) &&
                !host.EndsWith(".metacritic.com", StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            var segments = uri.AbsolutePath.Split(new[] { '/' }, StringSplitOptions.RemoveEmptyEntries);
            if (segments.Length < 2 || !string.Equals(segments[0], "game", StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            string candidate;
            string? platformFromPath = null;
            if (segments.Length >= 3 && IsGameSubPage(segments[2]))
            {
                candidate = segments[1];
            }
            else if (segments.Length >= 3)
            {
                // Legacy URLs such as /game/pc/balatro/ contain the platform between "game" and the slug.
                platformFromPath = NormalizePlatformToken(segments[1]);
                candidate = segments[2];
            }
            else
            {
                candidate = segments[1];
            }

            candidate = Uri.UnescapeDataString(candidate).ToLowerInvariant();
            if (!ValidSlugPattern.IsMatch(candidate))
            {
                return false;
            }

            slug = candidate;
            platform = ExtractPlatformFromQuery(uri.Query) ?? platformFromPath;
            return true;
        }

        public static bool TryExtractSlugFromUrl(string? url, out string slug)
        {
            return TryParseGameLink(url, out slug, out _);
        }

        public static bool TryExtractPlatformFromUrl(string? url, out string platform)
        {
            platform = string.Empty;
            if (TryParseGameLink(url, out _, out var parsedPlatform) && !string.IsNullOrEmpty(parsedPlatform))
            {
                platform = parsedPlatform!;
                return true;
            }

            return false;
        }

        private static string? ExtractPlatformFromQuery(string query)
        {
            if (string.IsNullOrEmpty(query))
            {
                return null;
            }

            var trimmed = query[0] == '?' ? query.Substring(1) : query;
            foreach (var pair in trimmed.Split('&'))
            {
                if (pair.Length == 0)
                {
                    continue;
                }

                var separatorIndex = pair.IndexOf('=');
                var key = separatorIndex >= 0 ? pair.Substring(0, separatorIndex) : pair;
                var value = separatorIndex >= 0 ? pair.Substring(separatorIndex + 1) : string.Empty;
                key = Uri.UnescapeDataString(key.Replace('+', ' ')).Trim();
                if (!string.Equals(key, "platform", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                var normalized = NormalizePlatformToken(value);
                if (normalized != null)
                {
                    return normalized;
                }
            }

            return null;
        }

        private static string? NormalizePlatformToken(string? value)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                return null;
            }

            var normalized = Uri.UnescapeDataString(value!.Replace('+', ' ')).Trim().ToLowerInvariant();
            return MetacriticPlatform.IsValidPlatformId(normalized) ? normalized : null;
        }

        private static bool IsGameSubPage(string segment)
        {
            return string.Equals(segment, "critic-reviews", StringComparison.OrdinalIgnoreCase) ||
                   string.Equals(segment, "user-reviews", StringComparison.OrdinalIgnoreCase) ||
                   string.Equals(segment, "details", StringComparison.OrdinalIgnoreCase) ||
                   string.Equals(segment, "credits", StringComparison.OrdinalIgnoreCase);
        }

        private static void AddIfNew(List<string> candidates, HashSet<string> seen, string slug)
        {
            if (!string.IsNullOrEmpty(slug) && ValidSlugPattern.IsMatch(slug) && seen.Add(slug))
            {
                candidates.Add(slug);
            }
        }

        private static string Normalize(string value, bool ampersandAsAnd)
        {
            var decomposed = value.Normalize(NormalizationForm.FormD);
            var builder = new StringBuilder(decomposed.Length);

            foreach (var character in decomposed)
            {
                var category = CharUnicodeInfo.GetUnicodeCategory(character);
                if (category == UnicodeCategory.NonSpacingMark)
                {
                    continue;
                }

                if (character == '&')
                {
                    if (ampersandAsAnd)
                    {
                        builder.Append("-and-");
                    }

                    continue;
                }

                if (character == '\'' || character == '\u2018' || character == '\u2019' || character == '\u02BC' || character == '`')
                {
                    continue;
                }

                if ((character >= 'a' && character <= 'z') ||
                    (character >= 'A' && character <= 'Z') ||
                    (character >= '0' && character <= '9'))
                {
                    builder.Append(char.ToLowerInvariant(character));
                }
                else
                {
                    builder.Append('-');
                }
            }

            var normalized = HyphenRunPattern.Replace(builder.ToString(), "-").Trim('-');
            return ValidSlugPattern.IsMatch(normalized) ? normalized : string.Empty;
        }
    }
}
