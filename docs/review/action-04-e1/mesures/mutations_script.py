"""ACTION-04/E1 mutations (docs/review/action-04-e1): applies each mutation to the E1 branch, rebuilds, runs the WHOLE test
suite, restores. Usage: python3 mutations_script.py [M01 M02 ...]  (log in /tmp/mutA4/log.txt)."""
import subprocess, sys, os, re
R = os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "..", ".."))
RES = 'src/TopDown.Core/Difficulty/DifficultyResolver.cs'
LV = 'src/TopDown.Core/Difficulty/DifficultyLevel.cs'
LD = 'src/TopDown.Content/DifficultyLoader.cs'
W = 'src/TopDown.Core/World/GameWorld.cs'
E = 'src/TopDown.Core/Ai/EnemyBrain.cs'
G = 'src/TopDown.Core/Ground/GroundSystem.cs'
TT = 'tests/TopDown.Tests/Action04IdentityTraceTests.cs'
SPAWN = "        else if (Difficulty is not null) actor.Tuning = TopDown.Core.Difficulty.DifficultyResolver.Resolve("
CONCERNS = "        !actor.IsPlayer && player is not null && actor != player && actor.IsHostileTo(player);"
M = [
# who is tuned (T8)
("the hostility test dropped: an ally of the player is tuned", [(RES, CONCERNS, "        !actor.IsPlayer && player is not null && actor != player;")]),
("the player is tuned like an enemy", [(RES, CONCERNS, "        player is null || actor == player || actor.IsHostileTo(player);"),
    (W, "        if (isPlayer) Player = actor;\n        else if (Difficulty", "        if (isPlayer) Player = actor;\n        if (Difficulty")]),
("the coefficient is written into the shared 'default' floor entry", [(RES, "            ActorGroundValues own = ground.ValuesOf(actor.Definition.Id);",
    "            if (ground.Actors.TryGetValue(\"default\", out ActorGroundSettings? shared) && shared.PressRate is { } pr) shared.PressRate = pr * level.Coefficient(DifficultyKeys.PressRate);\n            ActorGroundValues own = ground.ValuesOf(actor.Definition.Id);")]),
# neutral identity
("a neutral level still resolves (×1 multiplied and bounded)", [(RES, "        if (level is null || level.IsNeutral || !Concerns", "        if (level is null || !Concerns"),
    (RES, "        if (style == 1f && difficulty == 1f) return individual;\n", "")]),
("a key the level does not list is still bounded", [(RES, "        if (style == 1f && difficulty == 1f) return individual;\n", "")]),
("a lower bound of 0.5 (an AI that never presses starts pressing)", [(RES, "        float effective = MathF.Min(requested, cap);", "        float effective = MathF.Max(MathF.Min(requested, cap), 0.5f);")]),
("no upper bound on the effective value", [(RES, "        float effective = MathF.Min(requested, cap);", "        float effective = requested;")]),
("the modifier is lost from a tuned vision", [(RES, "            requested *= after;\n", "")]),
("the style layer is not neutral", [(RES, "    private static float StyleCoefficient(string key) => 1f;", "    private static float StyleCoefficient(string key) => 1.1f;")]),
# wiring
("D and CanSee read the vision of the definition, not the tuned one", [(E, "Tuned(DifficultyKeys.VisionRange, _ai.VisionRange * _world.Modifier.EnemyVision)", "_ai.VisionRange * _world.Modifier.EnemyVision")]),
("the vision angle is not tuned", [(E, "Geo.DegToRad(Tuned(DifficultyKeys.VisionAngle, _ai.VisionAngleDegrees))", "Geo.DegToRad(_ai.VisionAngleDegrees)")]),
("the hearing is not tuned", [(W, "                float hearing = actor.Tuning is { } tuning", "                float hearing = actor.Tuning is { } tuning && false")]),
("the shared alert is not tuned", [(E, "        float alertRadius = Tuned(DifficultyKeys.AlertAllies, _ai.AlertAlliesRadius);", "        float alertRadius = _ai.AlertAlliesRadius;")]),
("the floor reads the definition id, not the instance", [(G, "=> actor.Tuning?.Ground ?? Settings.ValuesOf(actor.Definition.Id);", "=> Settings.ValuesOf(actor.Definition.Id);")]),
("lose-target time not tuned (range [1, 1] in E1)", [(E, "Tuned(DifficultyKeys.LoseTarget, _ai.LoseTargetTime)", "_ai.LoseTargetTime")]),
# isolation, determinism
("the world reads the level live instead of keeping its own", [(W, "        Difficulty = definitions.Difficulty;\n", ""),
    (W, "    public TopDown.Core.Difficulty.DifficultyLevel? Difficulty { get; }", "    public TopDown.Core.Difficulty.DifficultyLevel? Difficulty => Definitions.Difficulty;")]),
("tunings cached per definition id across worlds", [(W, SPAWN, "        else if (Difficulty is not null) actor.Tuning = TuningCache.TryGetValue(definition.Id, out var cached) ? cached : TuningCache[definition.Id] = TopDown.Core.Difficulty.DifficultyResolver.Resolve("),
    (W, "    private int _nextActorId = 1;", "    private int _nextActorId = 1;\n    private static readonly Dictionary<string, TopDown.Core.Difficulty.ActorTuning?> TuningCache = new();")]),
("one tuning shared by the instances of a definition in a world", [(W, SPAWN, "        else if (Difficulty is not null) actor.Tuning = _actors.FirstOrDefault(a => a.Definition == definition && a != actor)?.Tuning ?? TopDown.Core.Difficulty.DifficultyResolver.Resolve(")]),
("a random draw added when a character is tuned", [(W, SPAWN, "        else if (Difficulty is not null && Random.Next() >= 0) actor.Tuning = TopDown.Core.Difficulty.DifficultyResolver.Resolve(")]),
# validation (T12, T8b)
("a frozen key becomes configurable", [(LD, "        if (DifficultyKeys.Frozen.Contains(key))", "        if (false && DifficultyKeys.Frozen.Contains(key))"),
    (LV, "        [PressRate] = new(0.5f, 2f),", "        [PressRate] = new(0.5f, 2f),\n        [\"ai.reactionTime\"] = new(0.5f, 2f),")]),
("the model accepts a non-finite coefficient", [(LV, "            if (!float.IsFinite(coefficient) || coefficient < range.Min", "            if (coefficient < range.Min")]),
("the loader no longer checks finiteness (the range check remains)", [(LD, "        if (!double.IsFinite(asDouble) || !float.IsFinite(value) || asDouble < range.Min", "        if (asDouble < range.Min")]),
("the loader no longer checks the range", [(LD, "|| asDouble < range.Min || asDouble > range.Max)\n        {", ")\n        {")]),
("the loader checks the range after the conversion to float", [(LD, "|| asDouble < range.Min || asDouble > range.Max)", "|| value < range.Min || value > range.Max)")]),
("an unknown level set to null is accepted", [(LD, "            if (!DifficultyKeys.Levels.Contains(name))\n            {\n                _diagnostics.Error(source, $\"Unknown difficulty level '{name}' ignored (known: {string.Join(\", \", DifficultyKeys.Levels)}).\");\n                return;", "            if (string.Empty.Length > 0)\n            {\n                _diagnostics.Error(source, $\"Unknown difficulty level '{name}' ignored (known: {string.Join(\", \", DifficultyKeys.Levels)}).\");\n                return;")]),
("Normal accepts any coefficient (loader and model)", [(LD, "        if (level == DifficultyKeys.Normal && value != 1f)", "        if (string.Empty.Length > 0)"),
    (LV, "        if (name == DifficultyKeys.Normal && !IsNeutral) throw", "        if (string.Empty.Length > 0) throw"), (LV, "        if (!normal.IsNeutral) throw", "        if (string.Empty.Length > 0) throw")]),
("Normal can be removed by a pack without an error", [(LD, "            if (name == DifficultyKeys.Normal)\n            {", "            if (string.Empty.Length > 0)\n            {")]),
("the strict duo is accepted before E4", [(LD, "                    else if (!value)\n                        _diagnostics.Error", "                    else if (!value)\n                        escapable = false;\n                    else if (string.Empty.Length > 0) _diagnostics.Error"),
    (LV, "        if (!duoEscapable) throw", "        if (string.Empty.Length > 0) throw")]),
("a common rule is accepted silently", [(LD, "                _diagnostics.Error(at, CommonRules.Any", "                if (string.Empty.Length > 0) _diagnostics.Error(at, CommonRules.Any")]),
("an unknown level is kept (loader)", [(LD, "            if (!DifficultyKeys.Levels.Contains(name))\n            {\n                _diagnostics.Error(source, $\"Unknown difficulty level '{name}' ignored (known: {string.Join(\", \", DifficultyKeys.Levels)}).\");\n                continue;", "            if (string.Empty.Length > 0)\n            {\n                _diagnostics.Error(source, $\"Unknown difficulty level '{name}' ignored (known: {string.Join(\", \", DifficultyKeys.Levels)}).\");\n                continue;")]),
# merge (T10)
("a conflict between packs is silent", [(LD, "                if (target.TryGetValue(key, out Entry? previous) && !JsonNode.DeepEquals(previous.Value, value))", "                if (false && target.TryGetValue(key, out Entry? previous) && !JsonNode.DeepEquals(previous.Value, value))")]),
("the earlier pack wins a conflict", [(LD, "                target[key] = new Entry(value?.DeepClone(), packId);", "                if (!target.ContainsKey(key)) target[key] = new Entry(value?.DeepClone(), packId);")]),
("a level set to null is not removed", [(LD, "            _levels[name] = null;\n", "")]),
("a level defined again keeps what the removed one had", [(LD, "            _levels[name] = null;\n", "            _ghost = existing ?? _ghost;\n            _levels[name] = null;\n"),
    (LD, "            _levels[name] = existing = new LevelEntries { Pack = packId };", "            _levels[name] = existing = _ghost ?? new LevelEntries { Pack = packId };"),
    (LD, "    private readonly DiagnosticList _diagnostics;", "    private readonly DiagnosticList _diagnostics;\n    private LevelEntries? _ghost;")]),
# corrections of the second counter-review (R1-01 to R1-03)
("R1-01: the catalog accepts an unknown key", [(LV, "            if (!DifficultyKeys.Levels.Contains(key)) throw new ArgumentException($\"Unknown difficulty level '{key}'.\", nameof(levels));\n", "")]),
("R1-01: the catalog accepts a level filed under another name", [(LV, "            if (level is null || level.Name != key) throw", "            if (level is null) throw")]),
("R1-01: the catalog levels stay a mutable dictionary", [(LV, "        Levels = new System.Collections.ObjectModel.ReadOnlyDictionary<string, DifficultyLevel>(copy);", "        Levels = copy;")]),
("R1-01: the ranges stay a mutable dictionary", [(LV, "    }.ToFrozenDictionary(StringComparer.Ordinal);", "    };")]),
("R1-01: the frozen keys stay a mutable set", [(LV, "    }.ToFrozenSet(StringComparer.Ordinal);", "    };")]),
("R1-01: the resolved values are the resolver's own list", [(RES, "        Values = Array.AsReadOnly(values.ToArray());", "        Values = values;")]),
("R1-02: Normal checked after the conversion to float", [(LD, "        if (level == DifficultyKeys.Normal && asDouble != 1.0)", "        if (level == DifficultyKeys.Normal && value != 1f)")]),
("R1-03: the identity comparison ignores extra entries", [(TT, "        var extra = now.Keys.Where(k => !expected.ContainsKey(k)).Order(StringComparer.Ordinal).ToList();", "        var extra = new List<string>();")]),
("R1-03: the identity comparison ignores missing entries (values compared only where present)", [(TT, "        var missing = expected.Keys.Where(k => !now.ContainsKey(k)).Order(StringComparer.Ordinal).ToList();", "        var missing = new List<string>();"),
    (TT, "            .Where(p => now[p.Key] != p.Value)", "            .Where(p => now.ContainsKey(p.Key) && now[p.Key] != p.Value)")]),
("R1-03: the comparisons are silently skipped (the former guard)", [(TT, "    private static void RequireE1() =>\n        Assert.True(", "    private static void RequireE1() =>\n        _ = (")]),
]

