#!/usr/bin/env bash
# Exercises scripts/release.sh against a temporary bare repository and a fake UTC clock.
set -euo pipefail

script_dir="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
release_script="$script_dir/../scripts/release.sh"
temp_dir="$(mktemp -d)"
trap 'rm -rf "$temp_dir"' EXIT

export GIT_CONFIG_NOSYSTEM=1
export GIT_CONFIG_GLOBAL="$temp_dir/gitconfig"
git config --global user.name "Release Test"
git config --global user.email "release-test@example.com"
git config --global init.defaultBranch main

bare="$temp_dir/origin.git"
work="$temp_dir/work"
fake_bin="$temp_dir/bin"
mkdir -p "$fake_bin"
git init --bare --quiet "$bare"
git init --quiet "$work"
cd "$work"
git remote add origin "$bare"

cat > "$fake_bin/date" <<'EOF'
#!/usr/bin/env bash
if [[ "${1:-}" != "-u" || "${2:-}" != "+%Y%m%d.%H%M%S" ]]; then
    echo "unexpected date invocation: $*" >&2
    exit 1
fi
echo "${FAKE_DATE_TIME:-20261218.230055}"
EOF
chmod +x "$fake_bin/date"

echo "initial" > file.txt
git add file.txt
git commit --quiet -m "chore: Initial commit"
git push --quiet -u origin main

fail() {
    echo "FAIL: $*" >&2
    exit 1
}

# Dirty working tree must be rejected without tagging.
echo "dirty" >> file.txt
if "$release_script" >/dev/null 2>&1; then
    git checkout -- file.txt
    fail "release script accepted a dirty working tree"
fi
git checkout -- file.txt
if git rev-parse -q --verify "refs/tags/20261218.230055.0.0" >/dev/null; then
    fail "release script created a tag despite failing"
fi

# Non-main branch must be rejected.
git checkout --quiet -b feature
if "$release_script" >/dev/null 2>&1; then
    git checkout --quiet main
    fail "release script accepted a non-main branch"
fi
git checkout --quiet main

# Successful release: pushes main and an annotated UTC date/time tag pointing at the same commit.
expected_version="20261218.230055.0.0"
output="$(PATH="$fake_bin:$PATH" "$release_script")"
[[ "$output" == *"Released $expected_version"* ]] || fail "unexpected output: $output"

local_head="$(git rev-parse main)"
remote_main="$(git --git-dir="$bare" rev-parse main)"
tag_commit="$(git --git-dir="$bare" rev-parse "refs/tags/$expected_version^{commit}")"
tag_type="$(git --git-dir="$bare" cat-file -t "refs/tags/$expected_version")"

[[ "$local_head" == "$remote_main" ]] || fail "remote main does not match local main"
[[ "$tag_commit" == "$remote_main" ]] || fail "release tag does not point at the latest commit on main"
[[ "$tag_type" == "tag" ]] || fail "release tag is not an annotated tag"

# A tag pushed before a new commit must tag the new latest commit on main.
echo "second" > second.txt
git add second.txt
git commit --quiet -m "feat: Add second file"
second_head="$(git rev-parse main)"
second_version="20261218.230056.0.0"
PATH="$fake_bin:$PATH" FAKE_DATE_TIME="20261218.230056" "$release_script" >/dev/null
# A duplicate version is rejected when the same timestamp is reused.
if PATH="$fake_bin:$PATH" FAKE_DATE_TIME="20261218.230056" "$release_script" >/dev/null 2>&1; then
    fail "release script accepted an existing tag"
fi
[[ "$(git --git-dir="$bare" rev-parse main)" == "$second_head" ]] || fail "remote main was not updated"
[[ "$(git --git-dir="$bare" rev-parse "refs/tags/$second_version^{commit}")" == "$second_head" ]] || fail "tag did not follow main"

echo "release script tests passed"
