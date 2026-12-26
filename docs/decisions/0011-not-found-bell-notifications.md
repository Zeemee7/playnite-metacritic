# 0011: Report unmatched games and link resolution via bell notifications

## Context
The score-matching requirements state that a game that still cannot be matched is reported as "not found" through Playnite's bell notification, and that the user can resolve it by adding the Metacritic game URL to the game's Links in Playnite. Previously, bulk synchronization only put a "not found" count in its completion summary without naming games or explaining the fix, and the on-demand metadata provider only logged not-found lookups.

## Options
- **Show one bell notification per unmatched game during synchronization**
  - Pros: every game is listed individually.
  - Cons: floods the bell for libraries with many unmatched games and replaces a single completion notification with noise.
- **Keep only the aggregate not-found count**
  - Pros: shortest notification.
  - Cons: does not tell the user which games failed or how to fix them, falling short of the requirement.
- **Use one actionable notification: list unmatched game names with a bounded summary during sync, and a dedicated per-game notification for metadata lookups**
  - Pros: identifies the affected games, gives the exact resolution hint ("Add the Metacritic game URL to the game's Links in Playnite"), avoids bell spam for large syncs, and remains testable through shared message formatting in Core.
  - Cons: sync notification lists at most five names plus "and N more"; the full list is written to the plugin log.
- **Use a dialog with the unmatched list**
  - Pros: can show a full interactive list.
  - Cons: violates the requirement that the plugin shows no dialogs or pop-ups.

## Decision
Keep all user attention messages in Playnite's bell notifications. `ScoreSyncRunner` collects unmatched game names, appends a `ScoreMessages.FormatNotFoundGames` line to its completion/stopped notification (first five names, "and N more" beyond that, plus the link-resolution hint), and logs the full list. `MetacriticScoreProvider` shows `ScoreMessages.FormatGameNotFound` as an info notification when a metadata lookup is not found. The settings help text also explains the link-resolution path.