only = set(sys.argv[1:])
os.makedirs('/tmp/mutA4', exist_ok=True)
out = open('/tmp/mutA4/log.txt', 'a')
for i, (desc, edits) in enumerate(M, 1):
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
        b = subprocess.run("dotnet build tests/TopDown.Tests -c Release 2>&1 | tail -3", shell=True, cwd=R, capture_output=True, text=True).stdout
        if " 0 Error(s)" not in b:
            out.write(f"{mid}  COMPILE  {desc}\n{b}\n"); print(mid, "compile"); continue
        t = subprocess.run("dotnet test tests/TopDown.Tests -c Release --no-build 2>&1", shell=True, cwd=R, capture_output=True, text=True).stdout
        fails = sorted(set(re.findall(r"^\s+Failed (\S+)", t, re.M)))
        s = [l for l in t.splitlines() if "Passed!" in l or "Failed!" in l]
        summ = s[-1].strip() if s else "?"
        status = "KILLED" if fails else "SURVIVED"
        out.write(f"{mid}  {status}  {desc}\n    {', '.join(sorted(set(f for f, _, _ in edits)))}\n    {summ}\n")
        for f in fails[:6]: out.write(f"    - {f.replace('TopDown.Tests.', '')}\n")
        if len(fails) > 6: out.write(f"    ... and {len(fails) - 6} more\n")
        out.flush(); print(mid, status, len(fails), flush=True)
    finally:
        for p, s in saved.items(): open(p, 'w').write(s)
