using System;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using MetacriticScore.Core;
using Xunit;

namespace MetacriticScore.Core.Tests
{
    public class MetacriticClientTests
    {
        private readonly string robots = TestData.LoadFixture("robots.txt");
        private readonly string gamePage = TestData.LoadFixture("game-page.html");
        private readonly FakeLog log = new FakeLog();
        private readonly FakeClock clock = new FakeClock();

        private MetacriticClient CreateClient(FakeHttpMessageHandler handler)
        {
            return new MetacriticClient(new HttpClient(handler), log, clock.Reader, clock.Delay);
        }

        private FakeHttpMessageHandler CreateStandardHandler(
            Func<HttpRequestMessage, HttpResponseMessage?>? pageResponder = null)
        {
            return new FakeHttpMessageHandler(request =>
            {
                if (request.RequestUri!.AbsolutePath == "/robots.txt")
                {
                    return HttpResponses.Html(robots);
                }

                if (pageResponder != null)
                {
                    var custom = pageResponder(request);
                    if (custom != null)
                    {
                        return custom;
                    }
                }

                if (request.RequestUri.AbsolutePath == "/game/balatro/")
                {
                    return HttpResponses.Html(gamePage);
                }

                return HttpResponses.Status(HttpStatusCode.NotFound);
            });
        }

        [Fact]
        public async Task FetchPageAsync_ValidPage_ReturnsScoresAndSendsPoliteHeaders()
        {
            var handler = CreateStandardHandler();
            using var client = CreateClient(handler);

            var result = await client.FetchPageAsync("balatro", TimeSpan.FromSeconds(2), CancellationToken.None);

            Assert.Equal(PageFetchOutcome.Found, result.Outcome);
            Assert.Equal(90, result.CriticScore);
            Assert.Equal(8.4, result.UserScore);
            Assert.Equal(2, handler.Requests.Count);
            Assert.Equal("/robots.txt", handler.Requests[0].Uri.AbsolutePath);
            Assert.Equal("/game/balatro/", handler.Requests[1].Uri.AbsolutePath);
            Assert.StartsWith("MetacriticScorePlaynitePlugin/", handler.Requests[1].UserAgent);
            Assert.Contains(MetacriticClient.ProjectUrl, handler.Requests[1].UserAgent);
            Assert.Contains("en-US", handler.Requests[1].AcceptLanguage);
            Assert.Contains("0.9", handler.Requests[1].AcceptLanguage);
            Assert.Equal("gzip, deflate", handler.Requests[1].AcceptEncoding);
            Assert.Contains(TimeSpan.FromSeconds(2), clock.Delays);
        }

        [Fact]
        public async Task FetchPageAsync_RobotsDisallowsGamePath_SkipsPageRequest()
        {
            var handler = new FakeHttpMessageHandler(request =>
            {
                if (request.RequestUri!.AbsolutePath == "/robots.txt")
                {
                    return HttpResponses.Html("User-agent: *\nDisallow: /game/\n");
                }

                return HttpResponses.Html(gamePage);
            });
            using var client = CreateClient(handler);

            var result = await client.FetchPageAsync("balatro", TimeSpan.FromSeconds(2), CancellationToken.None);

            Assert.Equal(PageFetchOutcome.DisallowedByRobots, result.Outcome);
            Assert.Contains("/game/balatro/", result.Message);
            Assert.Single(handler.Requests);
            Assert.DoesNotContain(handler.Requests, r => r.Uri.AbsolutePath.StartsWith("/game/"));
        }

        [Fact]
        public async Task FetchPageAsync_RobotsNotFound_AllowsLookup()
        {
            var handler = new FakeHttpMessageHandler(request =>
            {
                if (request.RequestUri!.AbsolutePath == "/robots.txt")
                {
                    return HttpResponses.Status(HttpStatusCode.NotFound);
                }

                return HttpResponses.Html(gamePage);
            });
            using var client = CreateClient(handler);

            var result = await client.FetchPageAsync("balatro", TimeSpan.FromSeconds(2), CancellationToken.None);

            Assert.Equal(PageFetchOutcome.Found, result.Outcome);
        }

        [Fact]
        public async Task FetchPageAsync_RobotsFailure_FailsClosed()
        {
            var handler = new FakeHttpMessageHandler(request =>
            {
                if (request.RequestUri!.AbsolutePath == "/robots.txt")
                {
                    return HttpResponses.Status(HttpStatusCode.InternalServerError);
                }

                return HttpResponses.Html(gamePage);
            });
            using var client = CreateClient(handler);

            var result = await client.FetchPageAsync("balatro", TimeSpan.FromSeconds(2), CancellationToken.None);

            Assert.Equal(PageFetchOutcome.Error, result.Outcome);
            Assert.Contains("robots.txt", result.Message);
            Assert.Single(handler.Requests);
        }

        [Fact]
        public async Task FetchPageAsync_RobotsNetworkFailure_FailsClosed()
        {
            var handler = new FakeHttpMessageHandler(request =>
            {
                throw new HttpRequestException("offline");
            });
            using var client = CreateClient(handler);

            var result = await client.FetchPageAsync("balatro", TimeSpan.FromSeconds(2), CancellationToken.None);

            Assert.Equal(PageFetchOutcome.Error, result.Outcome);
            Assert.Contains("robots.txt", result.Message);
            Assert.Single(handler.Requests);
        }

