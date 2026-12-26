using System;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace MetacriticScore.Core
{
    /// <summary>
    /// Fetches individual Metacritic game pages while respecting robots.txt, a request rate limit
    /// and a size limit. It never retries blocked requests and never bypasses access controls.
    /// </summary>
    public sealed class MetacriticClient : IMetacriticPageClient, IDisposable
    {
        public const string ProductToken = "MetacriticScorePlaynitePlugin";
        public const string ProjectUrl = "https://github.com/Zeemee7/playnite-metacritic";

        private const int MaxResponseCharacters = 8_000_000;
        private static readonly TimeSpan RobotsCacheDuration = TimeSpan.FromHours(24);
        private static readonly Regex SlugPattern = new Regex("^[a-z0-9]+(?:-[a-z0-9]+)*$", RegexOptions.Compiled);

        private readonly HttpClient httpClient;
        private readonly IPluginLog log;
        private readonly Func<DateTimeOffset> clock;
        private readonly RequestThrottle throttle;
        private readonly SemaphoreSlim robotsLock = new SemaphoreSlim(1, 1);
        private readonly string userAgent;
        private RobotsTxtRules? robotsRules;
        private DateTimeOffset robotsFetchedAt;
        private bool disposed;

        public MetacriticClient(
            HttpClient httpClient,
            IPluginLog log,
            Func<DateTimeOffset>? clock = null,
            Func<TimeSpan, CancellationToken, Task>? delay = null)
        {
            this.httpClient = httpClient ?? throw new ArgumentNullException(nameof(httpClient));
            this.log = log ?? throw new ArgumentNullException(nameof(log));
            this.clock = clock ?? (() => DateTimeOffset.UtcNow);
            throttle = new RequestThrottle(this.clock, delay);
            var version = typeof(MetacriticClient).GetTypeInfo().Assembly.GetName().Version;
            userAgent = $"{ProductToken}/{version ?? new Version(0, 0, 0, 0)} (+{ProjectUrl})";
        }

        public string UserAgent => userAgent;

        public async Task<PageFetchResult> FetchPageAsync(
            string slug,
            string? platform,
            TimeSpan minimumRequestInterval,
            CancellationToken cancellationToken)
        {
            if (string.IsNullOrEmpty(slug) || !SlugPattern.IsMatch(slug))
            {
                return PageFetchResult.Error("Invalid Metacritic game slug.");
            }

            string? normalizedPlatform = null;
            if (!string.IsNullOrEmpty(platform))
            {
                normalizedPlatform = platform!.Trim().ToLowerInvariant();
                if (!MetacriticPlatform.IsValidPlatformId(normalizedPlatform))
                {
                    return PageFetchResult.Error("Invalid Metacritic platform identifier.");
                }
            }

            var path = "/game/" + slug + "/";
            var url = path + (normalizedPlatform == null
                ? string.Empty
                : "?platform=" + Uri.EscapeDataString(normalizedPlatform));
            var uri = new Uri(new Uri(MetacriticSlug.SiteBaseUrl), url);

            RobotsTxtRules rules;
            try
            {
                rules = await GetRobotsAsync(minimumRequestInterval, cancellationToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (LookupAbortException exception)
            {
                return PageFetchResult.Error(exception.Message);
            }

            if (!rules.IsAllowed(path))
            {
                log.Warn($"Metacritic robots.txt disallows {path}; lookup skipped.");
                return PageFetchResult.DisallowedByRobots(path);
            }

            try
            {
                await throttle.WaitAsync(minimumRequestInterval, cancellationToken).ConfigureAwait(false);
                using (var request = CreateRequest(uri))
                using (var response = await httpClient
                    .SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken)
                    .ConfigureAwait(false))
                {
                    if (response.StatusCode == HttpStatusCode.NotFound ||
                        response.StatusCode == HttpStatusCode.Gone)
                    {
                        return PageFetchResult.NotFound();
                    }

                    var statusCode = (int)response.StatusCode;
                    if (statusCode == 401 || statusCode == 402 || statusCode == 403 || statusCode == 429)
                    {
                        log.Warn($"Metacritic refused a request with HTTP {statusCode}; stopping lookup.");
                        return PageFetchResult.AccessBlocked(
                            $"Metacritic refused the request (HTTP {statusCode}). Automated access may be restricted, so the lookup was stopped.");
                    }

                    if (!response.IsSuccessStatusCode)
                    {
                        return PageFetchResult.Error(
                            $"Metacritic request failed (HTTP {statusCode}).");
                    }

                    var finalUri = response.RequestMessage?.RequestUri;
                    if (finalUri != null && !IsMetacriticHost(finalUri.Host))
                    {
                        return PageFetchResult.Error("Metacritic redirected the request to an unexpected host.");
                    }

                    if (normalizedPlatform != null &&
                        !MatchesRequestedPlatform(finalUri, normalizedPlatform))
                    {
                        log.Debug(
                            $"Metacritic did not serve platform '{normalizedPlatform}' for '{slug}'; treating lookup as not found.");
                        return PageFetchResult.NotFound();
                    }

                    var html = await ReadBodyAsync(response, cancellationToken).ConfigureAwait(false);
                    var parsed = MetacriticPageParser.Parse(html);
                    if (!parsed.IsRecognized)
                    {
                        return PageFetchResult.Error("Metacritic returned an unexpected page that could not be parsed.");
                    }

                    if (normalizedPlatform != null)
                    {
                        if (parsed.Platform != null &&
                            !string.Equals(parsed.Platform, normalizedPlatform, StringComparison.OrdinalIgnoreCase))
                        {
                            log.Debug(
                                $"Metacritic served platform '{parsed.Platform}' instead of '{normalizedPlatform}' for '{slug}'; treating lookup as not found.");
                            return PageFetchResult.NotFound();
                        }

                        if (!parsed.CriticScore.HasValue &&
                            !parsed.UserScore.HasValue &&
                            !parsed.CriticScoreIsTbd &&
                            !parsed.UserScoreIsTbd)
                        {
                            log.Debug(
                                $"Metacritic has no score data for platform '{normalizedPlatform}' on '{slug}'; treating lookup as not found.");
                            return PageFetchResult.NotFound();
                        }
                    }

                    return PageFetchResult.Found(
                        parsed.CriticScore,
                        parsed.UserScore,
                        parsed.CriticScoreIsTbd,
                        parsed.UserScoreIsTbd);
                }
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (OperationCanceledException)
            {
                return PageFetchResult.Error("The request to Metacritic timed out.");
            }
            catch (HttpRequestException exception)
            {
                return PageFetchResult.Error($"Could not reach Metacritic: {exception.Message}");
            }
            catch (IOException exception)
            {
                return PageFetchResult.Error($"Could not read the Metacritic response: {exception.Message}");
            }
        }

        private async Task<RobotsTxtRules> GetRobotsAsync(
            TimeSpan minimumRequestInterval,
            CancellationToken cancellationToken)
        {
            await robotsLock.WaitAsync(cancellationToken).ConfigureAwait(false);
            try
            {
                if (robotsRules != null && clock() - robotsFetchedAt < RobotsCacheDuration)
                {
                    return robotsRules;
                }

                await throttle.WaitAsync(minimumRequestInterval, cancellationToken).ConfigureAwait(false);
                var uri = new Uri(new Uri(MetacriticSlug.SiteBaseUrl), "robots.txt");

                try
                {
                    using (var request = CreateRequest(uri))
                    using (var response = await httpClient
                        .SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken)
                        .ConfigureAwait(false))
                    {
                        if (response.StatusCode == HttpStatusCode.NotFound)
                        {
                            robotsRules = RobotsTxtRules.Parse(string.Empty, ProductToken);
                            robotsFetchedAt = clock();
                            return robotsRules;
                        }

                        if (!response.IsSuccessStatusCode)
                        {
                            throw new LookupAbortException(
                                $"Could not retrieve Metacritic's robots.txt (HTTP {(int)response.StatusCode}); lookup stopped.");
                        }

                        var body = await ReadBodyAsync(response, cancellationToken).ConfigureAwait(false);
                        robotsRules = RobotsTxtRules.Parse(body, ProductToken);
                        robotsFetchedAt = clock();
                        return robotsRules;
                    }
                }
                catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
                {
                    throw;
                }
                catch (OperationCanceledException)
                {
                    throw new LookupAbortException("Retrieving Metacritic's robots.txt timed out; lookup stopped.");
                }
                catch (HttpRequestException exception)
                {
                    throw new LookupAbortException(
                        $"Could not retrieve Metacritic's robots.txt ({exception.Message}); lookup stopped.");
                }
                catch (IOException exception)
                {
                    throw new LookupAbortException(
                        $"Could not read Metacritic's robots.txt ({exception.Message}); lookup stopped.");
                }
            }
            finally
            {
                robotsLock.Release();
            }
        }

        private static bool IsMetacriticHost(string host)
        {
            return string.Equals(host, "metacritic.com", StringComparison.OrdinalIgnoreCase) ||
                   host.EndsWith(".metacritic.com", StringComparison.OrdinalIgnoreCase);
        }

        private static bool MatchesRequestedPlatform(Uri? finalUri, string requestedPlatform)
        {
            if (finalUri == null)
            {
                return false;
            }

            return MetacriticSlug.TryExtractPlatformFromUrl(finalUri.AbsoluteUri, out var servedPlatform) &&
                   string.Equals(servedPlatform, requestedPlatform, StringComparison.OrdinalIgnoreCase);
        }

        private HttpRequestMessage CreateRequest(Uri uri)
        {
            var request = new HttpRequestMessage(HttpMethod.Get, uri);
            request.Headers.TryAddWithoutValidation("User-Agent", userAgent);
            request.Headers.TryAddWithoutValidation("Accept", "text/html,application/xhtml+xml,application/xml;q=0.9,*/*;q=0.8");
            request.Headers.TryAddWithoutValidation("Accept-Language", "en-US,en;q=0.9");
            request.Headers.TryAddWithoutValidation("Accept-Encoding", "gzip, deflate");
            return request;
        }

        private static async Task<string> ReadBodyAsync(HttpResponseMessage response, CancellationToken cancellationToken)
        {
            using (var stream = await response.Content.ReadAsStreamAsync().ConfigureAwait(false))
            using (var reader = new StreamReader(stream, Encoding.UTF8, detectEncodingFromByteOrderMarks: true))
            {
                var builder = new StringBuilder();
                var buffer = new char[8192];
                int read;
                while ((read = await reader.ReadAsync(buffer, 0, buffer.Length).ConfigureAwait(false)) > 0)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    if (builder.Length + read > MaxResponseCharacters)
                    {
                        throw new IOException("The response exceeded the maximum supported size.");
                    }

                    builder.Append(buffer, 0, read);
                }

                return builder.ToString();
            }
        }

        public void Dispose()
        {
            if (disposed)
            {
                return;
            }

            disposed = true;
            robotsLock.Dispose();
            httpClient.Dispose();
        }

        private sealed class LookupAbortException : Exception
        {
            public LookupAbortException(string message) : base(message)
            {
            }
        }
    }
}
