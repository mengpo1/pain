"""INTEGRATION-01/E1 mutations (docs/review/integration-01-e1): applies each mutation to the integration branch, rebuilds,
runs the WHOLE test suite (or, for the kind "render", a real frame of the combined scene under Xvfb checked by
tools/ci/check_render.py), restores. Usage: python3 mutations_script.py [M01 M02 ...]  (log in /tmp/mutI/log.txt)."""
import subprocess, sys, os, re
R = os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "..", ".."))
PP = 'src/TopDown.Desktop/Graphics/PostProcessor.cs'
CAM = 'src/TopDown.Desktop/Graphics/Camera2D.cs'
UNION = 'tools/Prototypes/integration01/game.json'
G4 = 'tools/Prototypes/action03e4/ground.json'
HUD = 'src/TopDown.Desktop/Ui/GroundHud.cs'
BAN = 'src/TopDown.Desktop/Ui/DiagnosticBanners.cs'
W = 'src/TopDown.Core/World/GameWorld.cs'
TF = 'src/TopDown.Core/Fairness/ThreatFraming.cs'
RULES = 'src/TopDown.Core/Definitions/GameRules.cs'
SCENE = 'tools/Prototypes/integration01/levels/i01_combinee.json'
ORIGIN_OLD = """            Vector2 fraction = Position + ShakeOffset + JoltOffset - Snapped;
            return ViewportSize * 0.5f"""
M = [
# S1, render target (only a real frame shows it)
("S1 reverted: the zoomed scene goes back to the screen, not to the bound target", [(PP, "        _device.SetRenderTarget(_output);\n        batch.Begin(SpriteSortMode.Deferred, BlendState.Opaque, sampler);", "        _device.SetRenderTarget(null);\n        batch.Begin(SpriteSortMode.Deferred, BlendState.Opaque, sampler);")], "render"),
# S2, jolt in the continuous drawing
("S2 reverted: SceneOrigin without the jolt", [(CAM, ORIGIN_OLD, ORIGIN_OLD.replace(" + JoltOffset", ""))], "tests"),
("S2 with the wrong sign", [(CAM, ORIGIN_OLD, ORIGIN_OLD.replace(" + JoltOffset", " - JoltOffset"))], "tests"),
("S2: the shake left out instead of the jolt", [(CAM, ORIGIN_OLD, ORIGIN_OLD.replace(" + ShakeOffset", ""))], "tests"),
# S4, union of the scenes
("union: a camera scene dropped", [(UNION, '"a02_sight", "a02_opposed", "a03_banc"', '"a02_sight", "a03_banc"')], "tests"),
("union: a duplicate", [(UNION, '"i01_combinee"]', '"i01_combinee", "arena"]')], "tests"),
("union: floor scenes first", [(UNION, '["arena", "demo", "a02_hall", "a02_hall_one", "a02_hall_crowd", "a02_hall_empty", "a02_corridors", "a02_sight", "a02_opposed", "a03_banc"', '["arena", "demo", "a03_banc"')], "tests"),
("union: two floor scenes swapped", [(UNION, '"a03e1_ia", "a03e1_reveil"', '"a03e1_reveil", "a03e1_ia"')], "tests"),
("combined scene: the gunman unarmed", [(SCENE, '"weaponId": "pistol"', '"weaponId": "none"')], "tests"),
# default floor preset and the choice
("the default floor rules stay e4-125", [(G4, '  "struggle": { "attackerStep": 0.15, "defenderStep": 0.15 },', '  "struggle": { "attackerStep": 0.125, "defenderStep": 0.125 },')], "tests"),
("the default floor rules asymmetric", [(G4, '  "struggle": { "attackerStep": 0.15, "defenderStep": 0.15 },', '  "struggle": { "attackerStep": 0.15, "defenderStep": 0.125 },')], "tests"),
("an explicit preset is overwritten by the default", [(HUD, "if (catalog.Preset(name) is { } preset) settings = preset;", "if (catalog.Preset(name) is { } preset) settings = catalog.Settings;")], "tests"),
("an unknown preset is kept", [(HUD, "            else Preset = null;\n", "")], "tests"),
("G off is ignored", [(HUD, "return Enabled ? settings : null;", "return settings;")], "tests"),
("N never comes back to the default", [(HUD, "Preset = index + 1 < catalog.Presets.Count ? catalog.Presets[index + 1].Name : null;", "Preset = catalog.Presets[(index + 1) % catalog.Presets.Count].Name;")], "tests"),
# S3, banners
("S3 reverted: the D banner at its old place", [(BAN, "(groundBanner ? 8f + LineSpacing : 6f) * scale", "6f * scale")], "tests"),
("S3: the gap too small", [(BAN, "(groundBanner ? 8f + LineSpacing : 6f) * scale", "(groundBanner ? 8f + TextSize - 2f : 6f) * scale")], "tests"),
# update order
("update order: D looks before the floor pairs settle", [(W, "        Ground?.Settle();\n", ""), (W, "        Fairness?.AfterStep(dt);\n    }", "        Fairness?.AfterStep(dt);\n        Ground?.Settle();\n    }")], "tests"),
("update order: D looks before the step moves anyone", [(W, "        Fairness?.AfterStep(dt);\n    }", "    }"), (W, "        DeliverNoises();\n", "        Fairness?.AfterStep(dt);\n        DeliverNoises();\n")], "tests"),
# residual R1 (b)
("R1 (b) reverted: a threat lost without a hold carries the view on", [(TF, "                if (!visible) _lostFromSight = true;", "                if (!visible) _lostFromSight = false;")], "tests"),
("R1 (b) too wide: a threat let go in sight (dead) also stops the view", [(TF, "                if (!visible) _lostFromSight = true;", "                _lostFromSight = true;")], "tests"),
# I7
("the shipped rules keep the gun on the floor", [(RULES, "public bool DropWeaponOnKnockdown { get; set; } = true;", "public bool DropWeaponOnKnockdown { get; set; } = false;")], "tests"),
]

