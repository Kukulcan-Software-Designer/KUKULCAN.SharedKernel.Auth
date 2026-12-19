#!/usr/bin/env bash
set -euo pipefail

ROOT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)"
OUTPUT_DIR="$ROOT_DIR/artifacts/hostauth-coverage"

HOSTAUTH_TEST_PROJECT="$ROOT_DIR/Tests/KUKULCAN.SharedKernel.HostAuth.Tests/KUKULCAN.SharedKernel.HostAuth.Tests.csproj"
HOSTING_TEST_PROJECT="$ROOT_DIR/Tests/KUKULCAN.SharedKernel.HostAuth.Hosting.Tests/KUKULCAN.SharedKernel.HostAuth.Hosting.Tests.csproj"

rm -rf "$OUTPUT_DIR"
mkdir -p "$OUTPUT_DIR"
dotnet tool restore

run_coverage_suite() {
    local project_path="$1"
    local settings_path="$2"
    local suite_name="$3"
    local results_path="$OUTPUT_DIR/raw/$suite_name"
    local report_path="$OUTPUT_DIR/$suite_name.cobertura.xml"

    mkdir -p "$results_path"
    dotnet test "$project_path" \
        --settings "$settings_path" \
        --results-directory "$results_path" \
        --collect:"XPlat Code Coverage" \
        --verbosity minimal

    local generated_report
    generated_report="$(find "$results_path" -type f -name coverage.cobertura.xml -print -quit)"

    if [[ -z "$generated_report" ]]; then
        printf 'Coverage report was not generated for %s.\n' "$suite_name" >&2
        exit 1
    fi

    cp "$generated_report" "$report_path"
    printf 'Coverage report: %s\n' "$report_path"
}

run_coverage_suite \
    "$HOSTING_TEST_PROJECT" \
    "$ROOT_DIR/Tests/HostAuth.Hosting.coverage.runsettings" \
    "HostAuth.Hosting"

run_coverage_suite \
    "$HOSTAUTH_TEST_PROJECT" \
    "$ROOT_DIR/Tests/HostAuth.coverage.runsettings" \
    "HostAuth"

dotnet tool run reportgenerator \
    "-reports:$OUTPUT_DIR/HostAuth.cobertura.xml;$OUTPUT_DIR/HostAuth.Hosting.cobertura.xml" \
    "-targetdir:$OUTPUT_DIR/report" \
    "-reporttypes:Html;Cobertura;MarkdownSummary"

printf '\nCoverage summary:\n'
if [[ -f "$OUTPUT_DIR/report/Summary.md" ]]; then
    cat "$OUTPUT_DIR/report/Summary.md"
else
    printf 'Summary.md was not generated. See %s/report.\n' "$OUTPUT_DIR"
fi
