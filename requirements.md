# Requirements

## General Requirements
- The project is called "Metacritic Score Playnite Plugin".
- The project's logo is a stylized "95" score badge.
- The goal of the project is to provide a playnite metadata extension that fetches the "Critic Score" and "User Score" from [Metacritic](https://www.metacritic.com). Playnite's "Critic Score" is taken from Metacritic's "Metascore", and Playnite's "Community Score" is taken from Metacritic's "User Score".
- Metacritic's legal framework and terms of use must be upheld and respected.

## Score matching
- Games must be matched to their Metacritic game page: an attached Metacritic link on the Playnite game takes precedence; otherwise the page is derived from the game title:
  1. The exact title slug is tried.
  2. If no match is found, try replace arabic numbers with roman numbers and vice-versa (e.g. "Spellforce 3" → `spellforce-iii`, "Quake II" → `quake-2`).
  3. If still no match is found, ignore common edition/version suffixes and trailing parentheticals (e.g. "Hello Neighbor Alpha Version" → `hello-neighbor`, "Quake II (Original)" → `quake-ii`, "The Talos Principle: Gold Edition" → `the-talos-principle`).
- If a game still cannot be matched, the plugin reports it as "not found" via the bell notification, and the user can resolve it by adding the Metacritic game URL to the game's links in Playnite. Existing scores are never cleared by a failed lookup (not found, blocked, or network error).
- On a successful match that provides or clears at least one score, the scores of the Playnite game are updated, and the Metacritic game URL is added to the game's links (if not already present). A match with no score data and no "tbd" adds no link.
- On a successful match, numeric Metacritic scores overwrite the existing Critic and Community scores unconditionally. If Metacritic reports "tbd" for one or both scores, the respective existing scores are cleared, regardless of where they came from. A score that Metacritic omits or returns unparseable keeps its existing value.
- When Playnite requests metadata through the plugin's metadata provider, the plugin never clears scores itself; it returns no value for scores that are not found, "tbd", absent, or failed, so Playnite's provider priority determines whether another provider supplies a value. Only the explicit sync and clear actions change existing scores.
- A score cleared because of "tbd" leaves the game counted as having a missing Metacritic score, so later missing-scores syncs check it again.

## User interface
- It is possible to get Metacritic scores for
  - a single game
  - all games that match the current filter
  - all games with missing metacritic scores. These are all games for which one of the statements is true:
    - There is no critic score.
    - There is no community score.
    - The scores are there, but they have not been fetched **from Metacritic**.
- If the Metacritic score is about to be fetched for more than 50 games, the user is prompted (via dialog) to confirm it.
- It is possible to clear critic and community score of all games where they have not been fetched from Metacritic.

## Playnite extension
- It is a plugin, not a script (see the [Playnite extension introduction](https://api.playnite.link/docs/tutorials/extensions/intro.html) for a reasoning).
- The plugin's name is "Metacritic Score".
- The plugin's logo is the same as the project logo.
- The plugin's author is "Simon Erhardt".
- All configuration for the extension can be made in the respective settings UI in Playnite (at the most common place a user would expect it).
- The plugin writes logs for its actions in a way and to the place where it's usual for Playnite plugins.
- If something requires the user's attention (e.g. missing configuration or errors), it's added as a message that shows under the "bell" icon in Playnite, as other plugins do.
- The plugin does not show any dialogs or popups to display informational messages.
- During synchronization, the plugin shows the progress in Playnite's status bar (like "Fetched 120/3222 scores from Metacritic").

## Deployment
- There is a release script that can be run on the developer machine. It creates a release version with `Major.Minor.Build.Revision` scheme, using the UTC date as major (`YYYYMMDD`), the UTC time as minor (`HHMMSS`), and `0` as build and revision, for example `20261218.230055.0.0` for a version created on 2026-12-18 23:00:55 UTC. It pushes main and adds/pushes a tag on the latest commit on `main` using that version number. Everytime such a tag is pushed, a GitHub release is created. On the release page, all release artifacts can be downloaded.

## Repository
- Adhere to the guidelines of conventional commits, but use sentence case for the subject. Example: `feat: Add button`.
- The repository is hosted on GitHub.
- All dependencies (Docker, package manager, dependencies etc.) of the project are kept up-to-date with a cool-down phase of 4 days.
