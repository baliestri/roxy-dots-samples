#!/usr/bin/env bash
# Runs every combination of the Stride sample for a few frames in a virtual display, with the software Vulkan driver of
# Mesa (lavapipe). The project must be built in Release. Timings are not checked.
set -euo pipefail

cd "$(dirname "${BASH_SOURCE[0]}")/../.."
folder=examples/Stride.Crowd/bin/Release/net10.0/linux-x64

# devenv sets its own driver. Fedora adds the architecture to the name.
if [ -z "${VK_DRIVER_FILES:-}" ]; then
  drivers=(/usr/share/vulkan/icd.d/lvp_icd*.json)
  VK_DRIVER_FILES="${drivers[0]}"
fi
if [ ! -f "$VK_DRIVER_FILES" ]; then
  echo "The lavapipe Vulkan driver of Mesa is not installed." >&2
  exit 1
fi
export VK_DRIVER_FILES STRIDE_GRAPHICS_SOFTWARE_RENDERING=1 SDL_VIDEODRIVER=x11 ALSOFT_DRIVERS=null

# The engine looks for its data beside the executable.
status=0
output=$(cd "$folder" && timeout 240 xvfb-run -a -s '-screen 0 1280x720x24' ./Stride.Crowd --benchmark --frames=5 2>&1) || status=$?
printf '%s\n' "$output"
if [ "$status" -ne 0 ]; then
  echo "The sample ended with exit code ${status}." >&2
  exit 1
fi

for count in 1,000 10,000 50,000; do
  for mode in Crowd StrideEntities; do
    if ! grep -Fq "| ${count} | ${mode} |" <<<"$output"; then
      echo "The report has no row for '${count} | ${mode}'." >&2
      exit 1
    fi
  done
done
