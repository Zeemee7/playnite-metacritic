# Architecture

## Overview
The product is a Playnite 10 metadata extension (`.pext`) that provides Playnite's **Critic Score** (Metacritic Metascore) and **Community Score** (Metacritic User Score) for library games. It is a C# plugin, not a script, and uses Playnite's standard metadata, settings, notification, logging and menu extension points.

## Actors and external systems
- **Playnite user**: enables online lookups in plugin settings, configures Playnite-to-Metacritic platform mappings (priority order and default), triggers metadata downloads or explicit score synchronization (single game, filtered games, games with missing Metacritic scores, or all games), clears scores not fetched from Metacritic, removes Metacritic links from all games, confirms large syncs and bulk operations, and reads bell notifications and the status bar.
- **Playnite host (Desktop/Fullscreen, 10.x)**: loads the plugin, hosts the WPF settings view, invokes metadata providers and menu actions, stores settings, logs, and exposes the game database and notifications.
- **Metacritic/Fandom (`https://www.metacritic.com`)**: source of public game pages and `robots.txt`; accessed only through low-volume, user-enabled HTTP requests.
- **GitHub**: hosts the repository, Actions CI/release workflows, releases and Dependabot.

## Components

```mermaid
flowchart LR
    User[Playnite user] --> Playnite[Playnite 10 host]
    Playnite --> Plugin[MetacriticScore.Plugin\nnet462 / WPF]
    Plugin --> Core[MetacriticScore.Core\nnetstandard2.0]
    Core --> Metacritic[(Metacritic HTTPS)]
    Plugin --> PlayniteDb[(Playnite game database)]
    Plugin --> PlayniteStore[(Playnite settings, logs, notifications)]
    Core --> Cache[(Plugin user data cache)]
    GitHub[GitHub Actions] --> Release[.pext + SHA256 release assets]
    Dependabot[Dependabot] --> Repo[Repository dependencies]
```

### `src/MetacriticScore.Plugin` (.NET Framework 4.6.2, WPF)
Thin Playnite integration layer:
- `MetacriticScorePlugin` (`MetadataPlugin`): identity, supported fields (`CriticScore`, `CommunityScore`, `Links`), main-menu sync actions (all games, current filter, missing Metacritic scores) plus clearing scores not fetched from Metacritic and removing Metacritic links from all games, game context-menu sync, >50 game sync confirmation dialog, destructive bulk-action confirmation dialogs, shared operation lock, settings hooks and startup notification. It maps each Playnite game's platforms (from `Game.Platforms`, falling back to `PlatformIds` via the database) into every `GameScoreTarget`.
- `MetacriticScoreProvider` (`OnDemandMetadataProvider`): lazy per-game lookup for Playnite's standard metadata download, including the game's platform names; returns `null` for scores that are missing, `tbd`, absent or failed so Playnite's provider priority applies, never clears scores itself, and returns existing links plus the canonical Metacritic link (including `?platform=...` when a platform was used) only when a successful match provides or clears at least one score.
- `Settings/`: `ISettings` view model (load/save via Playnite, validation) and WPF settings view (opt-in consent, request interval, cache retention, legal links).
- `Adapters/`: Playnite logging (`LogManager`), bell notifications, game database score/link updates, and status bar progress.

### `src/MetacriticScore.Core` (.NET Standard 2.0)
Playnite-independent, testable domain logic with no third-party runtime dependencies:
- `PluginSettings` and `PlatformMapping`: opt-in flag (default off), request interval (1–30 s, default 2), cache retention (1–365 days, default 7), an ordered priority list of user-configured Playnite-platform-to-Metacritic-identifier mappings (nullable = unmapped), a nullable default Metacritic platform (`null`/None initially), validation and clamping.
- `MetacriticPlatform`: built-in list of known Metacritic platform identifiers for the settings UI, page platform marker normalization, and platform resolution from the saved settings: explicit platform in an attached Metacritic link (`?platform=...` or legacy `/game/<platform>/<slug>/`), then the highest-priority mapped Playnite platform of the game (independent of game platform order), then the configured default, otherwise none (platformless default page). There is no built-in Playnite-platform mapping table.
- `MetacriticSlug`: parses Metacritic links (slug plus optional platform, including `?platform=...` on subpages and legacy paths) and otherwise derives slug candidates from titles in order: exact slug, arabic/roman numeral-converted variants (e.g. `Spellforce 3` → `spellforce-iii`, `Quake II` → `quake-2`), then edition-stripped fallback variants (e.g. removing `Alpha Version`, `Gold Edition` or trailing parentheticals), including numeral conversion of stripped variants. Builds canonical URLs with an optional `?platform=<platform>` parameter.
- `MetacriticPageParser`: extracts only Metascore (JSON-LD `VideoGame.aggregateRating`, DOM fallback), User Score (first product-score blocks, including `global-score-tbd` elements) and the page's selected platform marker from a game page; returns `null` for missing/`tbd`/out-of-range values and rejects non-game pages. Explicit `tbd` markers set per-score `CriticScoreIsTbd`/`UserScoreIsTbd` flags.
- `MetacriticClient`: `HttpClient` wrapper with identifying user agent, `robots.txt` fetching/parsing (RFC 9309-style group selection and longest-match rules, fail closed), request throttling/serialization, response size limit, redirect host check, stop-on-blocked-status handling, and `?platform=<platform>` requests that return "not found" if the final URL, page platform marker or available score data do not match the selected platform.
- `ScoreCache`: local JSON cache of successfully found aggregate scores, per-score `tbd` flags, platform ids and timestamps keyed by slug plus platform (`score-cache.json` in plugin user data); platformless entries are separate and existing entries apply only to platformless lookups. Negative ("not found") results are never cached, so transient 404s do not stick to a game.
- `MetacriticScoreService`: consent check → candidate resolution → platform resolution → per-platform cache → platform page fetch → normalized `ScoreLookupResult` (including platform, canonical `MetacriticUrl` with `?platform=...` when used, `tbd` flags and the `ProvidesOrClearsScore` gate for score/link updates). A selected platform is never silently replaced by another platform's score.
- `SyncTargets`: target selection for games missing Metacritic scores (either score absent—including a score cleared by `tbd`—or no Metacritic link proving a prior Metacritic sync, so scores set by other metadata sources are still included), games with non-Metacritic scores (at least one score present and no Metacritic link), games with Metacritic links (for link removal), and the confirmation messages/threshold policy.
- `ScoreMessages`: shared notification text for unmatched games, including the hint to resolve them by adding the Metacritic game URL to the game's Links in Playnite.
- `ScoreSyncRunner`: iterates an explicit list of games, reports progress via `ISyncProgress`, and on successful matches that provide or clear at least one score writes scores via `IGameScoreWriter` (numeric values overwrite unconditionally, `tbd` clears, omitted/unparseable values keep existing scores) and adds canonical Metacritic links (including `?platform=...` when a platform was used) via `IGameLinkWriter` when no Metacritic link exists; failed lookups never change scores or links. It aggregates results (including unmatched game names) and emits completion/stop messages via `INotificationSink`.
- `ScoreClearRunner`: locally clears both scores of games without a Metacritic link that still have scores via `IGameScoreWriter`, logs per-game failures, and reports the result through `INotificationSink`.
- `LinkRemoveRunner`: locally removes Metacritic links (canonical, legacy and subpage forms) from games that have one via `IGameLinkWriter.RemoveMetacriticLinks`, preserving other links and scores, logs failures, and reports completion/stop messages through `INotificationSink`.

