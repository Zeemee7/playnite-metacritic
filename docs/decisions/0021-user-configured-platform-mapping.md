# 0021: Configure Metacritic platform mapping in plugin settings

## Context
Metacritic publishes scores per platform, and the requirements changed from a built-in Playnite-to-Metacritic alias table to explicit user configuration:
- the plugin settings must list the Playnite platforms used by at least one game in the library;
- each listed Playnite platform can be mapped to a Metacritic platform identifier from a built-in list of known identifiers, or left unmapped;
- the mapping list is ordered by priority, must be reorderable by the user, and the highest-priority mapped Playnite platform of a game wins regardless of the platform order on the game;
- a separate default setting selects one Metacritic platform identifier (or `None`, initially) for games without any mapped Playnite platform, including games without a platform;
- an explicit platform in an attached Metacritic link still takes precedence over all configuration, and a selected platform must never fall back to another priority level or the default when Metacritic has no page/score for it;
- settings changes apply to subsequent lookups without mutating existing game scores or links, and caching stays keyed by the resolved Metacritic platform identifier;
- all existing URL format, legacy link, page platform verification, "not found" and per-platform cache requirements remain.

## Options
- **Keep a built-in mapping table**
  - Pros: no configuration required.
  - Cons: directly contradicts the new requirement, cannot adapt to arbitrary library platform names, and makes saved settings non-authoritative.
- **User-configured ordered mapping list plus separate default in plugin settings** (chosen)
  - Pros: settings are authoritative; handles any library platform name; priority is explicit and independent of Playnite platform order; a configurable default covers unmapped/no-platform games; the known identifier list keeps the UI simple; behavior is deterministic and unit-testable in Core.
  - Cons: platform-specific lookups stay platformless until the user configures mappings or a default, as explicitly required.
- **Map platforms per game instead of globally**
  - Pros: maximum per-game control.
  - Cons: not requested, cumbersome for large libraries, mixes configuration into game metadata, and does not provide a priority/default model.
- **Store mappings in an unordered dictionary**
  - Pros: simple lookup by platform name.
  - Cons: cannot express or persist priority order, so reordering and deterministic multi-platform resolution would be impossible.
- **Represent `None` with a sentinel string instead of a nullable identifier**
  - Pros: explicit serialized value.
  - Cons: sentinel values leak into lookup code; a nullable `DefaultMetacriticPlatform` (`null` = platformless default page) is simpler and matches JSON absence naturally.
- **List every possible Playnite platform in settings**
  - Pros: no dynamic library query needed.
  - Cons: violates the requirement to list only platforms used by at least one library game and creates a noisy settings page.

## Decision
- Add `PlatformMapping` (`PlaynitePlatform`, nullable `MetacriticPlatform`) and extend `PluginSettings` with an ordered `List<PlatformMapping> PlatformMappings` (highest priority first) and nullable `DefaultMetacriticPlatform` (initially `null`, meaning `None`). `Clone()` deep-copies both; `Validate()` checks identifier format and rejects blank/duplicate Playnite platform entries while allowing unmapped entries.
- Remove the built-in Playnite-name alias table from `MetacriticPlatform`. Keep a built-in `KnownPlatformIds` list solely as the choices offered by the settings UI (for example `pc`, `playstation-5`, `nintendo-switch`, `xbox-series-x`). Validation accepts any syntactically valid identifier so saved settings remain authoritative if new Metacritic identifiers appear before the list is updated.
- `MetacriticPlatform.ResolvePlatform(game, settings)` resolves: explicit platform from an attached Metacritic link (`?platform=...` or legacy path) → first mapping in priority order whose Playnite platform is present on the game and has a mapped Metacritic identifier → configured default → `null` (platformless page). Game platform order is irrelevant. `MetacriticScoreService` passes the current settings and uses the resolved identifier for cache keys, requests and canonical links; it never retries another configured platform when the chosen one is not found.
- The plugin settings view model derives its editable mapping rows from the distinct Playnite platforms used by library games (`Game.Platforms`, falling back to `Game.PlatformIds`), preserving saved order for known platforms and appending new library platforms as `Unmapped` in alphabetical order. Rows offer `Unmapped` plus the known identifiers, and Up/Down buttons reorder priority; the default ComboBox offers `None` plus the known identifiers. Saving writes the rows back to `PlatformMappings`.
- Page platform marker parsing keeps verifying that Metacritic served the requested platform, but normalizes page markers without the removed Playnite alias table (slugifying the marker and matching it against known identifiers). URL formats, platformless cache separation and no-fallback behavior from the superseded decision remain unchanged.

The remaining parts of decision 0013's canonical link format (including `?platform=...` when a platform was resolved) still apply.
