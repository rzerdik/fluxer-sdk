#!/usr/bin/env bash
# Merges the cobertura reports that `dotnet test --coverage --results-directory artifacts/test-results`
# wrote (only that directory is read, so delete it first to avoid stale reports) and fails
# when line coverage of src/ (generated *.g.cs excluded) drops below the threshold.
# ReportGenerator's -minimumCoverageThresholds is a sponsor-only feature, so the
# gate reads the merged JsonSummary instead and fails closed if it cannot.
set -euo pipefail

cd "$(dirname "$0")/.."

threshold="${COVERAGE_THRESHOLD:-85}"
# Library code under src/, minus test projects (src/*.Tests). Both separators are listed so the
# filter works on Windows and Linux paths.
source_filter="${COVERAGE_SOURCE_FILTER:-+*/src/*;+*\\src\\*;-*.Tests/*;-*.Tests\\*}"

dotnet tool restore

rm -rf coverage

dotnet reportgenerator \
  "-reports:artifacts/test-results/**/*.cobertura.xml" \
  "-targetdir:coverage" \
  "-reporttypes:Cobertura;MarkdownSummaryGithub;Html;JsonSummary" \
  "-assemblyfilters:+Fluxer.Sdk.*;-Fluxer.Sdk.*.Tests" \
  "-filefilters:${source_filter};-*.g.cs"

actual="$(sed -n 's/^ *"linecoverage": *\([0-9.]*\),\{0,1\}$/\1/p' coverage/Summary.json | head -n 1)"

if [ -z "$actual" ]; then
  echo "Could not read line coverage from coverage/Summary.json." >&2
  exit 1
fi

echo "Line coverage: ${actual}% (required: ${threshold}%)"

if ! awk -v a="$actual" -v t="$threshold" 'BEGIN { exit !(a + 0 >= t + 0) }'; then
  echo "Line coverage ${actual}% is below the ${threshold}% gate." >&2
  exit 1
fi
