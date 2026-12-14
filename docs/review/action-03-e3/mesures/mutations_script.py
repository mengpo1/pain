"""ACTION-03/E3 mutations (docs/review/action-03-e3): applies each mutation to the E3 code, rebuilds, runs the Action03
tests (E0 to E3), restores. Usage: python3 mutations_script.py [M01 M02 ...]  (log in /tmp/mut3/log.txt)."""
import subprocess, sys, os, re
R = os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "..", ".."))
D = 'src/TopDown.Core/Presentation/Impacts/ImpactDirector.cs'
K = 'src/TopDown.Core/Presentation/Impacts/ImpactCharter.cs'
V = 'src/TopDown.Content/ContentValidator.cs'
L = 'src/TopDown.Content/ContentLoader.cs'
S = 'src/TopDown.Core/Presentation/Impacts/StressMeter.cs'
M = [
# 1. releases: nothing before the decision, local hold, sequence shapes
("the hold at the contact is skipped (accent ignored)", [(D, "        if (t <= c.Accent) return 1f;\n        return 1f - Smooth((t - c.Accent)", "        return 1f - Smooth((t)")]),
("the motion lasts twice as long as the charter says", [(D, "return 1f - Smooth((t - c.Accent) / MathF.Max(0.001f, c.Motion));", "return 1f - Smooth((t - c.Accent) / MathF.Max(0.001f, 2f * c.Motion));")]),
("the striker never lunges", [(D, "            CancelActor(striker);\n            Add(new Active(striker, FxMotion.Strike", "            CancelActor(striker);\n            if (now < 0f) Add(new Active(striker, FxMotion.Strike")]),
("every counter of a pair gets its own lunge", [(D, "        if (index == 0)\n        {\n            CancelActor(striker);", "        {\n            CancelActor(striker);")]),
("the pair's two impacts land together", [(D, "float delay = index * MathF.Max(0f, _charter.DuoStagger);", "float delay = 0f;")]),
("the stagger index never resets", [(D, "previous.Time == now ? previous.Count + 1 : 0;", "true ? previous.Count + 1 : 0;")]),
("the E2 cue is played over (impact and voice twice)", [(D, "        if (!e2Cue)\n", "        if (true)\n")]),
("the voice comes with the blow (no delay)", [(D, "PlaySound(now + delay + _charter.Audio.VoiceDelay, owner,", "PlaySound(now + delay, owner,")]),
("no fall sound, dust or shake at the landing", [(D, "        if (impact.Fall > 0f && owner is not null)", "        if (impact.Fall < 0f && owner is not null)")]),
("the fall comes with the blow", [(D, "            float fall = now + impact.Fall;", "            float fall = now;")]),
("every reaction is a recoil", [(D, "            ImpactEvent.Kneel => FxMotion.Kneel,\n            ImpactEvent.Fly => FxMotion.Fly,\n            ImpactEvent.Collapse => FxMotion.Collapse,", "")]),
("the thrown body does not spin a whole turn", [(D, "MathF.Tau * MathF.Round(c.Spin) * EaseOut(u)", "MathF.Tau * 0.5f * EaseOut(u)")]),
("the rolled body does not turn over", [(D, "? (offset, m.Sign * MathF.PI * MathF.Max(0f, c.Spin) * (1f - u), 1f)", "? (offset, 0f, 1f)")]),
("the pair is drawn in place (no crossing)", [(D, "Vector2 offset = m.Delta * (1f - u);", "Vector2 offset = Vector2.Zero;")]),
("the winner crosses the wrong way", [(D, "{ Delta = loser.Position - winner.Position, State = winner.State, Sign = sign }", "{ Delta = winner.Position - loser.Position, State = winner.State, Sign = sign }")]),
("the reversal lands at once", [(D, "float landing = now + (impact.Fall > 0f ? impact.Fall : impact.Motion);", "float landing = now;")]),
("reversals are treated as counters", [(D, "case CounterAttack counter when counter.Kind != CounterSettings.ReversalName:", "case CounterAttack counter:")]),
("a sequence ignores the time (offset before its event)", [(D, "            if (t < 0f || time >= motion.End) continue;", "            if (time >= motion.End) continue;")]),
# 2. rhythm
("a press counted earlier is shown again", [(D, "state.LastPressTime != now) continue;", "state.LastPressTime > now) continue;")]),
("the defender's press is never shown", [(D, "        if (exchange.DefenderPressed) Press(", "        if (false && exchange.DefenderPressed) Press(")]),
("a holder jabs like a striker", [(D, "duo.RoleOf(attacker) == DuoRole.Holder ? FxMotion.Hold : FxMotion.Jab;", "duo.RoleOf(attacker) == DuoRole.Holder ? FxMotion.Jab : FxMotion.Jab;")]),
("intensity ignores the rate", [(D, "track.Intensity = Math.Clamp((rhythm.Floor + (1f - rhythm.Floor) * rate) * (0.85f + 0.15f * progress), 0f, 1f);", "track.Intensity = Math.Clamp(rhythm.Floor * (0.85f + 0.15f * progress), 0f, 1f);")]),
("the rate is never updated", [(D, "track.Rate = track.Rate > 0f ? 0.5f * (track.Rate + instant) : instant;", "track.Rate = track.Rate;")]),
("no tremble from the struggle", [(D, "if (tremble > 0f) offset +=", "if (tremble < 0f) offset +=")]),
("efforts have no minimum interval", [(D, "if (grunts.Count > 0 && _random.NextDouble() < track.Intensity && Gate(actor, \"effort\", rhythm.EffortInterval, now))", "if (grunts.Count > 0 && _random.NextDouble() < track.Intensity && Gate(actor, \"effort\", 0f, now))")]),
("scuffles have no minimum interval", [(D, "Gate(actor, \"scuffle\", rhythm.ScuffleInterval, now)", "Gate(actor, \"scuffle\", 0f, now)")]),
# 3. interruptions
("a hit does not cut its target's sequence", [(D, "            case ActorHit hit:\n                CancelActor(hit.Target);", "            case ActorHit hit:\n                _ = hit;")]),
("a killed character keeps moving", [(D, "                CancelActor(killed.Victim);\n", "")]),
("a state change does not cut the sequence", [(D, "        return m.Actor.State == m.State;", "        return true;")]),
("a dead character's sequence goes on", [(D, "        if (!m.Actor.IsAlive) return false;\n", "")]),
("a struggle's presses outlive it", [(D, "return world.Ground?.Struggles.Contains(struggle) == true && (struggle.IsAttacker(m.Actor) || struggle.Defender == m.Actor);", "return true;")]),
("a cut sequence keeps its cues", [(D, "        _scheduled.RemoveAll(s => s.Owner == motion);\n", "")]),
("the end of a struggle cuts nothing (until the next update)", [(D, "                CancelRhythm(ended.Attacker);\n                CancelRhythm(ended.Defender);\n                foreach (Actor other in _tracks.Keys.Where(a => _tracks[a].Defender == ended.Defender).ToList()) CancelRhythm(other);\n", "                _ = ended;\n")]),
# 4. sound budget
("no ceiling per window", [(D, "        if (total >= room || (cue.Priority > 0 && own >= budget.MaxPerActor))", "        if (cue.Priority > 0 && own >= budget.MaxPerActor)")]),
("no reserve for impacts", [(D, "int room = cue.Priority == 0 ? budget.MaxPerWindow : budget.MaxPerWindow - budget.Reserve;", "int room = budget.MaxPerWindow;")]),
("the cap per character splits impacts too", [(D, "(cue.Priority > 0 && own >= budget.MaxPerActor)", "(own >= budget.MaxPerActor)")]),
("the window never empties", [(D, "        _played.RemoveAll(p => now - p.Time >= budget.Window - 1e-5f);\n", "")]),
("a variant may repeat at once", [(D, "if (variants.Count > 1 && index == previous)", "if (variants.Count > 1 && index == -2)")]),
("the variant is drawn when scheduled, not when heard", [(D, "        _scheduled.Add(new Scheduled(at, owner, SoundCue(null, actor, volume, player, priority), layer, variants));", "        _scheduled.Add(new Scheduled(at, owner, SoundCue(Pick(layer, variants), actor, volume, player, priority)));")]),
("the sound switch is ignored", [(D, "        if (!Sound) return;\n        Stats.Requested++;", "        Stats.Requested++;")]),
("the visual switch is ignored by the cues", [(D, "            if (Visual) _out.Add(cue);", "            _out.Add(cue);")]),
("the visual switch is ignored by the drawing", [(D, "        if (!_charter.Enabled || !Visual) return ActorFx.None;", "        if (!_charter.Enabled) return ActorFx.None;")]),
("a disabled charter still plays", [(D, "        if (!_charter.Enabled) return;\n        float now = world.Time;", "        float now = world.Time;")]),
("the E1 sound is skipped whatever the switch", [(D, "        _charter.Enabled && Sound && Layer(eventKey, s => s.Impact) is { Count: > 0 };", "        _charter.Enabled && Layer(eventKey, s => s.Impact) is { Count: > 0 };")]),
# 5. charter, validation, loading
("the fallback chain stops at the first class", [(K, "            name = found.Fallback;", "            name = null;")]),
("a fallback cycle is followed forever (capped)", [(K, "while (name is not null && seen.Add(name) && Classes.TryGetValue(name, out ImpactClass? found))", "while (name is not null && chain.Count < 50 && Classes.TryGetValue(name, out ImpactClass? found))")]),
("an event's own sounds are ignored", [(D, "        if (mapped.Sounds is { } own && layer(own) is { Count: > 0 } ownList) return ownList;\n", "")]),
("a zero motion is accepted", [(V, "|| c.Motion <= 0f ||", "|| c.Motion < 0f ||")]),
("an unknown fallback is accepted", [(V, "if (c.Fallback is { } fallback && !charter.Classes.ContainsKey(fallback)) d.Error", "if (c.Fallback is { } fallback && false) d.Error")]),
("an unknown reaction is accepted", [(V, "if (!TopDown.Core.Presentation.Impacts.ImpactEvent.Reactions.Contains(mapped.Reaction))", "if (mapped.Reaction == \"\\u0000\")")]),
("an unknown event is not reported", [(V, "                d.Warning(where, $\"Unknown event '{key}'", "                _ = (where, $\"Unknown event '{key}'")]),
("a reserve as large as the window is accepted", [(V, "|| audio.Reserve >= audio.MaxPerWindow ||", "|| audio.Reserve > audio.MaxPerWindow ||")]),
("the charter's sounds are not checked", [(V, "            foreach (List<string> layer in c.Sounds.Layers()) Sound(assets, d, where, [.. layer]);\n", "")]),
("impacts.json of later packs is ignored", [(L, "ContentJson.Merge(impacts ??= new JsonObject(ContentJson.NodeOptions), impactsNode);", "impacts ??= impactsNode.DeepClone().AsObject();")]),
# 6. stress of the player (porteur's request)
("the stress ignores the gauge", [(S, "_settings.Pinned + _settings.Gauge * Math.Clamp(struggle.Gauge, 0f, 1f)", "_settings.Pinned")]),
("a pair adds no stress", [(S, "(struggle.Assistant is not null ? _settings.Pair : 0f)", "0f")]),
("the heart beats at the slow pace whatever the stress", [(S, "float interval = _settings.SlowBeat + (_settings.FastBeat - _settings.SlowBeat) * u;", "float interval = _settings.SlowBeat;")]),
("the heart beats under the threshold", [(S, "if (Level < _settings.Threshold || !world.Player.IsAlive)", "if (!world.Player.IsAlive)")]),
("the stress never falls back", [(S, "MathF.Max(Target, Level - rate * dt)", "Level")]),
("a kick never fades", [(S, "private float Decay(float time) => time < _kickAt ? 1f : MathF.Exp(-_settings.KickDecay * (time - _kickAt));", "private float Decay(float time) => 1f;")]),
("a disabled stress still kicks", [(S, "        if (!_settings.Enabled) return;\n        _kick", "        _kick")]),
("a disabled stress still rises", [(S, "        Beat = false;\n        if (!_settings.Enabled) return;", "        Beat = false;")]),
("the red edges do not pulse with the heart", [(S, "(0.6f + 0.4f * pulse)", "1f")]),
("a reversed beat order is accepted", [(V, "|| stress.FastBeat > stress.SlowBeat", "")]),
]
only = set(sys.argv[1:])
os.makedirs('/tmp/mut3', exist_ok=True)
out = open('/tmp/mut3/log.txt', 'a')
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
