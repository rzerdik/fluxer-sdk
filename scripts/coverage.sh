#!/usr/bin/env bash
# Merges the cobertura reports produced by `dotnet test --coverage` and fails
# when line coverage of src/ (generated *.g.cs excluded) drops below the threshold.
# ReportGenerator's -minimumCoverageThresholds is a sponsor-only feature, so the
# gate reads the merged JsonSummary instead.
set -euo pipefail

threshold="${COVERAGE_THRESHOLD:-85}"

dotnet tool restore

dotnet reportgenerator \
  "-reports:**/TestResults/**/*.cobertura.xml" \
  "-targetdir:coverage" \
  "-reporttypes:Cobertura;MarkdownSummaryGithub;Html;JsonSummary" \
  "-assemblyfilters:+Fluxer.Sdk.*;-Fluxer.Sdk.*.Tests" \
  "-filefilters:-*.g.cs"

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
