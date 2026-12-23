#!/usr/bin/env bash
# ACTION-04/E3b: the resistance to punches in the real game, without a player. Linux (xvfb-run) or macOS.
# a04_poing at each level: the thug comes, the autopilot punches it without a pause and finishes it off once it is down. At
# frame 74 the first punch has landed for about 30 frames: in Easy, Normal and Hard the thug is on the floor and struggles; in
# Extreme it is still standing, staggering. At frame 120 it is on the floor and struggles in Extreme too.
# Run from the root of the repository, after a Release build. --difficulty never writes the settings.
set -euo pipefail
game=src/TopDown.Desktop/bin/Release/net10.0/TopDown.dll
packs=(--mods tools/Prototypes --mod action02 --mod action03 --mod action03e1 --mod action03e2 --mod action03e3 --mod action03e4 --mod integration01 --mod action04)
launcher=()
command -v xvfb-run > /dev/null && launcher=(xvfb-run -a -s "-screen 0 1280x720x24")
run() { local name=$1; shift; ${launcher[@]+"${launcher[@]}"} dotnet "$game" --profile action "${packs[@]}" --mute --size 1280x720 --modifier none --level a04_poing --autopilot --mash 3 --screenshot "a04e3b_$name.png" "$@" > "a04e3b_$name.log" 2>&1 || { cat "a04e3b_$name.log"; exit 1; }; grep -E "attempt|Difficulty values|Screenshot state|WARN|ERROR" "a04e3b_$name.log" || true; }
expect() { grep -qF -- "$2" "a04e3b_$1.log" || { echo "::error::$1: expected '$2'"; exit 1; }; }
reject() { if grep -qF -- "$2" "a04e3b_$1.log"; then echo "::error::$1: unexpected '$2'"; exit 1; fi; }

for level in easy normal hard extreme; do
  echo "== $level"
  run "$level" --difficulty $level --frames 74
  expect "$level" "attempt 1: difficulty $level."
  reject "$level" "[ERROR]"
  if [ $level = extreme ]; then expect "$level" "combat.balance 1 -> 4"; expect "$level" "struggle no"
  else reject "$level" "combat.balance"; expect "$level" "struggle yes"; fi
done
run extreme_floor --difficulty extreme --frames 120
expect extreme_floor "struggle yes"
echo "ACTION-04/E3b smoke: all checks passed."
