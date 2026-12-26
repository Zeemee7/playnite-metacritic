# 0017: Clear scores not fetched from Metacritic

## Context
The requirements add the ability to clear Critic and Community scores of all games where those scores have not been fetched from Metacritic. They also restate the missing-scores scope as three conditions: no critic score, no community score, or scores that were not fetched from Metacritic. Decision 0014 already uses the presence of a Metacritic link as the persisted provenance marker for "fetched from Metacritic", and `SyncTargets.HasMissingScore` already implements exactly the three restated conditions, so no change is needed for that scope.

Clearing scores is a local, destructive database operation that must not require online lookups to be enabled. It must not remove scores from games that were fetched from Metacritic.

## Options
- **Persist a separate provenance store for each score field**
  - Pros: records exact per-field provenance even if links or scores are edited manually.
  - Cons: adds local state outside Playnite's metadata transactions, can drift, and contradicts the existing simple marker in decision 0014.
- **Reuse the Metacritic-link provenance marker and clear both scores on games without such a link**
  - Pros: consistent with missing-score detection and link-saving behavior, no new storage, testable in Core; legacy and canonical Metacritic URLs are recognized.
  - Cons: a manually attached Metacritic link on a game whose scores came from elsewhere is treated as Metacritic-sourced and left untouched.
- **Clear without confirmation**
  - Pros: one fewer click.
  - Cons: permanently removes user-visible scores in bulk with no opportunity to reconsider.

## Decision
Add a main-menu action under **Extensions → Metacritic Score** to clear Critic and Community scores for games whose scores were not fetched from Metacritic. `SyncTargets.HasNonMetacriticScores` selects games that have at least one populated score and no link resolving to a Metacritic game URL via `MetacriticSlug.TryExtractSlugFromUrl`. `SyncTargets.WithNonMetacriticScores` applies that filter.

Because the operation removes data, the plugin always asks for confirmation in a Playnite Yes/No dialog with the affected game count (`SyncTargets.FormatClearConfirmationMessage`) before starting, reusing the plugin's single-operation lock so a sync and a clear cannot run concurrently. No online-lookup opt-in is required. A new Core `ScoreClearRunner` filters targets again, clears both scores via `IGameScoreWriter.UpdateScores(gameId, null, null)`, logs failures per game, and reports completion through a bell notification (`metacritic-score-clear`). When nothing qualifies, it shows an informational bell notification without contacting Playnite's database. The menu action and bell notification remain the only UI; the confirmation dialog is an interactive consent check, like the large-sync confirmation in decision 0012.
