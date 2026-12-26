using System;
using System.Threading;
using System.Threading.Tasks;

namespace MetacriticScore.Core
{
    /// <summary>
    /// Resolves a game to a Metacritic page and returns its aggregate scores, using the cache
    /// when possible and honoring the user's consent and rate-limit settings.
    /// </summary>
    public sealed class MetacriticScoreService
    {
        private readonly IMetacriticPageClient pageClient;
        private readonly IScoreCache cache;
        private readonly IPluginLog log;
        private readonly Func<DateTimeOffset> clock;

        public MetacriticScoreService(
            IMetacriticPageClient pageClient,
            IScoreCache cache,
            IPluginLog log,
            Func<DateTimeOffset>? clock = null)
        {
            this.pageClient = pageClient ?? throw new ArgumentNullException(nameof(pageClient));
            this.cache = cache ?? throw new ArgumentNullException(nameof(cache));
            this.log = log ?? throw new ArgumentNullException(nameof(log));
            this.clock = clock ?? (() => DateTimeOffset.UtcNow);
        }

        public async Task<ScoreLookupResult> LookupAsync(
            GameScoreTarget game,
            PluginSettings settings,
            CancellationToken cancellationToken)
        {
            if (game == null)
            {
                throw new ArgumentNullException(nameof(game));
            }

            if (settings == null)
            {
                throw new ArgumentNullException(nameof(settings));
            }

            if (!settings.OnlineLookupEnabled)
            {
                return ScoreLookupResult.Disabled();
            }

            var candidates = MetacriticSlug.GetCandidates(game.Name, game.Links);
            if (candidates.Count == 0)
            {
                log.Debug($"Could not derive a Metacritic slug for '{game.Name}'.");
                return ScoreLookupResult.NotFound("Could not derive a Metacritic page address from the game name.");
            }

            var now = clock();
            var maxAge = settings.GetCacheRetention();
            var interval = settings.GetRequestInterval();
            var platform = MetacriticPlatform.ResolvePlatform(game, settings);
            ScoreLookupResult? lastNotFound = null;

            foreach (var slug in candidates)
            {
                cancellationToken.ThrowIfCancellationRequested();

                if (cache.TryGet(slug, platform, now, maxAge, out var cached))
                {
                    log.Debug(
                        $"Using cached Metacritic scores for '{game.Name}' ({slug}, platform={platform ?? "default"}).");
                    return cached;
                }

                log.Debug(
                    $"Looking up Metacritic scores for '{game.Name}' at slug '{slug}' (platform={platform ?? "default"}).");
                var page = await pageClient
                    .FetchPageAsync(slug, platform, interval, cancellationToken)
                    .ConfigureAwait(false);

                switch (page.Outcome)
                {
                    case PageFetchOutcome.Found:
                        cache.Store(
                            slug,
                            platform,
                            page.CriticScore,
                            page.UserScore,
                            clock(),
                            page.CriticScoreIsTbd,
                            page.UserScoreIsTbd);
                        return ScoreLookupResult.Found(
                            page.CriticScore,
                            page.UserScore,
                            slug,
                            false,
                            page.CriticScoreIsTbd,
                            page.UserScoreIsTbd,
                            platform);

                    case PageFetchOutcome.NotFound:
                        lastNotFound = ScoreLookupResult.NotFound(slug: slug);
                        continue;

                    case PageFetchOutcome.DisallowedByRobots:
                        return ScoreLookupResult.Blocked(page.Message ?? "Metacritic's robots.txt disallows this lookup.", slug);

                    case PageFetchOutcome.AccessBlocked:
                        return ScoreLookupResult.Blocked(page.Message ?? "Metacritic refused automated access.", slug);

                    default:
                        return ScoreLookupResult.Error(page.Message ?? "Metacritic lookup failed.", slug);
                }
            }

            return lastNotFound ?? ScoreLookupResult.NotFound("No matching Metacritic page was found.");
        }
    }
}
