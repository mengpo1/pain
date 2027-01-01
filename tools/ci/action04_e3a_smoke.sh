#!/usr/bin/env bash
# ACTION-04/E3a (mengpo1/pain#59), T13: the four levels in the real game, without a player. Linux (xvfb-run) or macOS.
#  1. i01_combinee at each level: a real frame with the view widened by D during a struggle (tools/ci/check_render.py). In Easy
#     the gunman, 384 units away, is beyond the 376 that D admits there (vision x0.85, A5): the view stays at rest. The player
#     presses once per second in Easy, twice elsewhere, so that the struggle is still going on when the frame is taken;
#  2. a04_assomme at each level: the autopilot slams the door on the thug and finishes it off with the knife. While the thug
#     is still knocked out there is a struggle in Hard and Extreme, and never one in Easy and Normal;
#  3. the log gives the values of the level (none in Normal).
# Run from the root of the repository, after a Release build. --difficulty never writes the settings.
set -euo pipefail
game=src/TopDown.Desktop/bin/Release/net10.0/TopDown.dll
packs=(--mods tools/Prototypes --mod action02 --mod action03 --mod action03e1 --mod action03e2 --mod action03e3 --mod action03e4 --mod integration01 --mod action04)
launcher=()
command -v xvfb-run > /dev/null && launcher=(xvfb-run -a -s "-screen 0 1280x720x24")
PY=$(command -v python3 || command -v python)
run() { local name=$1; shift; ${launcher[@]+"${launcher[@]}"} dotnet "$game" --profile action "${packs[@]}" --mute --size "${SMOKE_SIZE:-1280x720}" --screenshot "a04e3a_$name.png" "$@" > "a04e3a_$name.log" 2>&1 || { cat "a04e3a_$name.log"; exit 1; }; grep -E "attempt|Difficulty values|Screenshot state|WARN|ERROR" "a04e3a_$name.log" || true; }
expect() { grep -qF -- "$2" "a04e3a_$1.log" || { echo "::error::$1: expected '$2'"; exit 1; }; }
reject() { if grep -qF -- "$2" "a04e3a_$1.log"; then echo "::error::$1: unexpected '$2'"; exit 1; fi; }

for level in easy normal hard extreme; do
  echo "== $level"
  mash=2; view=()
  if [ $level = easy ]; then mash=1; view=(--view-at-rest --self-test); fi
  run "combinee_$level" --level i01_combinee --difficulty $level --passive --mash $mash --frames 240
  expect "combinee_$level" "attempt 1: difficulty $level."
  reject "combinee_$level" "[ERROR]"
  "$PY" tools/ci/check_render.py "a04e3a_combinee_$level.png" "a04e3a_combinee_$level.log" ${view[@]+"${view[@]}"}

  run "assomme_$level" --level a04_assomme --difficulty $level --autopilot --mash 3 --frames 180
  expect "assomme_$level" "attempt 1: difficulty $level."
  reject "assomme_$level" "[ERROR]"
  case $level in
    normal) reject "assomme_$level" "Difficulty values"; expect "assomme_$level" "struggle no" ;;
    easy) expect "assomme_$level" "ground.pressRate 2 -> 1.5"; reject "assomme_$level" "contests knocked out"; expect "assomme_$level" "struggle no" ;;
    *) expect "assomme_$level" "ground.pressRate 2 -> 2.5,"; expect "assomme_$level" ", contests knocked out."; expect "assomme_$level" "struggle yes" ;;
  esac
done
echo "ACTION-04/E3a smoke: all checks passed."
