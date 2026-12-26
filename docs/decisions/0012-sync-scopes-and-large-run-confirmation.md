# 0012: Explicit sync scopes and confirmation for large runs

## Context
The new requirements ask for fetching Metacritic scores for a single game, all games matching the current Playnite filter, and all games with missing scores. They also require a confirmation dialog before fetching scores for more than 50 games. The earlier requirement forbidding dialogs was narrowed to informational messages, so a confirmation prompt is now allowed where it prevents an unexpectedly large sequence of rate-limited requests.

## Options
- **Only rely on Playnite's metadata download and the existing "all/selected games" actions**
  - Pros: minimal UI changes.
  - Cons: does not provide filtered-games or missing-scores workflows and has no safeguard for large batches.
- **Separate runner/UI logic per scope**
  - Pros: each action can be tailored.
  - Cons: duplicates synchronization, progress and notification behavior and is harder to test consistently.
- **Drive all explicit scopes through the existing `ScoreSyncRunner`, with core target policies and one Playnite dialog adapter**
  - Pros: one tested synchronization path; target selection and the 50-game threshold live in `MetacriticScore.Core` and are unit-tested; only the actual dialog is Playnite-specific; single-game, filtered, missing-score and all-games actions behave identically.
  - Cons: Playnite menu wiring itself is thin and not covered by the .NET Core test project.

## Decision
Keep both integration paths: Playnite's metadata provider and explicit menu actions. Add main-menu actions under **Extensions → Metacritic Score** for all games, games matching the current filter (`MainView.FilteredGames`), and games with a missing Critic or Community score. The game context menu continues to synchronize the selected game(s), covering the single-game case. All explicit actions convert games to `GameScoreTarget` records and call the same `ScoreSyncRunner`.

`SyncTargets.RequiresConfirmation` returns true only when the target count is strictly greater than `50` (`ConfirmationThreshold`). `MetacriticScorePlugin` shows a Playnite `Yes/No` confirmation dialog with `SyncTargets.FormatConfirmationMessage` before starting such a run, while holding the single-run lock; declining releases the lock without starting progress or contacting Metacritic. Informational messages, completion summaries and errors remain bell notifications only; the confirmation dialog is the sole exception because it is an interactive consent check, not an informational message. `SyncTargets.WithMissingScores` treats a game as missing scores when either `CriticScore` or `CommunityScore` is `null` or the game has no Metacritic link; see decision 0014 for the Metacritic-source detection rationale. Clearing scores not fetched from Metacritic is a separate local operation with its own confirmation; see decision 0017.
