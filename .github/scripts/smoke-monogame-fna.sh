#!/usr/bin/env bash
# Runs every combination of the 2D and 3D samples on MonoGame and FNA for a few frames in a virtual display, with the software
# OpenGL driver of Mesa. The projects must be built in Release. Timings are not checked.
set -euo pipefail

cd "$(dirname "${BASH_SOURCE[0]}")/../.."

# FNA finds no visual through GLX in a virtual display, hence EGL and the alpha channel of the screen.
export SDL_VIDEODRIVER=x11 SDL_VIDEO_FORCE_EGL=1 FNA3D_FORCE_DRIVER=OpenGL LIBGL_ALWAYS_SOFTWARE=1 ALSOFT_DRIVERS=null

check() {
  local project=$1 sample output count mode status=0
  shift
  sample=$(basename "$project")
  output=$(timeout 120 xvfb-run -a -s '-screen 0 1280x720x24+32' \
    "${project}/bin/Release/net10.0/${sample}" --benchmark --frames=5 2>&1) || status=$?
  printf '%s\n' "$output"
  if [ "$status" -ne 0 ]; then
    echo "${sample} ended with exit code ${status}." >&2
    exit 1
  fi

  for count in 1,000 10,000 50,000; do
    for mode in "$@"; do
      if ! grep -Fq "| ${count} | ${mode} |" <<<"$output"; then
        echo "The report of ${sample} has no row for '${count} | ${mode}'." >&2
        exit 1
      fi
    done
  done
}

check examples/Sprite.Crowd/MonoGame.Crowd Systems Parallel Objects
check examples/Sprite.Crowd/Fna.Crowd Systems Parallel Objects
check examples/Model.Crowd/MonoGame.Crowd3D Instanced DrawCalls
check examples/Model.Crowd/Fna.Crowd3D Instanced DrawCalls
