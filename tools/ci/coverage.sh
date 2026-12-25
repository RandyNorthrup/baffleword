#!/usr/bin/env bash
# SPDX-FileCopyrightText: 2025-2026 Randy Northrup
# SPDX-License-Identifier: MIT
#
# Measures how much of the game's code the tests run, and fails when it is too little.
#
#   coverage.sh           runs the tests with coverage (about an hour), then reports
#   coverage.sh report    reports on what is already in artifacts/coverage, as CI does with its test jobs' results
#
# The look gates (ReadabilityGateRenderTests) are left out: they draw the same screens again in every look and size.
set -euo pipefail
cd "$(dirname "$0")/../.."

if [ "${1:-all}" != report ]; then
  rm -rf artifacts/coverage
  # Counting makes the code slower, so frame times are only reported, as on CI's shared machines.
  export CI=true
  dotnet test --configuration Release --settings tools/ci/coverage.runsettings --results-directory artifacts/coverage/all \
    --filter 'FullyQualifiedName!~ReadabilityGateRenderTests&LookGateSize!=Large&LookGateSize!=FourK'
fi

dotnet tool restore
dotnet reportgenerator \
  "-reports:artifacts/coverage/*/*/coverage.cobertura.xml" \
  "-targetdir:artifacts/coverage/report" \
  "-reporttypes:TextSummary;MarkdownSummaryGithub;Cobertura" \
  "-assemblyfilters:+Baffleword*;-*Tests" \
  "-filefilters:-*.g.cs" \
  "minimumCoverageThresholds:lineCoverage=${LINES_WANTED:-90}" \
  "minimumCoverageThresholds:branchCoverage=${BRANCHES_WANTED:-80}"
head -25 artifacts/coverage/report/Summary.txt
