# 0007: Date/time tag releases with custom .pext packaging

## Context
Releases must use `Major.Minor.Build.Revision` where major is UTC date `YYYYMMDD`, minor is UTC time `HHMMSS`, build and revision are `0`. A developer-machine script pushes `main`, tags the latest commit on `main`, and pushes the tag; every such tag must create a GitHub release with downloadable artifacts. Playnite's official `Toolbox.exe pack` only runs on Windows and expects a local Playnite installation, while the build/test pipeline runs on Linux.

## Options
- **Use Playnite Toolbox for packaging**
  - Pros: canonical packer and manifest verification.
  - Cons: Windows-only executable and Playnite installation dependency; cumbersome in Linux CI and requires an external binary download.
- **Commit version bumps before tagging**
  - Pros: manifest version visible in git history.
  - Cons: extra commit per release, merge/race complexity, script no longer simply tags the latest commit on `main`.
- **Tag current `main` and stamp the version at package time**
  - Pros: clean release history; version comes from the tag; assembly and manifest are stamped during the build from `GITHUB_REF_NAME`.
  - Cons: packaged manifest version differs from the source placeholder, verified by packaging tests.

## Decision
`scripts/release.sh` validates a clean `main` checkout, pushes `main`, computes `$(date -u +%Y%m%d.%H%M%S).0.0`, creates an annotated tag on `HEAD`, and pushes the tag. A GitHub Actions workflow triggered by tags matching the version shape validates the tag (`^\d{8}\.\d{6}\.0\.0$`), builds/tests, builds with `-p:Version=<tag>`, and uses `scripts/package.py` (Python stdlib) to stamp `extension.yaml`, validate required metadata, and create a root-level ZIP `.pext` containing only the plugin/core DLLs, manifest, icon and optional PDBs. The workflow attaches `MetacriticScore_<version>.pext` and `SHA256SUMS.txt` to a GitHub release via `gh release create`. Releases are non-cancellable by the developer script; the tag is the source of truth.
