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

        private static readonly Regex ValidSlugPattern = new Regex("^[a-z0-9]+(?:-[a-z0-9]+)*$", RegexOptions.Compiled);
        private static readonly Regex HyphenRunPattern = new Regex("-+", RegexOptions.Compiled);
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

        public static string GetGameUrl(string slug)
        {
            if (string.IsNullOrWhiteSpace(slug) || !ValidSlugPattern.IsMatch(slug))
            {
                throw new ArgumentException("A valid Metacritic game slug is required.", nameof(slug));
            }

            return SiteBaseUrl + "game/" + slug + "/";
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
            AddTitleVariants(results, seen, title!);

            foreach (var variant in GetTrimmedTitleVariants(title!))
            {
                AddTitleVariants(results, seen, variant);
                if (results.Count >= MaxDerivedCandidates)
                {
                    break;
                }
            }

            if (results.Count > MaxDerivedCandidates)
            {
                results.RemoveRange(MaxDerivedCandidates, results.Count - MaxDerivedCandidates);
            }

            return results;
        }

        private static void AddTitleVariants(List<string> results, HashSet<string> seen, string title)
        {
            var withAnd = Normalize(title, true);
            if (withAnd.Length > 0 && seen.Add(withAnd))
            {
                results.Add(withAnd);
            }

            if (title.IndexOf('&') >= 0)
            {
                var withoutAnd = Normalize(title, false);
                if (withoutAnd.Length > 0 && seen.Add(withoutAnd))
                {
                    results.Add(withoutAnd);
                }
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

        public static bool TryExtractSlugFromUrl(string? url, out string slug)
        {
            slug = string.Empty;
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
            if (segments.Length >= 3 && IsGameSubPage(segments[2]))
            {
                candidate = segments[1];
            }
            else if (segments.Length >= 3)
            {
                // Legacy URLs such as /game/pc/balatro/ contain the platform between "game" and the slug.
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
            return true;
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
