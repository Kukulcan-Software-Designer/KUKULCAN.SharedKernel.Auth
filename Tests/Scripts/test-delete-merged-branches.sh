#!/usr/bin/env bash
set -euo pipefail

repo_root="$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)"
helper="$repo_root/.github/scripts/delete-merged-branch.sh"
tmp_dir="$(mktemp -d)"
trap 'rm -rf "$tmp_dir"' EXIT

mkdir -p "$tmp_dir/bin"
cat > "$tmp_dir/bin/git" <<'STUB'
#!/usr/bin/env bash
printf '%s\n' "$*" >> "$GIT_CALL_LOG"
STUB
chmod +x "$tmp_dir/bin/git"

export PATH="$tmp_dir/bin:$PATH"
export GIT_CALL_LOG="$tmp_dir/git-calls.log"
: > "$GIT_CALL_LOG"

for protected_branch in main Main develop Develop Develop-2; do
  GITHUB_HEAD_REF="$protected_branch" bash "$helper"
done

if [[ -s "$GIT_CALL_LOG" ]]; then
  echo "A permanent branch was incorrectly scheduled for deletion:" >&2
  cat "$GIT_CALL_LOG" >&2
  exit 1
fi

GITHUB_HEAD_REF="FEATURES/example-change" bash "$helper"

expected="push origin --delete FEATURES/example-change"
actual="$(cat "$GIT_CALL_LOG")"
if [[ "$actual" != "$expected" ]]; then
  echo "Unexpected git invocation." >&2
  echo "Expected: $expected" >&2
  echo "Actual:   $actual" >&2
  exit 1
fi

if GITHUB_HEAD_REF="" bash "$helper" 2>/dev/null; then
  echo "An empty branch name should have been rejected." >&2
  exit 1
fi

echo "PASS: permanent branches are preserved; merged feature branches remain deletable."
