using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Net;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Text;
using System.Text.RegularExpressions;

namespace MetacriticScore.Core
{
    public sealed class ParsedMetacriticPage
    {
        public ParsedMetacriticPage(
            bool isRecognized,
            int? criticScore,
            double? userScore,
            bool criticScoreIsTbd = false,
            bool userScoreIsTbd = false,
            string? platform = null)
        {
            IsRecognized = isRecognized;
            CriticScore = criticScore;
            UserScore = userScore;
            CriticScoreIsTbd = criticScoreIsTbd;
            UserScoreIsTbd = userScoreIsTbd;
            Platform = platform;
        }

        /// <summary>
        /// Gets a value indicating whether the document looks like a Metacritic game page.
        /// </summary>
        public bool IsRecognized { get; }

        public int? CriticScore { get; }

        public double? UserScore { get; }

        /// <summary>
        /// Gets a value indicating whether Metacritic explicitly reports the Metascore as "tbd".
        /// </summary>
        public bool CriticScoreIsTbd { get; }

        /// <summary>
        /// Gets a value indicating whether Metacritic explicitly reports the User Score as "tbd".
        /// </summary>
        public bool UserScoreIsTbd { get; }

        /// <summary>
        /// Gets the Metacritic platform identifier shown by the page's platform selector, if present.
        /// </summary>
        public string? Platform { get; }
    }

    /// <summary>
    /// Extracts only the aggregate Metascore and User Score from a Metacritic game page.
    /// </summary>
    public static class MetacriticPageParser
    {
        private static readonly Regex JsonLdScriptPattern = new Regex(
            "<script[^>]*type\\s*=\\s*[\"']application/ld\\+json[\"'][^>]*>(.*?)</script>",
            RegexOptions.IgnoreCase | RegexOptions.Singleline | RegexOptions.Compiled);

        private static readonly Regex ProductScoreMarkerPattern = new Regex(
            "data-testid\\s*=\\s*[\"']product-score[\"']",
            RegexOptions.IgnoreCase | RegexOptions.Compiled);

        private static readonly Regex ProductScoreBlockPattern = new Regex(
            "data-testid\\s*=\\s*[\"']global-score-header[\"'][^>]*>\\s*(?<header>[^<]+?)\\s*<" +
            ".*?data-testid\\s*=\\s*[\"'](?<kind>global-score-value|global-score-tbd)[\"'][^>]*>\\s*(?<value>[^<]*?)\\s*<",
            RegexOptions.IgnoreCase | RegexOptions.Singleline | RegexOptions.Compiled);

        private static readonly Regex PlatformSelectorMarkerPattern = new Regex(
            "data-testid\\s*=\\s*[\"']platform-selector[\"']",
            RegexOptions.IgnoreCase | RegexOptions.Compiled);

        private static readonly Regex PlatformAttributePattern = new Regex(
            "data-platform(?:-slug)?\\s*=\\s*[\"'](?<value>[^\"']+)[\"']",
            RegexOptions.IgnoreCase | RegexOptions.Compiled);

        private static readonly Regex TitleAttributePattern = new Regex(
            "title\\s*=\\s*[\"'](?<value>[^\"']+)[\"']",
            RegexOptions.IgnoreCase | RegexOptions.Compiled);

        private static readonly Regex ReviewPlatformLinkPattern = new Regex(
            "data-testid\\s*=\\s*[\"']global-score-review-count-link[\"'].{0,1500}?[?&]platform=(?<platform>[a-z0-9-]+)",
            RegexOptions.IgnoreCase | RegexOptions.Singleline | RegexOptions.Compiled);