def render():
    game = "src/TopDown.Desktop/bin/Release/net10.0/TopDown.dll"
    packs = "--mods tools/Prototypes --mod action02 --mod action03 --mod action03e1 --mod action03e2 --mod action03e3 --mod action03e4 --mod integration01"
    subprocess.run(f'xvfb-run -a -s "-screen 0 1280x720x24" dotnet {game} --profile action {packs} --level i01_combinee --passive --mash 2 --mute --frames 240 --size 1280x720 --screenshot /tmp/mutI/frame.png > /tmp/mutI/frame.log 2>&1', shell=True, cwd=R)
    r = subprocess.run("python3 tools/ci/check_render.py /tmp/mutI/frame.png /tmp/mutI/frame.log", shell=True, cwd=R, capture_output=True, text=True).stdout
    return [l for l in r.splitlines() if l.startswith("FAIL")], r.splitlines()[0] if r else "?"

only = set(sys.argv[1:])
os.makedirs('/tmp/mutI', exist_ok=True)
out = open('/tmp/mutI/log.txt', 'a')
for i, (desc, edits, kind) in enumerate(M, 1):
    mid = f"M{i:02d}"
    if only and mid not in only: continue
    saved, ok = {}, True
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
        target = "src/TopDown.Desktop" if kind == "render" else "tests/TopDown.Tests"
        b = subprocess.run(f"dotnet build {target} -c Release 2>&1 | tail -3", shell=True, cwd=R, capture_output=True, text=True).stdout
        if " 0 Error(s)" not in b:
            out.write(f"{mid}  COMPILE  {desc}\n{b}\n"); print(mid, "compile"); continue
        if kind == "render":
            fails, summ = render()
        else:
            t = subprocess.run("dotnet test tests/TopDown.Tests -c Release --no-build 2>&1", shell=True, cwd=R, capture_output=True, text=True).stdout
            fails = sorted(set(re.findall(r"^\s+Failed (\S+)", t, re.M)))
            s = [l for l in t.splitlines() if "Passed!" in l or "Failed!" in l]
            summ = s[-1].strip() if s else "?"
        status = "KILLED" if fails else "SURVIVED"
        out.write(f"{mid}  {status}  [{kind}] {desc}\n    {', '.join(sorted(set(f for f, _, _ in edits)))}\n    {summ}\n")
        for f in fails[:6]: out.write(f"    - {f.replace('TopDown.Tests.', '')}\n")
        if len(fails) > 6: out.write(f"    ... and {len(fails) - 6} more\n")
        out.flush(); print(mid, status, len(fails), flush=True)
    finally:
        for p, s in saved.items(): open(p, 'w').write(s)
