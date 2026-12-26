#!/usr/bin/env bash
# ACTION-04/E2 (mengpo1/pain#56): the choice of the difficulty in the real game, without a player. Linux (xvfb-run) or macOS.
# The settings file is the one the game reports ("Settings file: ..."), never assumed: XDG_CONFIG_HOME is set to an empty
# folder, and the script says whether the game honours it. A settings file found elsewhere is saved first and put back.
set -euo pipefail
game=src/TopDown.Desktop/bin/Release/net10.0/TopDown.dll
fixture=(--mods tests/TopDown.Tests/Data/Action04 --mod a04_choice_neutral)
launcher=()
command -v xvfb-run > /dev/null && launcher=(xvfb-run -a -s "-screen 0 1280x720x24")
run() { local name=$1; shift; ${launcher[@]+"${launcher[@]}"} dotnet "$game" --mute --frames 30 --size "${SMOKE_SIZE:-1280x720}" --screenshot "a04e2_$name.png" "$@" > "a04e2_$name.log" 2>&1 || { cat "a04e2_$name.log"; exit 1; }; cat "a04e2_$name.log"; }
expect() { grep -qF -- "$2" "a04e2_$1.log" || { echo "::error::$1: expected '$2'"; exit 1; }; }
reject() { if grep -qF -- "$2" "a04e2_$1.log"; then echo "::error::$1: unexpected '$2'"; exit 1; fi; }

run probe --profile action
settings=$(sed -n 's/.*\[INFO\] Settings file: \(.*\); log file: .*/\1/p' a04e2_probe.log | head -1)
[ -n "$settings" ] || { echo "::error::the game did not report its settings file"; exit 1; }
if [ -n "${XDG_CONFIG_HOME:-}" ] && [[ "$settings" == "$XDG_CONFIG_HOME"/* ]]; then
  echo "Settings isolation: XDG_CONFIG_HOME is honoured ($settings)."
else
  echo "Settings isolation: XDG_CONFIG_HOME is NOT honoured, the game uses $settings (saved and restored around the checks)."
fi
backup=""
if [ -f "$settings" ]; then backup=$(mktemp); cp "$settings" "$backup"; fi
restore() { if [ -n "$backup" ]; then cp "$backup" "$settings"; else rm -f "$settings"; fi; }
trap restore EXIT
mkdir -p "$(dirname "$settings")"
same_settings() { [ "$(cat "$settings")" = "$1" ] || { echo "::error::settings rewritten: $(cat "$settings")"; exit 1; }; }

saved='{ "difficulty": { "action": "easy", "noct": "hard" } }'
echo "$saved" > "$settings"
run saved --profile action "${fixture[@]}"
expect saved "Difficulty of profile 'action': easy (saved)."
run command_line --profile action "${fixture[@]}" --difficulty hard
expect command_line "Difficulty of profile 'action': hard (command line)."
same_settings "$saved"
run level --profile action "${fixture[@]}" --difficulty hard --level first_night --autopilot
expect level "Level 'first_night', attempt 1: difficulty hard."
same_settings "$saved"
run unavailable --profile action "${fixture[@]}" --difficulty nightmare
expect unavailable "is not available"
expect unavailable "Difficulty of profile 'action': normal (fallback)."
same_settings "$saved"
run shipped --profile action
same_settings "$saved"
reject shipped "Difficulty of profile"
run noct --profile noct --difficulty hard
expect noct "--difficulty hard is ignored"
reject noct "Difficulty of profile"
same_settings "$saved"
rm "$settings"
run default --profile action "${fixture[@]}"
expect default "Difficulty of profile 'action': normal (default)."
echo "ACTION-04/E2 smoke: all checks passed."