        [Fact]
        public async Task FetchPageAsync_GameNotFound_ReturnsNotFound()
        {
            var handler = CreateStandardHandler();
            using var client = CreateClient(handler);

            var result = await client.FetchPageAsync("missing-game", TimeSpan.FromSeconds(2), CancellationToken.None);

            Assert.Equal(PageFetchOutcome.NotFound, result.Outcome);
        }

        [Theory]
        [InlineData(HttpStatusCode.Unauthorized, 401)]
        [InlineData(HttpStatusCode.PaymentRequired, 402)]
        [InlineData(HttpStatusCode.Forbidden, 403)]
        [InlineData((HttpStatusCode)429, 429)]
        public async Task FetchPageAsync_BlockedStatus_StopsWithoutRetry(HttpStatusCode statusCode, int expectedCode)
        {
            var handler = CreateStandardHandler(_ => HttpResponses.Status(statusCode));
            using var client = CreateClient(handler);

            var result = await client.FetchPageAsync("balatro", TimeSpan.FromSeconds(2), CancellationToken.None);

            Assert.Equal(PageFetchOutcome.AccessBlocked, result.Outcome);
            Assert.Contains(expectedCode.ToString(), result.Message);
            Assert.Single(handler.PageRequests);
        }

        [Fact]
        public async Task FetchPageAsync_ServerError_ReturnsError()
        {
            var handler = CreateStandardHandler(_ => HttpResponses.Status(HttpStatusCode.InternalServerError));
            using var client = CreateClient(handler);

            var result = await client.FetchPageAsync("balatro", TimeSpan.FromSeconds(2), CancellationToken.None);

            Assert.Equal(PageFetchOutcome.Error, result.Outcome);
            Assert.Contains("500", result.Message);
        }

        [Fact]
        public async Task FetchPageAsync_UnexpectedMarkup_ReturnsError()
        {
            var handler = CreateStandardHandler(_ => HttpResponses.Html(TestData.LoadFixture("not-a-game-page.html")));
            using var client = CreateClient(handler);

            var result = await client.FetchPageAsync("balatro", TimeSpan.FromSeconds(2), CancellationToken.None);

            Assert.Equal(PageFetchOutcome.Error, result.Outcome);
            Assert.Contains("could not be parsed", result.Message);
        }

        [Fact]
        public async Task FetchPageAsync_CrossHostRedirect_ReturnsError()
        {
            var handler = CreateStandardHandler(_ =>
            {
                var response = HttpResponses.Html(gamePage);
                response.RequestMessage = new HttpRequestMessage(HttpMethod.Get, "https://example.com/game/balatro/");
                return response;
            });
            using var client = CreateClient(handler);

            var result = await client.FetchPageAsync("balatro", TimeSpan.FromSeconds(2), CancellationToken.None);

            Assert.Equal(PageFetchOutcome.Error, result.Outcome);
            Assert.Contains("unexpected host", result.Message);
        }

        [Theory]
        [InlineData("")]
        [InlineData("Not A Slug")]
        [InlineData("../search")]
        [InlineData("balatro/reviews")]
        public async Task FetchPageAsync_InvalidSlug_ReturnsErrorWithoutRequests(string slug)
        {
            var handler = CreateStandardHandler();
            using var client = CreateClient(handler);

            var result = await client.FetchPageAsync(slug, TimeSpan.FromSeconds(2), CancellationToken.None);

            Assert.Equal(PageFetchOutcome.Error, result.Outcome);
            Assert.Empty(handler.Requests);
        }

        [Fact]
        public async Task FetchPageAsync_CachesRobotsTxtAndThrottlesRequests()
        {
            var handler = CreateStandardHandler();
            using var client = CreateClient(handler);

            var first = await client.FetchPageAsync("balatro", TimeSpan.FromSeconds(2), CancellationToken.None);
            var second = await client.FetchPageAsync("balatro", TimeSpan.FromSeconds(2), CancellationToken.None);

            Assert.Equal(PageFetchOutcome.Found, first.Outcome);
            Assert.Equal(PageFetchOutcome.Found, second.Outcome);
            Assert.Equal(3, handler.Requests.Count);
            Assert.Equal("/robots.txt", handler.Requests[0].Uri.AbsolutePath);
            Assert.Equal("/game/balatro/", handler.Requests[1].Uri.AbsolutePath);
            Assert.Equal("/game/balatro/", handler.Requests[2].Uri.AbsolutePath);
            Assert.Equal(2, clock.Delays.Count);
            Assert.All(clock.Delays, delay => Assert.Equal(TimeSpan.FromSeconds(2), delay));
        }

        [Fact]
        public async Task FetchPageAsync_NetworkFailure_ReturnsError()
        {
            var handler = CreateStandardHandler(request =>
            {
                if (request.RequestUri!.AbsolutePath == "/game/balatro/")
                {
                    throw new HttpRequestException("connection reset");
                }

                return null;
            });
            using var client = CreateClient(handler);

            var result = await client.FetchPageAsync("balatro", TimeSpan.FromSeconds(2), CancellationToken.None);

            Assert.Equal(PageFetchOutcome.Error, result.Outcome);
            Assert.Contains("Could not reach Metacritic", result.Message);
        }
    }
}
