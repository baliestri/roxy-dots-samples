#!/usr/bin/env bash
# Fails when ReSharper reports a finding in the projects that only Roxy.Samples.Stride.slnx has, or would format them
# differently. The solution must be built in Debug, and the formatted files are left in place.
set -euo pipefail

cd "$(dirname "${BASH_SOURCE[0]}")/../.."
report=artifacts/inspection/stride.sarif
mkdir -p "$(dirname "$report")"

dotnet jb inspectcode Roxy.Samples.Stride.slnx --no-build --properties:Configuration=Debug --format=Sarif \
  --output="$report" --include="examples/Stride.Crowd/**;tests/Stride.Crowd.Tests/**"
jq -r '.runs[].results[] | "\(.locations[0].physicalLocation.artifactLocation.uri):\(.locations[0].physicalLocation.region.startLine // 1) [\(.ruleId)] \(.message.text)"' "$report"
[ "$(jq '[.runs[].results[]] | length' "$report")" -eq 0 ]

before=$(git diff -- examples/Stride.Crowd tests/Stride.Crowd.Tests)
dotnet jb cleanupcode --profile="Built-in: Full Cleanup" \
  --include="examples/Stride.Crowd/**.cs;tests/Stride.Crowd.Tests/**.cs" Roxy.Samples.Stride.slnx
[ "$(git diff -- examples/Stride.Crowd tests/Stride.Crowd.Tests)" = "$before" ]
