> **Note:** [0020: Remove Metacritic links from all games](0020-remove-metacritic-links.md) intentionally lets the user remove these provenance-marker links in bulk; games without them again count as missing Metacritic scores.

# 0014: Detect missing Metacritic scores by score presence and Metacritic link

## Context
The requirements clarify that "games with missing metacritic scores" means games where the Critic Score or Community Score has not been **fetched from Metacritic**. Playnite stores scores without source provenance, and other metadata providers may already have populated `CriticScore` or `CommunityScore`. The previous selection only checked whether either field was `null`, so games with complete scores from another source were skipped even though they had no Metacritic-fetched scores.

## Options
- **Keep checking only whether either score is `null`**
  - Pros: no changes needed.
  - Cons: ignores the clarified requirement and skips games whose existing scores came from another metadata source.
- **Persist a separate per-game provenance store**
  - Pros: can record exactly which fields were fetched from Metacritic.
  - Cons: adds local state beyond aggregate scores and timestamps, can drift out of sync with Playnite's metadata transactions or manual score edits, and complicates deletion/refresh handling.
- **Use score presence plus a Metacritic link as the persisted provenance marker**
  - Pros: no new storage; the required successful-match behavior already adds the Metacritic game URL to the game's links; games with scores from other sources (no Metacritic link) are correctly selected; supports canonical and legacy Metacritic URLs and stays testable in Core.
  - Cons: a manually attached Metacritic link on a game whose scores came from another source could be treated as already fetched; games whose Metacritic page genuinely has only one score remain selected as missing.

## Decision
`SyncTargets.HasMissingScore` returns true when either `CriticScore` or `CommunityScore` is `null`, or when the game has no link that resolves to a Metacritic game URL via `MetacriticSlug.TryExtractSlugFromUrl`. A successful match writes both the Metacritic scores and the Metacritic link, so a game with both scores and a Metacritic link is treated as having Metacritic-sourced scores and is skipped by the missing-scores sync action. The menu label and settings help text clarify that scores populated by another metadata source still count as missing Metacritic scores.
