#!/usr/bin/env bash
# Runs every combination of the Godot sample for a few frames in the headless engine, on Linux x64.
# The engine is downloaded once into artifacts/godot. Timings are not checked.
set -euo pipefail

cd "$(dirname "${BASH_SOURCE[0]}")/../.."
project=examples/Godot.Crowd
cache=artifacts/godot
version=4.8
sha512=1f1c74707951bb597000bdeaabf5b2ce3df30db558abb5c6a8acd626893bd2cce17b53bca544e1f5ef7431e24670195220e77c236cf4c6eb84e07b0dd337ca6c
name="Godot_v${version}-stable_mono_linux_x86_64"
engine="${cache}/${name}/Godot_v${version}-stable_mono_linux.x86_64"

if [ ! -x "$engine" ]; then
  mkdir -p "$cache"
  curl -fsSL -o "${cache}/${name}.zip" \
    "https://github.com/godotengine/godot/releases/download/${version}-stable/${name}.zip"
  echo "${sha512}  ${cache}/${name}.zip" | sha512sum --check --strict -
  unzip -q -o "${cache}/${name}.zip" -d "$cache"
  rm "${cache}/${name}.zip"
fi

dotnet build "$project" -c Debug

# A script that fails to load never quits, hence the timeout.
status=0
output=$(timeout 180 "$engine" --headless --path "$project" -- --benchmark --frames=5 2>&1) || status=$?
printf '%s\n' "$output"
if [ "$status" -ne 0 ]; then
  echo "The sample ended with exit code ${status}." >&2
  exit 1
fi

# The engine reports most errors without ending the process.
if grep -Eq '^(SCRIPT |USER )?ERROR:' <<<"$output"; then
  echo "The engine reported errors." >&2
  exit 1
fi

for row in '1,000 \| Crowd' '1,000 \| Nodes' '10,000 \| Crowd' '10,000 \| Nodes' '50,000 \| Crowd' '50,000 \| Nodes'; do
  if ! grep -Eq "^\| ${row} \|" <<<"$output"; then
    echo "The report has no row for '${row}'." >&2
    exit 1
  fi
done
