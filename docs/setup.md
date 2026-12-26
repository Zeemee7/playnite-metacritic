# Setup and development

## Prerequisites
- **Runtime for users**: Playnite 10 (Windows 10/11; tested against the Playnite 10.68 SDK line, `PlayniteSDK` 6.20.0).
- **Development and tests**: .NET 10 SDK (pinned by `global.json`; `rollForward: latestFeature`), Python 3, Bash/Git. Playnite itself is not required to build or test.
- The plugin project targets `.NET Framework 4.6.2` and uses `Microsoft.NETFramework.ReferenceAssemblies`, so it builds on Linux as well as Windows.

## Build, test and package
```bash
dotnet restore MetacriticScore.sln
dotnet test tests/MetacriticScore.Core.Tests/MetacriticScore.Core.Tests.csproj -c Release
dotnet build src/MetacriticScore.Plugin/MetacriticScore.Plugin.csproj -c Release
python3 scripts/package.py --version 0.0.0.1 --configuration Release --output dist
python3 -m unittest discover -s tests -p "test_*.py" -v
bash tests/release-script-test.sh
```
- `scripts/package.py` validates `extension.yaml`, stamps the requested version, and creates `dist/MetacriticScore_<version>.pext` containing only the plugin/core DLLs, manifest, icon and optional PDBs. It refuses to package Playnite SDK or framework facades.
- Core tests use synthetic HTML/robots fixtures and fake HTTP handlers; they do not contact Metacritic.

## Trying the plugin in Playnite
1. Build and package as above.
2. In Playnite 10, install the `.pext` (or for developer testing, add `src/MetacriticScore.Plugin/bin/Debug/net462` as an external extension under Settings → For developers).
3. Open Playnite settings → Add-ons → Extensions settings → Metadata providers → **Metacritic Score**.
4. Read the Metacritic/Fandom notice, enable **Enable online lookups from Metacritic**, and adjust the request delay (default 2 seconds, minimum 1) and cache retention (default 7 days) if desired. Optionally choose a **Default Metacritic platform** (initial value **None**) and map each Playnite platform used by your library to a Metacritic platform identifier (or leave it **Unmapped**) in priority order using **Up**/**Down**.
5. Use one of:
   - Playnite's metadata download with **Metacritic Score** selected as source for **Critic Score**, **Community Score** and (optionally) **Links**, or
   - Extensions → Metacritic Score → **Sync Metacritic scores for all games**,
   - Extensions → Metacritic Score → **Sync Metacritic scores for games matching the current filter**,
   - Extensions → Metacritic Score → **Sync Metacritic scores for games with missing Metacritic scores**,
   - Extensions → Metacritic Score → **Clear Critic and Community scores not fetched from Metacritic** (clears scores of games without a Metacritic link after confirmation),
   - Extensions → Metacritic Score → **Remove Metacritic links from all games** (removes only Metacritic links, keeping other links and scores, after confirmation), or
   - the game context menu → Metacritic Score → **Sync Metacritic scores** for a single selected game (or multiple selected games).

Scores are requested for the resolved Metacritic platform using your saved mapping: a platform explicitly present in an attached Metacritic link (`?platform=...` or legacy `/game/<platform>/<slug>/`) takes precedence; otherwise the highest-priority mapped Playnite platform of the game is used regardless of the platform order on the game; otherwise the configured default platform is used (or Metacritic's platformless default page when the default is **None**, including for games without a platform). There is no built-in Playnite-platform mapping, and changing settings affects only subsequent lookups without modifying existing scores or links. If a platform was selected and Metacritic has no page or score for it, or serves/redirects to a different platform's page, the lookup is reported as not found and the plugin never falls back to another priority level, the default or another platform's score. Different Playnite platforms mapped to the same Metacritic identifier share cached scores; platformless cache entries remain separate.

If a sync is about to fetch scores for more than 50 games, Playnite asks for confirmation in a dialog first. Successful sync matches overwrite the Critic and Community scores with numeric Metacritic values, clear a respective existing score when Metacritic reports it as `tbd`, and keep the existing score when Metacritic omits a value or returns an unparseable one. When at least one score is provided or cleared, the canonical Metacritic game URL (`https://www.metacritic.com/game/<slug>/`, or `...?platform=<platform>` when a platform was used) is added to the game's Links if it does not already have a Metacritic link; a match with no score data and no `tbd` adds no link. Failed lookups never clear existing scores. Playnite metadata downloads only return values (never clearing existing scores themselves) and return no value for missing, `tbd` or failed scores, letting Playnite's provider priority decide. A game counts as missing Metacritic scores when it has no Critic score, no Community score, or scores that were not fetched from Metacritic (no Metacritic link); scores populated by another metadata source remain eligible until a Metacritic sync succeeds, and a score cleared by `tbd` remains eligible for later missing-scores syncs. Removing Metacritic links intentionally makes those games count as missing Metacritic scores again.

Status bar progress appears as `Fetched 120/3222 scores from Metacritic`; informational messages and errors appear under the bell icon. Plugin logs are written through Playnite's `LogManager` like other plugins. Settings are stored in Playnite's plugin data directory (`config.json`); the cache of successfully found scores (including `tbd` markers, keyed by slug and platform) is `score-cache.json` in the same directory (not-found results are not cached, so they are rechecked on the next sync; existing platformless entries apply only to platformless lookups).

Game matching uses an existing Metacritic link on the game when present, otherwise a slug derived from the title: first the exact title slug, then arabic/roman numeral-converted variants (for example, `Spellforce 3` falls back to `spellforce-iii` and `Quake II` to `quake-2`), then common edition/version suffixes and trailing parenthetical qualifiers are stripped as fallback candidates (for example, `Hello Neighbor Alpha Version` falls back to `hello-neighbor`). If a game is still not matched, the plugin reports it as not found in a bell notification, and you can resolve it by adding its Metacritic game URL to the game's Links in Playnite.

## Legal/operational notes
- Online lookups are off by default and must be explicitly enabled after reviewing Metacritic/Fandom's Terms of Use (linked in the settings view) and `robots.txt`.
- The plugin only reads individual `/game/<slug>/` pages (with `?platform=<platform>` when a platform is selected), honors `robots.txt`, rate-limits requests, stops on HTTP 401/402/403/429, never bypasses access controls, and stores only aggregate scores, platform ids and timestamps locally. See `docs/decisions/0002-metacritic-legal-compliance.md`.

## Creating a release
Requirements: clean `main` checkout, push access to `origin`, and Actions enabled on GitHub.
```bash
scripts/release.sh
```
The script pushes `main`, creates an annotated tag `YYYYMMDD.HHMMSS.0.0` from the current UTC time on the latest commit of `main`, and pushes the tag. The **Release** workflow then:
1. validates the tag shape `^\d{8}\.\d{6}\.0\.0$`,
2. runs tests, builds the plugin with `-p:Version=<tag>`, packages `MetacriticScore_<tag>.pext`,
3. writes `SHA256SUMS.txt`, and
4. creates a GitHub release with the `.pext` and checksum attached.

No version bump commit is needed; the packaged manifest and assemblies are stamped from the tag.

## Dependency maintenance
GitHub Dependabot (`.github/dependabot.yml`) checks daily for **NuGet**, **.NET SDK** (`global.json`) and **GitHub Actions** updates with `cooldown.default-days: 4`. GitHub Actions are pinned to full commit SHAs so Dependabot can update them safely. Security updates bypass the cooldown intentionally. There are no Docker images or other package managers in this repository.
