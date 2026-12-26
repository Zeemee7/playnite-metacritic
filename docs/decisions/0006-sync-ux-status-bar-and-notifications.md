> **Amended by [0020: Remove Metacritic links from all games](0020-remove-metacritic-links.md):** adds a menu action and confirmation dialog for removing Metacritic links from all games.

# 0006: Sync UX, status bar progress and bell notifications

## Context
Users should be able to use Playnite's standard metadata download and also synchronize scores for their whole library or selected games. During synchronization the requirement asks for status bar progress like "Fetched 120/3222 scores from Metacritic". Playnite 10 exposes `Notifications` and menus publicly, but its status bar progress properties (`ProgressStatus`, `ProgressValue`, `ProgressTotal`, `ProgressActive`) are only on the internal main view model, not on `IMainViewAPI`.

## Options
- **Status bar via public API**
  - Pros: stable.
  - Cons: no such API in PlayniteSDK 6.20.0.
- **Use `Dialogs.ActivateGlobalProgress` or a custom window**
  - Pros: public API with cancel support.
  - Cons: shows a blocking dialog/pop-up, contrary to the requirement to show progress in the status bar and avoid pop-ups.
- **Use sidebar item progress**
  - Pros: public API.
  - Cons: not the status bar and adds persistent UI clutter.
- **Access the main view model's existing progress properties via reflection in an isolated adapter**
  - Pros: reuses Playnite's native status bar, progress bar and text, giving the exact required UX without dialogs.
  - Cons: depends on Playnite 10 internals (`MainViewAPI.mainModel` private field and property names); could break if Playnite changes. Falling back is harmless (logs a warning and continues synchronizing).

## Decision
Expose both integration paths: `MetadataProvider` for Playnite's metadata download (Critic Score, Community Score and Links) and "Sync Metacritic scores" menu actions (Extensions > Metacritic Score for all games, games matching the current filter and games with missing scores, plus the game context menu for the selected game(s)). During sync, `PlayniteStatusBarProgress` uses reflection on `MainViewAPI.mainModel` on the UI dispatcher to set `ProgressStatus` to `Fetched {processed}/{total} scores from Metacritic`, `ProgressValue`, `ProgressTotal` and `ProgressActive`, and degrade to a no-op with a log warning if unavailable. All informational user attention messages (disabled configuration, access blocked, errors, completion summary) go exclusively through Playnite's bell notifications; no informational dialogs are used. Confirmation dialogs are used only as interactive consent checks: synchronizing more than 50 games (0012) and clearing scores not fetched from Metacritic (0017). Clicking the missing-configuration notification opens the plugin settings.
