# 0018: Score update semantics, failed lookups and link gating

## Context
The score-matching requirements were refined to make the ownership of score changes explicit:
- Failed lookups (not found, blocked, or network error) must never clear existing scores.
- A successful match updates scores and adds the canonical Metacritic link only when it provides a numeric score or explicitly reports `tbd` for one; a match with no score data and no `tbd` adds no link.
- Numeric scores overwrite existing Critic and Community scores unconditionally, and `tbd` clears the respective existing score regardless of its provenance. Omitted or unparseable values keep the existing score.
- Playnite's on-demand metadata provider must never clear scores itself; it returns no value for unavailable, `tbd`, absent or failed scores so Playnite's provider priority decides whether another provider supplies them. Only explicit sync and clear actions mutate existing scores.
- A score cleared because of `tbd` still counts as a missing Metacritic score for later missing-scores syncs.

Decisions 0013 and 0016 already covered canonical link saving, score mapping and `tbd` clearing, but their wording implied a link on every successful match and did not explicitly separate metadata-download behavior from explicit synchronization. This decision refines those rules without changing the canonical link format, score scales or `tbd` detection.

## Options
- **Keep adding the canonical link on every successful match**
  - Pros: no code change.
  - Cons: records a Metacritic link for pages that supplied no scores and no `tbd`, contrary to the new requirement and making the link marker misleading.
- **Treat omitted or unparseable values like `tbd` and clear them**
  - Pros: one simple "no value means clear" rule.
  - Cons: risks wiping valid existing scores on partial or malformed pages where Metacritic did not explicitly report `tbd`.
- **Centralize the "provides or clears a score" rule in `ScoreLookupResult` and use it in both explicit sync and the metadata provider**
  - Pros: one tested rule (`CriticScore`, `CommunityScore`, `CriticScoreIsTbd` or `CommunityScoreIsTbd` present); no duplicate conditions between Core and the plugin; failed outcomes and found pages without score data naturally perform no writes and add no link; the provider returns only values/links and never mutates the game.
  - Cons: adds one small derived property to the lookup model.
- **Let the metadata provider write score changes directly to Playnite's database**
  - Pros: could force `tbd` clearing during metadata downloads.
  - Cons: bypasses Playnite's metadata transaction and provider priority; directly violates the requirement that metadata downloads never clear scores themselves.

## Decision
Add `ScoreLookupResult.ProvidesOrClearsScore` as true when a successful lookup returned a Critic score, a Community score, or an explicit `tbd` flag for either score. It is false for found pages with no score data and no `tbd`, and for every unsuccessful outcome.

- **Explicit synchronization (`ScoreSyncRunner`)**: on a successful match, `ProvidesOrClearsScore` gates both score updates and canonical link addition. Numeric values overwrite existing scores; `tbd` fields become `null`; fields omitted or unparseable keep the game's current value. The canonical link is added only when the game has no Metacritic link. Not-found, blocked and error outcomes never call the score or link writer, so existing scores remain untouched.
- **Metadata provider (`MetacriticScoreProvider`)**: `GetCriticScore`/`GetCommunityScore` return `null` when the lookup failed, was not found, is absent, or is explicitly `tbd`, and expose numeric scores otherwise. `GetLinks` adds the canonical Metacritic URL only when the lookup succeeded, `ProvidesOrClearsScore` is true, and no Metacritic link exists. The provider never writes to Playnite's database, leaving persistence and provider priority to Playnite. Explicit sync and clear actions remain the only paths that change existing scores.
- **Missing-score scope**: unchanged `SyncTargets.HasMissingScore` logic already treats a `null` Critic or Community score as missing, so a score cleared by `tbd` is selected again by later missing-scores syncs even if the canonical Metacritic link was added.

Unit and end-to-end Core tests cover the derived gate, unconditional numeric overwrite and `tbd` clearing, omitted/unparseable preservation, no-link behavior for unscored pages, failed-lookup score preservation, and re-selection after a `tbd` clear.
