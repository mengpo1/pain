#!/usr/bin/env bash
# Anomaly #51: the crash under lldb with the allocation history, to learn who freed the memory that glClear writes to.
# Usage: lldb.sh <output dir> <max launches>. Stops at the first crash.
set -uo pipefail
out=$1; launches=$2
mkdir -p "$out"; out=$(cd "$out" && pwd)
cat > "$out/state.py" <<'P'
import lldb, subprocess
def state(debugger, command, result, internal):
    p = debugger.GetSelectedTarget().GetProcess()
    f = p.GetSelectedThread().GetFrameAtIndex(0)
    a = f.FindRegister("x0").GetValueAsUnsigned()
    print("address", hex(a), "pid", p.GetProcessID(), flush=True)
    for c in (["malloc_history", str(p.GetProcessID()), hex(a)], ["vmmap", str(p.GetProcessID())]):
        try: r = subprocess.run(c, capture_output=True, text=True, timeout=60); print("$", *c, "\n", r.stdout[:60000], r.stderr[:2000], flush=True)
        except Exception as e: print(c, e, flush=True)
def __lldb_init_module(d, _): d.HandleCommand("command script add -f state.state state51")
P
cat > "$out/gl.c" <<'C'
#include <dlfcn.h>
#include <stdio.h>
int main(void) { void *h = dlopen("/System/Library/Frameworks/OpenGL.framework/Resources/GLRendererFloat.bundle/GLRendererFloat", RTLD_NOW); printf("%p %s\n", h, h ? "" : dlerror()); return 0; }
C
clang -g "$out/gl.c" -o "$out/gl" && lldb --batch -o "breakpoint set -n printf" -o run -o "disassemble -n gldSetUInt" -o "disassemble -n gldClearDrawBuffer" -o "disassemble -n gldClearFramebufferData" "$out/gl" > "$out/disassembly.txt" 2>&1
mods=(--mod action02 --mod action03 --mod action03e1 --mod action03e2 --mod action03e3 --mod action03e4 --mod integration01)
for ((i = 1; i <= launches; i++)); do
  perl -e 'alarm shift; exec @ARGV' 150 lldb --batch -o "command script import $out/state.py" -o "settings set target.env-vars MallocStackLogging=1" \
    -o "process handle -p true -s false -n false SIGUSR1 SIGUSR2 SIGRTMIN" -o run \
    -k "register read" -k "bt 12" -k "state51" -k "bt all" -k "process kill" -k quit \
    -- "$(command -v dotnet)" src/TopDown.Desktop/bin/Release/net10.0/TopDown.dll --profile action --mods tools/Prototypes "${mods[@]}" \
    --mute --size 1280x720 --level i01_combinee --passive --mash 2 --frames 240 --screenshot "$out/lldb-$i.png" > "$out/lldb-$i.log" 2>&1
  echo "lldb $i exit=$? stopped=$(grep -c 'stop reason = EXC' "$out/lldb-$i.log") last: $(grep '^T51' "$out/lldb-$i.log" | tail -1)" | tee -a "$out/summary.txt"
  grep -q 'stop reason = EXC' "$out/lldb-$i.log" && break
done
exit 0