        public static ParsedMetacriticPage Parse(string html)
        {
            if (string.IsNullOrEmpty(html))
            {
                return new ParsedMetacriticPage(false, null, null);
            }

            var recognized = false;
            int? jsonLdCriticScore = null;
            int? domCriticScore = null;
            double? domUserScore = null;
            var domCriticScoreIsTbd = false;
            var domUserScoreIsTbd = false;

            var scripts = JsonLdScriptPattern.Matches(html);
            foreach (Match script in scripts)
            {
                var json = script.Groups[1].Value;
                if (json.IndexOf("VideoGame", StringComparison.OrdinalIgnoreCase) < 0)
                {
                    continue;
                }

                var game = TryDeserialize<JsonLdGame>(json);
                if (game == null)
                {
                    continue;
                }

                recognized = true;
                var rating = game.AggregateRating;
                if (rating?.RatingValue == null)
                {
                    continue;
                }

                if (rating.Name != null &&
                    rating.Name.IndexOf("Metascore", StringComparison.OrdinalIgnoreCase) < 0)
                {
                    continue;
                }

                if (rating.RatingValue.Value >= 0 && rating.RatingValue.Value <= 100)
                {
                    jsonLdCriticScore = (int)Math.Round(rating.RatingValue.Value, MidpointRounding.AwayFromZero);
                    break;
                }
            }

            var markers = ProductScoreMarkerPattern.Matches(html);
            for (var i = 0; i < markers.Count; i++)
            {
                var start = markers[i].Index;
                var end = i + 1 < markers.Count ? markers[i + 1].Index : html.Length;
                var block = html.Substring(start, end - start);
                var match = ProductScoreBlockPattern.Match(block);
                if (!match.Success)
                {
                    continue;
                }

                recognized = true;
                var header = WebUtility.HtmlDecode(match.Groups["header"].Value)
                    .Replace('\u00A0', ' ')
                    .Trim();
                var value = WebUtility.HtmlDecode(match.Groups["value"].Value)
                    .Replace('\u00A0', ' ')
                    .Trim();
                var isTbd = match.Groups["kind"].Value.Equals("global-score-tbd", StringComparison.OrdinalIgnoreCase) ||
                            value.Equals("tbd", StringComparison.OrdinalIgnoreCase);

                if (header.Equals("Metascore", StringComparison.OrdinalIgnoreCase))
                {
                    if (isTbd)
                    {
                        domCriticScoreIsTbd = true;
                        domCriticScore = null;
                    }
                    else if (TryParseDouble(value, out var parsed) && parsed >= 0 && parsed <= 100)
                    {
                        domCriticScore = (int)Math.Round(parsed, MidpointRounding.AwayFromZero);
                        domCriticScoreIsTbd = false;
                    }
                }
                else if (header.Equals("User score", StringComparison.OrdinalIgnoreCase))
                {
                    if (isTbd)
                    {
                        domUserScoreIsTbd = true;
                        domUserScore = null;
                    }
                    else if (TryParseDouble(value, out var parsed) && parsed >= 0 && parsed <= 10)
                    {
                        domUserScore = parsed;
                        domUserScoreIsTbd = false;
                    }
                }
            }

            if (!recognized)
            {
                return new ParsedMetacriticPage(false, null, null);
            }

            return new ParsedMetacriticPage(
                true,
                domCriticScoreIsTbd ? null : domCriticScore ?? jsonLdCriticScore,
                domUserScore,
                domCriticScoreIsTbd,
                domUserScoreIsTbd,
                ExtractPlatform(html));
        }

        private static string? ExtractPlatform(string html)
        {
            var marker = PlatformSelectorMarkerPattern.Match(html);
            if (marker.Success)
            {
                var length = Math.Min(2500, html.Length - marker.Index);
                var section = html.Substring(marker.Index, length);
                var attributeMatch = PlatformAttributePattern.Match(section);
                if (attributeMatch.Success)
                {
                    var platform = MetacriticPlatform.NormalizePagePlatformMarker(
                        WebUtility.HtmlDecode(attributeMatch.Groups["value"].Value));
                    if (platform != null)
                    {
                        return platform;
                    }
                }

                var titleMatch = TitleAttributePattern.Match(section);
                if (titleMatch.Success)
                {
                    var platform = MetacriticPlatform.NormalizePagePlatformMarker(
                        WebUtility.HtmlDecode(titleMatch.Groups["value"].Value));
                    if (platform != null)
                    {
                        return platform;
                    }
                }
            }

            var reviewLinkMatch = ReviewPlatformLinkPattern.Match(html);
            if (reviewLinkMatch.Success)
            {
                var platform = MetacriticPlatform.NormalizePagePlatformMarker(reviewLinkMatch.Groups["platform"].Value);
                if (platform != null)
                {
                    return platform;
                }
            }

            return null;
        }

        private static bool TryParseDouble(string value, out double parsed)
        {
            return double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out parsed);
        }

        private static T? TryDeserialize<T>(string json) where T : class
        {
            try
            {
                var serializer = new DataContractJsonSerializer(typeof(T));
                using (var stream = new MemoryStream(Encoding.UTF8.GetBytes(json)))
                {
                    return serializer.ReadObject(stream) as T;
                }
            }
            catch (Exception)
            {
                return null;
            }
        }

        [DataContract]
        private sealed class JsonLdGame
        {
            [DataMember(Name = "aggregateRating")]
            public JsonLdRating? AggregateRating { get; set; }
        }

        [DataContract]
        private sealed class JsonLdRating
        {
            [DataMember(Name = "name")]
            public string? Name { get; set; }

            [DataMember(Name = "ratingValue")]
            public double? RatingValue { get; set; }
        }
    }
}
