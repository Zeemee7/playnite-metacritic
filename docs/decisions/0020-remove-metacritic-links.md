# 0020: Remove Metacritic links from all games

## Context
The requirements add the ability to remove Metacritic links for all games. The plugin uses the presence of a Metacritic link as its persisted provenance marker for "fetched from Metacritic" (used by missing-scores sync and clearing non-Metacritic scores). Removing links is therefore both a cleanup action and a deliberate provenance reset; it must not require online lookups or destroy non-Metacritic links.

## Options
- **Remove every link from every game**
  - Pros: simplest database operation.
  - Cons: destroys store and user links unrelated to Metacritic; unacceptable.
- **Remove only Metacritic links (canonical, legacy and subpage forms), with confirmation**
  - Pros: preserves other links and scores; uses the existing link parsing to recognize all Metacritic URL shapes; one confirmation protects a bulk change; the game's Metacritic-sourced marker is clearly gone, so the existing missing-score and clear-non-Metacritic-score rules apply consistently afterwards.
  - Cons: after removal, games with existing scores are again eligible for missing-scores sync and clear-non-Metacritic-scores because the provenance marker is gone; the confirmation explains this consequence.
- **Require per-game removal only**
  - Pros: fewer bulk destructive operations.
  - Cons: does not satisfy the requirement to remove links for all games; tedious for large libraries.

## Decision
Add **Extensions → Metacritic Score → Remove Metacritic links from all games**. The Playnite plugin collects all games as `GameScoreTarget` records, selects those with a Metacritic link via `SyncTargets.WithMetacriticLinks` (using `MetacriticSlug.TryExtractSlugFromUrl`, so canonical, legacy and subpage URLs are recognized), shows a Yes/No confirmation with the affected count (`SyncTargets.FormatRemoveLinksConfirmationMessage`), and runs `LinkRemoveRunner` under the existing single-operation lock.

`IGameLinkWriter` gains `RemoveMetacriticLinks(gameId)`. `PlayniteGameScoreWriter` removes only links that parse as Metacritic links from the game's `Links`, preserves all other links and scores, marks the game modified and updates it. `LinkRemoveRunner` filters targets again, reports per-game failures to the log, emits a completion/stop/cancel bell notification (`metacritic-score-remove-links`), and shows an informational notification without database writes when no game has a Metacritic link. The action requires no online-lookup opt-in, like clearing scores.
