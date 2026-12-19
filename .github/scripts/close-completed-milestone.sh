#!/usr/bin/env bash
set -euo pipefail

repository="${GITHUB_REPOSITORY:-}"
milestone_number="${ISSUE_MILESTONE_NUMBER:-}"

if [[ -z "$milestone_number" ]]; then
  echo "The closed issue has no milestone; skipping milestone closure."
  exit 0
fi

if [[ ! "$milestone_number" =~ ^[1-9][0-9]*$ ]]; then
  echo "Invalid milestone number: $milestone_number" >&2
  exit 1
fi

if [[ -z "$repository" || -z "${GH_TOKEN:-}" ]]; then
  echo "GITHUB_REPOSITORY and GH_TOKEN are required." >&2
  exit 1
fi

if ! command -v gh >/dev/null 2>&1 || ! command -v python3 >/dev/null 2>&1; then
  echo "The GitHub CLI (gh) and Python 3 are required." >&2
  exit 1
fi

milestone_endpoint="repos/$repository/milestones/$milestone_number"
open_issues_endpoint="repos/$repository/issues?milestone=$milestone_number&state=open&per_page=100"

milestone="$(gh api "$milestone_endpoint")"
milestone_state="$(python3 -c 'import json,sys; print(json.load(sys.stdin)["state"])' <<<"$milestone")"

if [[ "$milestone_state" == "closed" ]]; then
  echo "Milestone #$milestone_number is already closed; skipping."
  exit 0
fi

if [[ "$milestone_state" != "open" ]]; then
  echo "Unexpected state for milestone #$milestone_number: $milestone_state" >&2
  exit 1
fi

open_items="$(gh api --paginate --slurp "$open_issues_endpoint")"
open_count="$(python3 -c '
import json, sys
pages = json.load(sys.stdin)
if not isinstance(pages, list) or any(not isinstance(page, list) for page in pages):
    raise SystemExit("Unexpected open-issues response from GitHub.")
print(sum(len(page) for page in pages))
' <<<"$open_items")"

if [[ "$open_count" -ne 0 ]]; then
  echo "Milestone #$milestone_number still has $open_count open issue(s)/pull request(s); keeping it open."
  exit 0
fi

# Re-read the milestone immediately before the state change. This catches
# concurrent changes reflected by GitHub's aggregate milestone counters.
milestone="$(gh api "$milestone_endpoint")"
read -r milestone_state open_count < <(python3 -c '
import json, sys
milestone = json.load(sys.stdin)
print(milestone["state"], milestone["open_issues"])
' <<<"$milestone")

if [[ "$milestone_state" == "closed" ]]; then
  echo "Milestone #$milestone_number was closed concurrently; no action required."
  exit 0
fi

if [[ "$milestone_state" != "open" || "$open_count" -ne 0 ]]; then
  echo "Milestone #$milestone_number changed during verification (state=$milestone_state, open_issues=$open_count); keeping it open." >&2
  exit 0
fi

gh api --method PATCH "$milestone_endpoint" -f state=closed >/dev/null
echo "Closed milestone #$milestone_number: no open issues or pull requests remain."
