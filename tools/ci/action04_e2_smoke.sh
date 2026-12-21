#!/usr/bin/env bash
# ACTION-04/E2 (mengpo1/pain#56): the choice of the difficulty in the real game, without a player. Needs XDG_CONFIG_HOME
# (the settings folder of the game on Linux) pointing to an empty folder, and xvfb-run.
set -euo pipefail
game=src/TopDown.Desktop/bin/Release/net10.0/TopDown.dll
settings="$XDG_CONFIG_HOME/TopDown/settings.json"
fixture="--mods tests/TopDown.Tests/Data/Action04 --mod a04_choice_neutral"
mkdir -p "$XDG_CONFIG_HOME/TopDown"
run() { local name=$1; shift; xvfb-run -a -s "-screen 0 1280x720x24" dotnet $game --mute --frames 30 --size 1280x720 --screenshot "a04e2_$name.png" "$@" > "a04e2_$name.log" 2>&1 || { cat "a04e2_$name.log"; exit 1; }; cat "a04e2_$name.log"; }
expect() { grep -qF -- "$2" "a04e2_$1.log" || { echo "::error::$1: expected '$2'"; exit 1; }; }
reject() { if grep -qF -- "$2" "a04e2_$1.log"; then echo "::error::$1: unexpected '$2'"; exit 1; fi; }
same_settings() { [ "$(cat "$settings")" = "$1" ] || { echo "::error::settings rewritten: $(cat "$settings")"; exit 1; }; }

saved='{ "difficulty": { "action": "easy", "noct": "hard" } }'
echo "$saved" > "$settings"
run saved $fixture
expect saved "Difficulty of profile 'action': easy (saved)."
run command_line $fixture --difficulty hard
expect command_line "Difficulty of profile 'action': hard (command line)."
same_settings "$saved"
run level $fixture --difficulty hard --level first_night --autopilot
expect level "Level 'first_night', attempt 1: difficulty hard."
same_settings "$saved"
run unavailable $fixture --difficulty nightmare
expect unavailable "is not available"
expect unavailable "Difficulty of profile 'action': normal (fallback)."
same_settings "$saved"
run shipped
same_settings "$saved"
reject shipped "Difficulty of profile"
run noct --profile noct --difficulty hard
expect noct "--difficulty hard is ignored"
reject noct "Difficulty of profile"
same_settings "$saved"
rm "$settings"
run default $fixture
expect default "Difficulty of profile 'action': normal (default)."
echo "ACTION-04/E2 smoke: all checks passed."
