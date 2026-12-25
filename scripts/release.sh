#!/usr/bin/env bash
# Creates a UTC date/time based release tag on the latest commit of main and pushes both.
set -euo pipefail

repo_root="$(git rev-parse --show-toplevel)"
cd "$repo_root"

branch="$(git symbolic-ref --short HEAD 2>/dev/null || true)"
if [[ "$branch" != "main" ]]; then
    echo "release: must be run from the 'main' branch (current: '${branch:-detached HEAD}')." >&2
    exit 1
fi

if [[ -n "$(git status --porcelain)" ]]; then
    echo "release: the working tree must be clean before creating a release." >&2
    exit 1
fi

# Push main first so the tag always points to the latest commit on the remote main branch.
git push origin main

version="$(date -u +%Y%m%d.%H%M%S).0.0"

if git rev-parse -q --verify "refs/tags/$version" >/dev/null; then
    echo "release: tag '$version' already exists." >&2
    exit 1
fi

git tag -a "$version" -m "Release $version"
git push origin "refs/tags/$version"

echo "Released $version"