### Interfaces between layers
`IMetacriticPageClient`, `IScoreCache`, `ISyncProgress`, `INotificationSink`, `IGameScoreWriter`, `IGameLinkWriter`, and `IPluginLog` keep Core free of Playnite/WPF types and allow fakes in tests.

## Key flows
1. **Metadata download**: Playnite asks the provider for Critic Score/Community Score/Links → Core checks consent and resolves the platform and slug candidates → checks the per-slug-and-platform cache and rate limit → fetches/parses the platform-specific Metacritic game page if needed → returns integer scores (User Score × 10, rounded) or no value for missing/`tbd`/absent/failed/mismatched-platform lookups; when a successful match provides or clears a score and no Metacritic link exists, it additionally returns the canonical Metacritic URL (with `?platform=...` when a platform was used) alongside existing links. The provider never mutates existing scores, so Playnite's provider priority decides the final values.
2. **Explicit synchronization**: menu action collects all, filtered, missing-Metacritic-score or selected games with their Playnite platform names → if more than 50 games, the user confirms in a Playnite dialog → `ScoreSyncRunner` looks up each game sequentially using the resolved platform (never falling back to another platform when the selected one has no page or score) → on successful matches that provide or clear at least one score, writes scores (numeric values overwrite unconditionally, `tbd` clears, omitted/unparseable fields keep existing values) and adds the canonical Metacritic URL (including platform) to the game's links (unless a Metacritic link already exists) in Playnite's database; failed lookups never clear existing scores or add links → status bar shows `Fetched {processed}/{total} scores from Metacritic` → bell notification reports completion or why synchronization stopped, listing unmatched games with the link-resolution hint. Unmatched metadata-provider lookups also show a per-game bell notification.
3. **Clear scores not fetched from Metacritic**: main-menu action selects games with populated scores and no Metacritic link → if any qualify, the user confirms in a Playnite dialog → `ScoreClearRunner` clears both scores via `IGameScoreWriter` without contacting Metacritic or requiring online lookups → bell notification reports completion. The menu action never runs while another operation is active.
4. **Remove Metacritic links**: main-menu action selects games with a Metacritic link → if any qualify, the user confirms in a Playnite dialog → `LinkRemoveRunner` removes only Metacritic links (canonical, legacy, subpage) via `IGameLinkWriter.RemoveMetacriticLinks`, keeping other links and scores, without contacting Metacritic or requiring online lookups → bell notification reports completion. The action shares the single-operation lock; removed links also reset the provenance marker used by missing-score and clear-score selection.
5. **Settings change**: Playnite settings window edits a clone, including the default platform and Up/Down priority-ordered mapping rows derived from library platforms; on confirm validation runs, `config.json` is saved in plugin user data, and the missing-configuration notification is updated/removed. Changes affect subsequent lookups without modifying existing scores or links. `score-cache.json` is separate and managed automatically.
6. **Release**: `scripts/release.sh` tags `main` with `YYYYMMDD.HHMMSS.0.0` and pushes; the release workflow tests, builds with the tag version, packages the `.pext`, writes checksums, and creates the GitHub release.

## Technology and quality
- C# (nullable enabled), Playnite SDK 6.20.0, WPF settings view.
- Tests: xUnit on .NET 10 with synthetic fixtures, fake HTTP handlers, and end-to-end core synchronization tests; Python `unittest` for packaging/repository configuration; Bash test for the release script.
- CI/CD: GitHub Actions (pinned to commit SHAs), Python stdlib packager, GitHub CLI for release creation.
- Dependency management: GitHub Dependabot with a 4-day cooldown for NuGet, .NET SDK (`global.json`) and GitHub Actions.
