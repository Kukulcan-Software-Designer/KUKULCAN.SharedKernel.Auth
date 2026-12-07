#!/usr/bin/env bash
set -Eeuo pipefail

SCRIPT_DIR="$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")" && pwd)"
REPO_ROOT="$(cd -- "$SCRIPT_DIR/../../.." && pwd)"
PROJECT="$REPO_ROOT/Source/KUKULCAN.SharedKernel.Auth/KUKULCAN.SharedKernel.Auth.csproj"
PROPS="$REPO_ROOT/Directory.Build.props"
OUTPUT="$REPO_ROOT/NuGet"

fail() {
  printf 'ERROR: %s\n' "$*" >&2
  exit 1
}

command -v git >/dev/null 2>&1 || fail "Git is required."
command -v dotnet >/dev/null 2>&1 || fail ".NET SDK 10 is required."
[[ -f "$PROJECT" ]] || fail "Project file not found: $PROJECT"
[[ -f "$PROPS" ]] || fail "Directory.Build.props not found: $PROPS"

cd "$REPO_ROOT"
printf '%s\n' '== KUKULCAN.SharedKernel.Auth NuGet Release Pack =='

BRANCH="$(git branch --show-current)"
[[ "$BRANCH" == "main" ]] || fail "Run this script from branch 'main'. Current branch: '$BRANCH'."

if [[ -n "$(git status --porcelain)" ]]; then
  fail "The working tree is not clean. Commit or stash changes before packaging."
fi

git fetch --prune origin main
HEAD_COMMIT="$(git rev-parse HEAD)"
REMOTE_MAIN="$(git rev-parse origin/main)"
[[ "$HEAD_COMMIT" == "$REMOTE_MAIN" ]] || fail "Local main is not identical to origin/main. Pull/reconcile main and run again."

SDK_VERSION="$(dotnet --version)"
[[ "$SDK_VERSION" == 10.* ]] || fail ".NET SDK 10 is required. Detected: '$SDK_VERSION'."

VERSION="$(sed -nE 's:.*<VersionPrefix>([^<]+)</VersionPrefix>.*:\1:p' "$PROPS" | head -n 1 | tr -d '[:space:]')"
[[ -n "$VERSION" ]] || fail "VersionPrefix was not found in Directory.Build.props."

mkdir -p "$OUTPUT"
EXPECTED_PACKAGE="$OUTPUT/KUKULCAN.SharedKernel.Auth.$VERSION.nupkg"

printf 'Repository : %s\n' "$REPO_ROOT"
printf 'Branch     : %s\n' "$BRANCH"
printf 'Commit     : %s\n' "$HEAD_COMMIT"
printf 'SDK        : %s\n' "$SDK_VERSION"
printf 'Configuration: Release\n'
printf 'Package version: %s\n' "$VERSION"
printf 'Output     : %s\n' "$OUTPUT"

dotnet restore "$PROJECT"
dotnet pack "$PROJECT" \
  --configuration Release \
  --no-restore \
  --output "$OUTPUT" \
  -p:GeneratePackageOnBuild=false

[[ -f "$EXPECTED_PACKAGE" ]] || fail "Packaging completed but expected package was not found: $EXPECTED_PACKAGE"

printf '\nPackage created successfully:\n  %s\n' "$EXPECTED_PACKAGE"
printf '  Size: %s bytes\n' "$(wc -c < "$EXPECTED_PACKAGE" | tr -d '[:space:]')"
printf '\nThe package has NOT been published to NuGet.org.\n'
