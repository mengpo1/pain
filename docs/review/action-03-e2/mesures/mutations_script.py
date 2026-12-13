"""ACTION-03/E2 mutations (docs/review/action-03-e2): applies each mutation to the E2 code, rebuilds, runs the Action03
tests (E0, E1 and E2), restores. Usage: python3 mutations_script.py [M01 M02 ...]  (log in /tmp/mut2/log.txt)."""
import subprocess, sys, os, re
R = os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "..", ".."))
G = 'src/TopDown.Core/Ground/GroundSystem.cs'
S = 'src/TopDown.Core/Ground/GroundSettings.cs'
C = 'src/TopDown.Core/World/Combat.cs'
A = 'src/TopDown.Core/World/Actor.cs'
P = 'src/TopDown.Core/Presentation/CuePicker.cs'
V = 'src/TopDown.Content/ContentValidator.cs'
M = [
# 1. no double hold
("the allowed list is ignored when planning a pair", [(G, "order.Distinct().Where(duo.IsAllowed)", "order.Distinct()")]),
("every configuration counts as allowed", [(S, "public bool IsAllowed(string configuration) => Allowed.Contains(configuration);", "public bool IsAllowed(string configuration) => true;")]),
("nothing is allowed by default (E1 data broken)", [(S, "public List<string> Allowed { get; set; } = [.. Known];", "public List<string> Allowed { get; set; } = [LateralPair, HoldAndStrike];")]),
# 2. low blow feedback
("the end of a counter is never announced", [(G, "            _world.AddEvent(new CounterRecovered(actor, counter));\n", "")]),
("the end of a counter is announced at every step", [(G, "            state.CounterEndSent = true;\n            _world.AddEvent(new CounterRecovered", "            _world.AddEvent(new CounterRecovered")]),
("a new counter is never announced again (flag not reset)", [(G, "        state.CounterEndSent = false;\n", "")]),
("the end is announced half a second early", [(G, ">= state.CounterSeconds - TimerTolerance)", ">= state.CounterSeconds - 0.5f)")]),
("the recovery pose key is never used", [(G, "&& Settings.Animations.ContainsKey(RecoverKey)) key = RecoverKey;", "&& Settings.Animations.ContainsKey(RecoverKey)) { }")]),
("the recovery window is twice as long", [(G, "&& _world.Time - state.CounterAt >= state.CounterSeconds - recover;", "&& _world.Time - state.CounterAt >= state.CounterSeconds - 2f * recover;")]),
("a variant may repeat at once", [(P, "if (variants.Count > 1 && index == previous)", "if (false && index == previous)")]),
("a cue sounds however close the previous one", [(P, "        if (_lastTime.TryGetValue(gate, out float last) && time - last < settings.MinInterval) return [];\n", "")]),
("the recovery shares the event's gate", [(P, "string gate = recover ? cue + \"#recover\" : cue;", "string gate = cue;")]),
("a new attempt keeps the previous draws", [(P, "        _random = new Random(_seed);\n        _lastVariant.Clear();", "        _lastVariant.Clear();")]),
# 3. reversal: modes
("explicit mode reverses without a request", [(G, "        ReversalSettings.Explicit => StateOf(defender).ReversalIntent,", "        ReversalSettings.Explicit => true,")]),
("off mode reverses too", [(G, "        ReversalSettings.Explicit => StateOf(defender).ReversalIntent,\n        _ => false,", "        ReversalSettings.Explicit => StateOf(defender).ReversalIntent,\n        _ => true,")]),
("reversal even with counters off", [(G, "return Settings.Counters.Enabled && ReversalSettings.Modes.Contains(mode) ? mode : ReversalSettings.Off;", "return ReversalSettings.Modes.Contains(mode) ? mode : ReversalSettings.Off;")]),
("the scene's mode is ignored", [(G, "reversal.ModeByLevel.TryGetValue(_world.Level.Id, out string? scene) ? scene : reversal.Mode", "reversal.Mode")]),
("the test key's mode is ignored", [(G, "string mode = ReversalOverride ?? (reversal.", "string mode = (reversal.")]),
("the AI always asks in explicit mode", [(G, "_random.NextDouble() < Settings.Counters.Reversal.AiChance", "true")]),
("the throw key always asks, never cancels", [(G, "state.ReversalIntent = !state.ReversalIntent;", "state.ReversalIntent = true;")]),
("a request outlives its execution", [(G, "        if (actor.State != ActorState.BeingExecuted) state.ReversalIntent = false;\n", "")]),
# 3. reversal: conditions
("a pair can be reversed", [(G, "        if (struggle.Assistant is not null || DuoOf(defender) is not null) return BlockPair;\n", "")]),
("any position can be reversed", [(G, "        if (!reversal.Positions.Contains(struggle.Position)) return BlockPosition;\n", "")]),
("an attacker immune to falls can be reversed", [(G, "\n            || attacker.Definition.KnockdownImmune) return BlockAnatomy;", ") return BlockAnatomy;")]),
("the anatomy list is ignored", [(G, "if (!reversal.Anatomies.Contains(attacker.Definition.Anatomy) || !reversal.Anatomies.Contains(defender.Definition.Anatomy)\n            || attacker", "if (attacker")]),
("a weapon without a blow astride does not stop it", [(G, "        if (_world.Combat.AstrideAnimations(defender, attacker).Count == 0) return BlockWeapon;\n", "")]),
("blows from the side count as astride", [(C, "listed.Where(a => a != ExecutionAnimation.Shoot && ExecutionPose.IsAstride(a))", "listed.Where(a => a != ExecutionAnimation.Shoot)")]),
("a third party close by does not stop it", [(G, "            if (gap <= reversal.ThirdPartyRange) return BlockThirdParty;\n", "")]),
("characters on the floor count as third parties", [(G, "if (other == attacker || other == defender || !other.IsAlive || other.IsDown || !other.IsHostileTo(defender)) continue;", "if (other == attacker || other == defender || !other.IsAlive || !other.IsHostileTo(defender)) continue;")]),
("allies count as third parties", [(G, "|| other.IsDown || !other.IsHostileTo(defender)) continue;", "|| other.IsDown) continue;")]),
("no room needed beside the body", [(G, "(!Rolls(attacker.ExecutionSide) && !Rolls(-attacker.ExecutionSide)))", "(!Rolls(attacker.ExecutionSide) && !Rolls(-attacker.ExecutionSide) && false))")]),
("no limit to a chain", [(G, "        if (reversal.MaxChain > 0 && ChainOf(defender, attacker) > reversal.MaxChain) return BlockChain;\n", "")]),
("the chain window is ignored", [(G, " && _world.Time - last.LastReversalAt <= Settings.Counters.Reversal.ChainWindow;", ";")]),
("the chain never grows", [(G, "return follows ? last.ReversalChain + 1 : 1;", "return 1;")]),
# 3. reversal: what it does
("the anchors do not swap", [(G, "        attacker.Position = floor;\n        attacker.Facing = facing;\n", "")]),
("no let-go guard", [(G, "            if (letGo && _world.Time < state.LetGoGuardUntil) letGo = false;\n", "")]),
("the reversal start applies to every struggle", [(G, "if (attackerState.FromReversal && !pair && Settings.Counters.Reversal.Start > 0f)", "if (!pair && Settings.Counters.Reversal.Start > 0f)")]),
("the reversal start never applies", [(G, "        winner.FromReversal = true;\n", "")]),
("the defender does not roll over (goes through getting up)", [(C, "        if (!actor.RollOver()) return false;\n", "")]),
("the old attacker lands knocked out by the default cause", [(G, "        _forcedFall = 0f;\n        try\n        {\n            _world.Combat.ApplyHit(attacker, new Hit(0f, CounterCause, true, 0.01f", "        try\n        {\n            _world.Combat.ApplyHit(attacker, new Hit(0f, CounterCause, true, 3f")]),
# validation
("a recovery longer than the kneeling is accepted", [(V, "if (counters.Kneel.RecoverSeconds < 0f || counters.Kneel.RecoverSeconds > counters.Kneel.Seconds)", "if (counters.Kneel.RecoverSeconds < 0f)")]),
("an unknown reversal mode is accepted", [(V, "if (!TopDown.Core.Ground.ReversalSettings.Modes.Contains(reversal.Mode)) d.Error", "if (reversal.Mode == \"\\u0000\") d.Error")]),
("an unknown feedback sound is not reported", [(V, "            ValidateFeedback(ground.Settings, assets, d, ContentLoader.GroundFile);\n", "")]),
("an unknown configuration in 'allowed' is accepted", [(V, "foreach (string name in duo.Allowed.Where(n => !TopDown.Core.Ground.DuoSettings.Known.Contains(n)))", "foreach (string name in duo.Allowed.Where(n => false))")]),
]
only = set(sys.argv[1:])
os.makedirs('/tmp/mut2', exist_ok=True)
out = open('/tmp/mut2/log.txt', 'a')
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
