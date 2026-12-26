using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using MetacriticScore.Core;

namespace MetacriticScore.Core.Tests
{
    internal static class TestData
    {
        public static string LoadFixture(string name)
        {
            return File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", name));
        }
    }

    internal sealed class FakeClock
    {
        public DateTimeOffset Now { get; set; } = new DateTimeOffset(2026, 12, 25, 12, 0, 0, TimeSpan.Zero);

        public List<TimeSpan> Delays { get; } = new List<TimeSpan>();

        public Func<DateTimeOffset> Reader => () => Now;

        public Task Delay(TimeSpan duration, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            Delays.Add(duration);
            Now += duration;
            return Task.CompletedTask;
        }
    }

    internal sealed class FakeLog : IPluginLog
    {
        public List<string> DebugMessages { get; } = new List<string>();
        public List<string> InfoMessages { get; } = new List<string>();
        public List<string> WarnMessages { get; } = new List<string>();
        public List<string> ErrorMessages { get; } = new List<string>();

        public void Debug(string message) => DebugMessages.Add(message);
        public void Info(string message) => InfoMessages.Add(message);
        public void Warn(string message) => WarnMessages.Add(message);
        public void Error(string message) => ErrorMessages.Add(message);
        public void Error(Exception exception, string message) => ErrorMessages.Add($"{message} {exception.Message}");
    }

    internal sealed class RecordedRequest
    {
        public RecordedRequest(HttpRequestMessage request)
        {
            Method = request.Method;
            Uri = request.RequestUri!;
            UserAgent = request.Headers.TryGetValues("User-Agent", out var userAgents)
                ? string.Join(", ", userAgents)
                : null;
            AcceptLanguage = request.Headers.TryGetValues("Accept-Language", out var languages)
                ? string.Join(", ", languages)
                : null;
            AcceptEncoding = request.Headers.TryGetValues("Accept-Encoding", out var encodings)
                ? string.Join(", ", encodings)
                : null;
        }

        public HttpMethod Method { get; }
        public Uri Uri { get; }
        public string? UserAgent { get; }
        public string? AcceptLanguage { get; }
        public string? AcceptEncoding { get; }
    }

    internal sealed class FakeHttpMessageHandler : HttpMessageHandler
    {
        private readonly Func<HttpRequestMessage, HttpResponseMessage> responder;

        public FakeHttpMessageHandler(Func<HttpRequestMessage, HttpResponseMessage> responder)
        {
            this.responder = responder;
        }

        public List<RecordedRequest> Requests { get; } = new List<RecordedRequest>();

        public IEnumerable<RecordedRequest> PageRequests =>
            Requests.Where(r => r.Uri.AbsolutePath.StartsWith("/game/", StringComparison.Ordinal));

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            Requests.Add(new RecordedRequest(request));
            var response = responder(request);
            if (response.RequestMessage == null)
            {
                response.RequestMessage = request;
            }

            return Task.FromResult(response);
        }
    }

    internal sealed class FakePageClient : IMetacriticPageClient
    {
        private readonly Dictionary<string, PageFetchResult> results =
            new Dictionary<string, PageFetchResult>(StringComparer.OrdinalIgnoreCase);

        public List<string> RequestedSlugs { get; } = new List<string>();
        public List<string?> RequestedPlatforms { get; } = new List<string?>();
        public List<TimeSpan> RequestedIntervals { get; } = new List<TimeSpan>();
        public PageFetchResult DefaultResult { get; set; } = PageFetchResult.NotFound();

        public FakePageClient With(string slug, PageFetchResult result, string? platform = null)
        {
            results[BuildKey(slug, platform)] = result;
            return this;
        }

        public Task<PageFetchResult> FetchPageAsync(
            string slug,
            string? platform,
            TimeSpan minimumRequestInterval,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            RequestedSlugs.Add(slug);
            RequestedPlatforms.Add(platform);
            RequestedIntervals.Add(minimumRequestInterval);
            var result = results.TryGetValue(BuildKey(slug, platform), out var configured)
                ? configured
                : DefaultResult;
            return Task.FromResult(result);
        }

        private static string BuildKey(string slug, string? platform)
        {
            return string.IsNullOrEmpty(platform) ? slug : slug + "\n" + platform;
        }
    }

    internal sealed class FakeNotificationSink : INotificationSink
    {
        public sealed class Notification
        {
            public string Id { get; set; } = string.Empty;
            public string Message { get; set; } = string.Empty;
            public NotificationSeverity Severity { get; set; }
            public NotificationAction Action { get; set; }
        }

        public List<Notification> History { get; } = new List<Notification>();
        public Dictionary<string, Notification> Active { get; } = new Dictionary<string, Notification>();

        public void Show(string id, string message, NotificationSeverity severity, NotificationAction action = NotificationAction.None)
        {
            var notification = new Notification
            {
                Id = id,
                Message = message,
                Severity = severity,
                Action = action
            };
            History.Add(notification);
            Active[id] = notification;
        }

        public void Remove(string id)
        {
            Active.Remove(id);
        }
    }

    internal sealed class RecordingProgress : ISyncProgress
    {
        public List<int> StartedTotals { get; } = new List<int>();
        public List<(int Processed, int Total)> Reports { get; } = new List<(int, int)>();
        public List<string> Messages { get; } = new List<string>();
        public int StopCount { get; private set; }

        public void Start(int total)
        {
            StartedTotals.Add(total);
        }

        public void Report(int processed, int total)
        {
            Reports.Add((processed, total));
            Messages.Add(ScoreSyncRunner.FormatProgress(processed, total));
        }

        public void Stop()
        {
            StopCount++;
        }
    }

    internal sealed class InMemoryScoreWriter : IGameScoreWriter, IGameLinkWriter
    {
        public Dictionary<string, (int? Critic, int? Community)> Scores { get; } =
            new Dictionary<string, (int? Critic, int? Community)>();

        public Dictionary<string, string> Links { get; } =
            new Dictionary<string, string>();

        public int UpdateCallCount { get; private set; }

        public int LinkCallCount { get; private set; }

        public int RemoveLinkCallCount { get; private set; }

        public List<string> RemovedLinkGameIds { get; } = new List<string>();

        public bool UpdateScores(string gameId, int? criticScore, int? communityScore)
        {
            UpdateCallCount++;
            Scores.TryGetValue(gameId, out var current);
            var changed = false;
            if (current.Critic != criticScore)
            {
                current.Critic = criticScore;
                changed = true;
            }

            if (current.Community != communityScore)
            {
                current.Community = communityScore;
                changed = true;
            }

            if (changed)
            {
                Scores[gameId] = current;
            }

            return changed;
        }

        public bool AddMetacriticLink(string gameId, string metacriticUrl)
        {
            LinkCallCount++;
            if (Links.ContainsKey(gameId))
            {
                return false;
            }

            Links[gameId] = metacriticUrl;
            return true;
        }

        public bool RemoveMetacriticLinks(string gameId)
        {
            RemoveLinkCallCount++;
            RemovedLinkGameIds.Add(gameId);
            return Links.Remove(gameId);
        }
    }

    internal static class HttpResponses
    {
        public static HttpResponseMessage Html(string html, HttpStatusCode statusCode = HttpStatusCode.OK)
        {
            return new HttpResponseMessage(statusCode)
            {
                Content = new StringContent(html, System.Text.Encoding.UTF8, "text/html")
            };
        }

        public static HttpResponseMessage Status(HttpStatusCode statusCode)
        {
            return new HttpResponseMessage(statusCode);
        }
    }
}
