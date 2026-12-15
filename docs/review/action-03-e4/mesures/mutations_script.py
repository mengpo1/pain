"""ACTION-03/E4 mutations (docs/review/action-03-e4): applies each mutation to the E4 code or pack, rebuilds, runs the
Action03 tests (E0 to E4), restores. Usage: python3 mutations_script.py [M01 M02 ...]  (log in /tmp/mut4/log.txt)."""
import subprocess, sys, os, re
R = os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "..", ".."))
S = 'src/TopDown.Core/Presentation/Impacts/StressMeter.cs'
V = 'src/TopDown.Content/ContentValidator.cs'
G = 'tools/Prototypes/action03e4/ground.json'
I = 'tools/Prototypes/action03e4/impacts.json'
M = [
# 1. the struggle steps (data)
("the default steps are not symmetric", [(G, '"struggle": { "attackerStep": 0.125, "defenderStep": 0.125 },', '"struggle": { "attackerStep": 0.125, "defenderStep": 0.1 },')]),
("the E3 preset is not E3", [(G, '"e3": { "struggle": { "attackerStep": 0.1, "defenderStep": 0.1 } }', '"e3": { "struggle": { "attackerStep": 0.1, "defenderStep": 0.11 } }')]),
("the 0.15 variant is not symmetric", [(G, '"e4-15": { "struggle": { "attackerStep": 0.15, "defenderStep": 0.15 } }', '"e4-15": { "struggle": { "attackerStep": 0.15, "defenderStep": 0.125 } }')]),
("the pack also raises the cap of presses", [(G, '"struggle": { "attackerStep": 0.125, "defenderStep": 0.125 },', '"struggle": { "attackerStep": 0.125, "defenderStep": 0.125 }, "presses": { "maxPerSecond": 12 },')]),
("the pack also moves a start", [(G, '"struggle": { "attackerStep": 0.125, "defenderStep": 0.125 },', '"struggle": { "attackerStep": 0.125, "defenderStep": 0.125 }, "positions": { "mounted": { "start": 0.45 } },')]),
("the pack also changes a validated stress value", [(I, '"dangerFrom": 0.4,', '"tremor": 8, "dangerFrom": 0.4,')]),
# 2. the danger
("the danger ignores where it starts", [(S, "float share = Math.Clamp((gauge - _settings.DangerFrom) / MathF.Max(1e-3f, 1f - _settings.DangerFrom), 0f, 1f);", "float share = gauge;")]),
("a pair adds nothing", [(S, "(struggle.Assistant is not null ? _settings.DangerPair * gauge : 0f)", "0f")]),
("a pair adds its whole share whatever the gauge", [(S, "(struggle.Assistant is not null ? _settings.DangerPair * gauge : 0f)", "(struggle.Assistant is not null ? _settings.DangerPair : 0f)")]),
("under the final blow, no danger", [(S, "if (player.State == ActorState.BeingExecuted && struggle is null) return _settings.DangerExecuted;", "if (player.State == ActorState.BeingExecuted && struggle is null) return 0f;")]),
("the danger jumps up", [(S, "? MathF.Min(DangerTarget, Danger + _settings.DangerRise * dt)", "? DangerTarget")]),
("the danger drops at once", [(S, ": MathF.Max(DangerTarget, Danger - _settings.DangerFall * dt);", ": DangerTarget;")]),
("the danger never falls back", [(S, ": MathF.Max(DangerTarget, Danger - _settings.DangerFall * dt);", ": Danger;")]),
("a reset keeps the danger", [(S, "        Danger = DangerTarget = 0f;\n", "")]),
("the danger leaks into the tremor", [(S, "float amount = _settings.Tremor * Level * Level;", "float amount = _settings.Tremor * MathF.Max(Level, Danger) * Level;")]),
("the danger is measured with the stress off", [(S, "        Beat = false;\n        if (!_settings.Enabled) return;", "        Beat = false;")]),
("the danger is read for the attacker too", [(S, "if (struggle is null || struggle.Defender != player) return 0f;", "if (struggle is null) return 0f;")]),
# 3. the picture
("the deeper red pulses with the heart", [(S, "+ _settings.Deepen * Danger * Red(red), 0f, 1f);", "+ _settings.Deepen * Danger * Red(red) * (0.6f + 0.4f * pulse), 0f, 1f);")]),
("the player's setting does not tone the edges down", [(S, "+ _settings.Deepen * Danger * Red(red), 0f, 1f);", "+ _settings.Deepen * Danger, 0f, 1f);")]),
("the player's setting does not tone the veil down", [(S, "return Math.Clamp(_settings.Veil * u * u * (3f - 2f * u) * Red(red), 0f, 0.6f);", "return Math.Clamp(_settings.Veil * u * u * (3f - 2f * u), 0f, 0.6f);")]),
("the spread is not capped", [(S, "Math.Clamp(_settings.Spread * Danger * Red(red), 0f, 0.7f)", "_settings.Spread * Danger * Red(red)")]),
("the veil is not capped", [(S, "* Red(red), 0f, 0.6f);", "* Red(red), 0f, 1f);")]),
("the veil comes from the first danger", [(S, "float u = Math.Clamp((Danger - _settings.VeilFrom) / MathF.Max(1e-3f, 1f - _settings.VeilFrom), 0f, 1f);", "float u = Math.Clamp(Danger, 0f, 1f);")]),
# 4. validation
("a veil that hides the scene is accepted", [(V, "|| stress.Veil is < 0f or > 0.6f", "|| stress.Veil < 0f")]),
("edges that take the whole middle are accepted", [(V, "stress.Spread is < 0f or > 0.7f", "stress.Spread < 0f")]),
("a danger that never rises is accepted", [(V, "|| stress.DangerRise <= 0f ", "")]),
("a pair's danger above 1 is accepted", [(V, "|| stress.DangerPair is < 0f or > 1f", "")]),
]
only = set(sys.argv[1:])
os.makedirs('/tmp/mut4', exist_ok=True)
out = open('/tmp/mut4/log.txt', 'a')
for i, (desc, edits) in enumerate(M, 1):
    mid = f"M{i:02d}"
    if only and mid not in only: continue
    saved = {}
    ok = True
    for f, old, new in edits:
        p = os.path.join(R, f)
        saved.setdefault(p, open(p).read())
        cur = open(p).read()
        if cur.count(old) != 1:
            ok = False; print(mid, "NOT UNIQUE", f, cur.count(old)); break
        open(p, 'w').write(cur.replace(old, new))
    try:
        if not ok:
            out.write(f"{mid}  N/A  {desc}\n"); continue
        b = subprocess.run("dotnet build tests/TopDown.Tests -c Release 2>&1 | tail -3", shell=True, cwd=R, capture_output=True, text=True).stdout
        # A mutation that does not compile is reported as such (never as a survivor tested on the previous build).
        if "Build succeeded" not in b and " 0 Error(s)" not in b:
            out.write(f"{mid}  COMPILE  {desc}\n{b}\n"); print(mid, "compile"); continue
        t = subprocess.run("dotnet test tests/TopDown.Tests -c Release --no-build --filter 'FullyQualifiedName~Action03' 2>&1", shell=True, cwd=R, capture_output=True, text=True).stdout
        fails = sorted(set(re.findall(r"^\s+Failed (\S+)", t, re.M)))
        summ = [l for l in t.splitlines() if "Passed!" in l or "Failed!" in l]
        status = "KILLED" if fails else "SURVIVED"
        out.write(f"{mid}  {status}  {desc}\n    {', '.join(sorted(set(f for f, _, _ in edits)))}\n    {summ[-1].strip() if summ else '?'}\n")
        for f in fails[:8]: out.write(f"    - {f.replace('TopDown.Tests.', '')}\n")
        if len(fails) > 8: out.write(f"    ... and {len(fails) - 8} more\n")
        out.flush(); print(mid, status, len(fails), flush=True)
    finally:
        for p, s in saved.items(): open(p, 'w').write(s)
