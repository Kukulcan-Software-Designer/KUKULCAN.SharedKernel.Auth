#!/usr/bin/env bash
set -euo pipefail

repo_root="$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)"
helper="$repo_root/.github/scripts/close-completed-milestone.sh"
tmp_dir="$(mktemp -d)"
trap 'rm -rf "$tmp_dir"' EXIT

mkdir -p "$tmp_dir/bin"
cat > "$tmp_dir/bin/gh" <<'STUB'
#!/usr/bin/env bash
printf '%s\n' "$*" >> "$GH_CALL_LOG"
case "$GH_SCENARIO:$*" in
  no-milestone:*) exit 99 ;;
  closed:api\ repos/*/milestones/*)
    printf '%s\n' '{"state":"closed","open_issues":0}'
    ;;
  open-issues:api\ --paginate\ --slurp\ repos/*/issues\?*)
    printf '%s\n' '[[{"number":42,"state":"open"}]]'
    ;;
  no-open-issues:api\ --paginate\ --slurp\ repos/*/issues\?*)
    printf '%s\n' '[[]]'
    ;;
  race-opened:api\ --paginate\ --slurp\ repos/*/issues\?*)
    printf '%s\n' '[[]]'
    ;;
  open-issues:api\ repos/*/milestones/*)
    printf '%s\n' '{"state":"open","open_issues":1}'
    ;;
  no-open-issues:api\ repos/*/milestones/*)
    printf '%s\n' '{"state":"open","open_issues":0}'
    ;;
  race-opened:api\ repos/*/milestones/*)
    count=0
    [[ ! -f "$GH_MILESTONE_READ_COUNT" ]] || count="$(cat "$GH_MILESTONE_READ_COUNT")"
    count=$((count + 1))
    printf '%s' "$count" > "$GH_MILESTONE_READ_COUNT"
    if [[ "$count" -eq 1 ]]; then
      printf '%s\n' '{"state":"open","open_issues":0}'
    else
      printf '%s\n' '{"state":"open","open_issues":1}'
    fi
    ;;
  no-open-issues:api\ --method\ PATCH\ repos/*/milestones/*\ -f\ state=closed)
    printf '%s\n' '{"state":"closed"}'
    ;;
  api-failure:*)
    echo "simulated API failure" >&2
    exit 1
    ;;
  *)
    echo "Unexpected gh invocation: $GH_SCENARIO $*" >&2
    exit 98
    ;;
esac
STUB
chmod +x "$tmp_dir/bin/gh"

export PATH="$tmp_dir/bin:$PATH"
export GH_CALL_LOG="$tmp_dir/gh-calls.log"
export GH_MILESTONE_READ_COUNT="$tmp_dir/milestone-read-count"
export GITHUB_REPOSITORY="Kukulcan-Software-Designer/KUKULCAN.SharedKernel.Auth"
export ISSUE_NUMBER="87"
export GH_TOKEN="test-token"

run_case() {
  local scenario="$1"
  export GH_SCENARIO="$scenario"
  : > "$GH_CALL_LOG"
  rm -f "$GH_MILESTONE_READ_COUNT"
  ISSUE_MILESTONE_NUMBER="${2:-}" bash "$helper"
}

if [[ ! -x "$helper" ]]; then
  echo "RED: expected helper does not exist yet: $helper"
  exit 1
fi

run_case no-milestone ""
if [[ -s "$GH_CALL_LOG" ]]; then
  echo "A milestone-less issue must not call the GitHub API." >&2
  exit 1
fi

if GH_SCENARIO="invalid-number" ISSUE_MILESTONE_NUMBER="0" bash "$helper" >/dev/null 2>&1; then
  echo "An invalid milestone number must be rejected." >&2
  exit 1
fi

run_case closed "7"
if grep -q -- '-f state=closed' "$GH_CALL_LOG"; then
  echo "An already closed milestone must not be patched." >&2
  exit 1
fi

run_case open-issues "7"
if grep -q -- '-f state=closed' "$GH_CALL_LOG"; then
  echo "A milestone with open issues must remain open." >&2
  exit 1
fi

run_case race-opened "7"
if grep -q -- '-f state=closed' "$GH_CALL_LOG"; then
  echo "A milestone whose open-item count changes during verification must remain open." >&2
  exit 1
fi

run_case no-open-issues "7"
if ! grep -q -- '-f state=closed' "$GH_CALL_LOG"; then
  echo "A milestone with no open issues should be closed." >&2
  exit 1
fi

export GH_SCENARIO="api-failure"
if ISSUE_MILESTONE_NUMBER="7" bash "$helper" >/dev/null 2>&1; then
  echo "API failures must fail closed." >&2
  exit 1
fi

echo "PASS: milestone auto-closure safeguards."
