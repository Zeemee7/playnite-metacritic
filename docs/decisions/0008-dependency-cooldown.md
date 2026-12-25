# 0008: Keep dependencies updated with a 4-day cooldown via Dependabot

## Context
All dependencies (package manager packages, tooling, GitHub Actions, .NET SDK) must be kept up to date, but new releases should only be adopted after a 4-day cooldown to reduce supply-chain risk.

## Options
- **Renovate**
  - Pros: very configurable (`minimumReleaseAge: "4 days"`), supports many managers.
  - Cons: requires installing/authorizing the Renovate GitHub App or self-hosting a bot; another moving part for a small repository.
- **GitHub Dependabot with `cooldown`**
  - Pros: built into GitHub, no external app or token; `cooldown.default-days` supports NuGet, .NET SDK and GitHub Actions; keeps action SHA pins and version comments updated; security updates remain immediate.
  - Cons: less configurable than Renovate; security updates intentionally bypass the cooldown.

## Decision
Use Dependabot with `cooldown.default-days: 4` and a daily schedule for the `nuget`, `dotnet-sdk` and `github-actions` ecosystems. Pin the .NET SDK in `global.json` so Dependabot can update it; pin GitHub actions to full commit SHAs with version comments so Dependabot can refresh them. Security updates are not delayed (delaying fixes would be worse for security).
