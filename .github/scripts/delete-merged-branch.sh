#!/usr/bin/env bash
set -euo pipefail

branch="${GITHUB_HEAD_REF:-}"

if [[ -z "$branch" ]]; then
  echo "GITHUB_HEAD_REF is empty; refusing to delete a branch." >&2
  exit 1
fi

case "$branch" in
  main|Main|develop|Develop|Develop-2)
    echo "Preserving permanent branch: $branch"
    exit 0
    ;;
esac

echo "Deleting merged branch: $branch"
git push origin --delete "$branch"
