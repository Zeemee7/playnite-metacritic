> **Amended by [0018: Score update semantics, failed lookups and link gating](0018-score-update-semantics-and-link-gating.md):** the canonical link is added only when the match provides or clears at least one score, failed lookups never change scores, and metadata-provider behavior is clarified.

# 0016: Score mapping and clearing scores reported as "tbd"

## Context
Playnite stores `CriticScore` and `CommunityScore` as nullable integers on a 0-100 scale. Metacritic publishes Metascore on 0-100 and User Score on 0-10 (one decimal). The requirements now add that if Metacritic reports "tbd" for one or both scores, the respective existing Playnite scores must be cleared. The previous policy (decision 0004) kept "tbd" values as `null` and never overwrote existing scores, and the parser did not distinguish an explicit "tbd" from a score that was absent or out of range.

## Options
- **Keep treating all missing and "tbd" values as "leave existing scores unchanged"**
  - Pros: no changes needed.
  - Cons: directly violates the new requirement; stale scores would remain after Metacritic removes a score.
- **Clear the corresponding score whenever Metacritic has no value**
  - Pros: simple parser and lookup model.
  - Cons: also clears scores for missing, malformed or out-of-range data where Metacritic did not explicitly report "tbd"; risks wiping valid scores on partial pages.
- **Track an explicit "tbd" flag per score and clear only flagged fields**
  - Pros: clears exactly what the requirement specifies, keeps absent/non-numeric non-"tbd" values from overwriting existing scores, survives local caching, and is testable in Core.
  - Cons: extends the parser, page/lookup result models and cache entry schema with two boolean flags.

## Decision
Keep the scale mapping: Metacritic Metascore maps directly to `CriticScore`, and User Score is clamped to 0-10, multiplied by 10 and rounded half away from zero for `CommunityScore`. Only these two metadata fields are imported.

Detect explicit "tbd" per score in `MetacriticPageParser` when a `product-score` block contains `data-testid="global-score-tbd"` (or a value of `tbd`), and expose `CriticScoreIsTbd`/`UserScoreIsTbd` on the parsed page, `PageFetchResult`, `ScoreLookupResult` and the local `ScoreCache` entry (old cache entries default to `false`). An explicit DOM "tbd" takes precedence over a JSON-LD fallback Metascore.

`IGameScoreWriter.UpdateScores` now writes the supplied nullable values exactly, so `null` clears the respective score. `ScoreSyncRunner` computes each field as: clear to `null` when the result is explicitly "tbd"; otherwise use the fetched value when present; otherwise keep the game's current score. This clears only fields Metacritic reports as "tbd" and preserves existing scores for pages that simply omit a field. The canonical Metacritic link is still added on a successful match. Playnite's on-demand metadata provider returns `null` for "tbd" fields; explicit synchronization is the path that persists score clearing in Playnite's database.
