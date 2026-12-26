> **Amended by [0018: Score update semantics, failed lookups and link gating](0018-score-update-semantics-and-link-gating.md):** the canonical link is now added only when a successful match provides or clears at least one score; a found page with no score data and no "tbd" adds no link.
>
> **Further amended by [0021: Configure Metacritic platform mapping in plugin settings](0021-user-configured-platform-mapping.md) (originally 0019):** when a platform was used, the canonical URL includes `?platform=<platform>`. Links can be removed again via the action in [0020: Remove Metacritic links from all games](0020-remove-metacritic-links.md).

# 0013: Add the Metacritic game URL to game links on successful match

## Context
The requirements now state that on a successful match, the game's scores are updated and the Metacritic game URL is added to the game's links. Store-provided links are not Metacritic links, and users may already have attached a Metacritic link (possibly a legacy `/game/pc/<slug>/` form) to resolve a lookup. The plugin must add a canonical link without creating duplicates or dropping existing links.

## Options
- **Keep only score updates**
  - Pros: no database model changes.
  - Cons: directly violates the requirement and leaves matching provenance only in the local cache.
- **Overwrite all game links with the Metacritic URL**
  - Pros: simple.
  - Cons: destroys user/store links; unacceptable.
- **Append a canonical `Metacritic` link when no Metacritic link is present**
  - Pros: preserves existing links, makes future matching immediate, avoids duplicates, and uses one canonical URL shape.
  - Cons: legacy attached Metacritic links are left in their original form rather than normalized.

## Decision
Build canonical URLs with `MetacriticSlug.GetGameUrl(slug)` as `https://www.metacritic.com/game/<slug>/` and expose them as `ScoreLookupResult.MetacriticUrl`.

- **Explicit synchronization**: `ScoreSyncRunner` asks an optional `IGameLinkWriter` (defaulting to the writer when it implements the interface) to add the canonical URL after a successful match, including found pages whose scores are still `tbd`. If the game already has any Metacritic link, the runner skips adding another. `PlayniteGameScoreWriter` also defensively checks existing links, appends `Link("Metacritic", url)` when needed, marks `Modified` and updates the game in Playnite's database. A score-only update, a link-only addition, or both count as one updated game in the sync summary.
- **Metadata download**: `MetacriticScoreProvider` now exposes `MetadataField.Links` alongside Critic Score and Community Score. `GetLinks` returns the game's existing links plus the canonical Metacritic link when the lookup succeeds and no Metacritic link exists, so Playnite's metadata transaction remains in control of persisting the link and previewing changes.
