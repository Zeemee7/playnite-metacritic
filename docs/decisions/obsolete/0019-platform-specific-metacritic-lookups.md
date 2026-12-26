> **Obsolete:** Superseded by [0021: Configure Metacritic platform mapping in plugin settings](../0021-user-configured-platform-mapping.md). The built-in mapping table, Playnite platform order and implicit platformless fallback were replaced by user-configured, priority-ordered mappings and a separate default platform. Platform verification, URL formats and per-platform caching remain in force via 0021.

# 0019: Select Metacritic platform per game with a built-in mapping table

## Context
Metacritic publishes separate scores per platform, and the requirements now state that lookups must fetch the score for the playable platform instead of always using Metacritic's default game page. The requirements also demand:
- a built-in mapping from Playnite platform names (including aliases and vendor groups such as `Xbox Series X|S`) to Metacritic platform identifiers, with no user configuration;
- precedence for a platform explicitly given by an attached Metacritic link, then the first mapped Playnite platform, then the platformless default page;
- platform-specific URLs (`?platform=<platform>`), legacy link formats, and acceptance of `?platform=...` on subpages;
- not falling back to another platform's score when the selected platform has no page/score or Metacritic redirects or serves a different platform's page;
- caching keyed by slug and platform, with existing platformless cache entries reserved for platformless lookups;
- platform selection on every lookup path (metadata downloads, single/filtered/missing-scores sync).

## Options
- **User-configured platform mapping**
  - Pros: can handle unusual platform names and future Metacritic identifiers without code changes.
  - Cons: violates the "no user configuration required" requirement, adds settings UI complexity and makes large libraries fail until configured.
- **Always use Metacritic's default game page**
  - Pros: no mapping or platform parsing needed.
  - Cons: returns the wrong platform's score for multi-platform games and directly violates the requirement.
- **Built-in alias map plus attached-link override, Playnite platform order and safe default fallback**
  - Pros: works without configuration for common Playnite platform names, aliases and vendor groups (`PC (Windows)` → `pc`, `PlayStation 5` → `playstation-5`, `Xbox Series X|S` → `xbox-series-x`, `Nintendo Switch` → `nintendo-switch`); respects user-provided links; keeps the existing platformless behavior when no platform is mapped; deterministic and unit-testable in Core.
  - Cons: the table must be maintained as Playnite/Metacritic add platforms; platform verification depends on Metacritic's page markup and URL shape.
- **Verify the selected platform using only the request URL**
  - Pros: simplest client implementation.
  - Cons: misses a 200 response that serves another platform's page at the same URL.
- **Verify the final URL and the page's platform marker, and reject unscored platform pages**
  - Pros: enforces "no other platform's score" even when Metacritic redirects or renders a different platform; still accepts legacy `/game/<platform>/<slug>/` URLs; explicit `tbd` pages remain valid matches.
  - Cons: if Metacritic changes its platform selector markup, verification may need updating (falls back to the review-count link's `?platform=` parameter when the selector is absent).

## Decision
Add `MetacriticPlatform` in Core with a built-in, normalized alias table (case/whitespace insensitive, including vendor prefixes and groups) and `ResolvePlatform(GameScoreTarget)`:
1. First attached Metacritic link with an explicit platform wins — `?platform=<id>` on any game URL/subpage, else the legacy `/game/<platform>/<slug>/` path.
2. Otherwise the first Playnite platform with a mapping is used.
3. Otherwise the lookup uses the platformless `https://www.metacritic.com/game/<slug>/` page.

`MetacriticSlug.TryParseGameLink` extracts both slug and platform from current/legacy links; `GetGameUrl(slug, platform)` produces `https://www.metacritic.com/game/<slug>/?platform=<platform>` when a platform was used, and `ScoreLookupResult.MetacriticUrl` uses it so saved canonical links carry the platform.

`MetacriticClient` validates the platform id, requests the platform query URL while still checking `robots.txt` against the `/game/<slug>/` path, and treats the lookup as not found when the final URL no longer carries the requested platform, when the page's platform selector (or review-count link fallback) identifies a different platform, or when a platform-specific page has neither a score nor an explicit `tbd`. It never retries another platform. `ScoreCache` keys entries by slug plus platform, stores the platform in each entry, and keeps pre-existing platformless entries accessible only to platformless lookups.

The Playnite plugin passes game platform names (from `Game.Platforms`, falling back to `Game.PlatformIds` resolved through the database) in every `GameScoreTarget` and in the metadata provider, so all sync scopes and metadata downloads share the same selection logic. This refines decision 0013's canonical link format.
