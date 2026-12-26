<p align="center">
  <img src="assets/logo.png" alt="Metacritic Score Playnite Plugin logo: a stylized 95 score badge" width="144" />
</p>

# Metacritic Score Playnite Plugin

A Playnite 10 metadata extension that fetches **Critic Score** (Metacritic Metascore) and **Community Score** (Metacritic User Score, normalized to Playnite's 0–100 scale) from [Metacritic](https://www.metacritic.com) for games in your library.

## Features
- Native Playnite metadata provider (`MetadataProvider`) for `CriticScore`, `CommunityScore` and `Links`.
- Explicit **Sync Metacritic scores** actions for a single game/selected games, all games matching the current filter, games with missing Metacritic scores (no critic score, no community score, or scores not fetched from Metacritic), or all games, with status bar progress (`Fetched 120/3222 scores from Metacritic`).
- Platform-aware lookups using user-configured, priority-ordered Playnite-to-Metacritic platform mappings and a configurable default platform (with attached-link platform override), per-identifier caching, and safe "not found" handling instead of falling back to another platform's score.
- Confirmation dialog before syncing more than 50 games.
- **Clear Critic and Community scores not fetched from Metacritic** action for games without a Metacritic link (with confirmation), **Remove Metacritic links from all games** action (keeping other links and scores, with confirmation), plus clearing a respective existing score when Metacritic reports it as `tbd`.
- Successful matches that provide or clear at least one score update Critic/Community scores (numeric values overwrite unconditionally, `tbd` clears the respective score) and add the canonical Metacritic game URL (including `?platform=...` when a platform was used) to the game's Links when no Metacritic link is present. Failed lookups never clear existing scores; metadata downloads never clear scores themselves and return no value for missing, `tbd` or failed scores so Playnite's provider priority applies.
- All configuration in Playnite's standard plugin settings UI: explicit legal opt-in (off by default), request interval, cache retention, default Metacritic platform, and reorderable per-library-platform Metacritic mappings.
- Logging via Playnite's logger; informational attention messages/errors via Playnite's bell notifications (no informational dialogs or pop-ups).
- Consent- and policy-aware HTTP access: `robots.txt` enforcement, rate limiting, identifying user agent, stop-on-access-denial, minimal local cache of aggregate scores and platform ids only, and game matching via existing Metacritic links or title-derived slugs with arabic/roman numeral, edition-suffix and trailing-parenthetical fallbacks (never Metacritic search).
- Unmatched games are reported as not found via bell notifications, with guidance to add the Metacritic game URL to the game's Links in Playnite.

## Install and use
Download the latest `.pext` from the [GitHub Releases](https://github.com/Zeemee7/playnite-metacritic/releases) page and install it in Playnite 10. Then open Playnite settings → Add-ons → Extensions settings → Metadata providers → **Metacritic Score**, review the notice, enable online lookups, and configure platform mappings and the default platform if desired. Scores can be fetched through Playnite's metadata download or **Extensions → Metacritic Score** (all games, current filter, missing Metacritic scores, clearing scores not fetched from Metacritic, removing Metacritic links, or a single game via its context menu). See [docs/setup.md](docs/setup.md) for developer setup and detailed usage.

## Legal notice
This project is not affiliated with or endorsed by Metacritic or Fandom. Metacritic is operated by Fandom, and its Terms of Use restrict automated access; online lookups are therefore disabled by default and require explicit user opt-in. Use the feature only for personal, non-commercial purposes where your usage complies with Metacritic's terms or where you have permission. The plugin only requests individual game pages for aggregate scores, respects `robots.txt`, and does not bypass access controls. See [docs/decisions/0002-metacritic-legal-compliance.md](docs/decisions/0002-metacritic-legal-compliance.md).

## Documentation
- [Setup and development](docs/setup.md)
- [Architecture](docs/architecture.md)
- [Architecture decisions](docs/decisions/)

## License
[MIT](LICENSE)
