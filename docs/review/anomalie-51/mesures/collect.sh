#!/usr/bin/env bash
# Anomaly #51: starts the game several times on macOS and keeps the native crash reports.
# Usage: collect.sh <output dir> <max launches> <max crashes> <max seconds> <label> [game options in place of the T7 ones...]
# The launches run one after the other and stop at the first limit reached. Never fails: the summary is the result.
set -uo pipefail
out=$1; launches=$2; crashes=$3; seconds=$4; label=$5; shift 5
mkdir -p "$out"
out=$(cd "$out" && pwd)
game=src/TopDown.Desktop/bin/Release/net10.0/TopDown.dll
packs=(--mods tools/Prototypes --mod action02 --mod action03 --mod action03e1 --mod action03e2 --mod action03e3 --mod action03e4 --mod integration01)
options=(--level i01_combinee --passive --mash 2 --frames 240)
[ $# -gt 0 ] && options=("$@")
began=$SECONDS; failed=0
for ((i = 1; i <= launches; i++)); do
  if ((failed >= crashes || SECONDS - began >= seconds)); then break; fi
  log="$out/$label-$i.log"
  touch "$out/.mark"
  # Every other launch also asks .NET for its own report (managed frames), which could prevent the one of macOS.
  dump=0; ((i % 2 == 0)) && dump=1
  DOTNET_DbgEnableMiniDump=$dump DOTNET_DbgMiniDumpType=1 DOTNET_EnableCrashReport=$dump \
    DOTNET_DbgMiniDumpName="$out/$label-$i.dmp" \
    dotnet "$game" --profile action "${packs[@]}" "${options[@]}" --mute --size 1280x720 --screenshot "$out/$label-$i.png" > "$log" 2>&1
  code=$?
  echo "$label $i exit=$code dotnet_report=$dump last: $(grep '^T51' "$log" | tail -1)" | tee -a "$out/summary.txt"
  if ((code != 0)); then
    failed=$((failed + 1))
    sleep 15 # the report of macOS is written after the process ends
    find ~/Library/Logs/DiagnosticReports /Library/Logs/DiagnosticReports -type f -newer "$out/.mark" -exec cp {} "$out/" \; 2>/dev/null
  fi
done
rm -f "$out/.mark" "$out"/*.dmp
echo "$label: $failed stop(s) in $((i - 1)) launch(es), $((SECONDS - began)) s" | tee -a "$out/summary.txt"
ls -l "$out"
