"""ACTION-04/E3a mutations (docs/review/action-04-e3a): applies each mutation to a COPY of the branch, rebuilds, runs the
ACTION-04 tests, then the whole suite when they do not see it, restores. The copies (one per worker) are made in /tmp.
Usage: python3 mutations_script.py [M01 M02 ...]   (result in /tmp/mutA4E3a/mutations.txt)"""
import os, re, shutil, subprocess, sys
from concurrent.futures import ThreadPoolExecutor
from queue import Queue
R = os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "..", ".."))
OUT, WORKERS = "/tmp/mutA4E3a", 3
G = 'src/TopDown.Core/Ground/GroundSystem.cs'
S = 'src/TopDown.Core/Ground/GroundSettings.cs'
V = 'src/TopDown.Core/Difficulty/DifficultyResolver.cs'
L = 'src/TopDown.Core/Difficulty/DifficultyLevel.cs'
C = 'src/TopDown.Content/DifficultyLoader.cs'
W = 'src/TopDown.Core/World/GameWorld.cs'
B = 'src/TopDown.Core/World/Combat.cs'
P = 'tools/Prototypes/action04/difficulty.json'
D = 'src/TopDown.Desktop/DifficultySelection.cs'
RULE = " || victim.Tuning is { ContestsKnockedOut: true }"
CONTESTS = "return StateOf(victim).Conscious || victim.Tuning is { ContestsKnockedOut: true };"
SHOT = "        if (attacker.ExecutionAnimation == ExecutionAnimation.Shoot && !Settings.Struggle.ContestShots) return false;\n"
WOUND = "        if (victim.IsWounded && !Settings.Struggle.WoundedStruggle) return false;\n"
EARLY = "        if (victim.Tuning is { ContestsKnockedOut: true } && !StateOf(victim).Conscious) return true;\n"
ADDED = "            _struggles.Add(started);\n"
M = [
# E3-1, E3-2: the scope of the coefficients
("getting up reads the rate of the level (E3-1)", [(G, "role == GroundRole.Floor ? OwnValuesOf(actor) : ValuesOf(actor)", "ValuesOf(actor)")]),
("the struggle reads the rate without the level", [(G, "role == GroundRole.Floor ? OwnValuesOf(actor) : ValuesOf(actor)", "OwnValuesOf(actor)")]),
("the knock-out reads the strength of the level (E3-2)", [(G, "? OwnValuesOf(source).Strength : 1f", "? ValuesOf(source).Strength : 1f")]),
("the knock-out reads the resistance of the level (E3-2)", [(G, "MathF.Max(0.01f, OwnValuesOf(target).Resistance)", "MathF.Max(0.01f, ValuesOf(target).Resistance)")]),
# E3-3: who contests
("a knocked-out enemy contests at every level, Normal and Easy included", [(G, CONTESTS, "return StateOf(victim).Conscious || !victim.IsPlayer;")]),
("a knocked-out enemy contests in Easy too (loader and model)", [(L, "public static bool MayContestKnockedOut(string level) => level is Hard or Extreme;", "public static bool MayContestKnockedOut(string level) => level is Hard or Extreme or Easy;")]),
("everybody contests in Hard and Extreme, the player and allies included", [(G, CONTESTS, "return StateOf(victim).Conscious || _world.Difficulty is { ContestKnockedOut: true };")]),
("the exception never applies", [(G, RULE, "")]),
("a knocked-out enemy contests a point-blank shot", [(G, SHOT, EARLY + SHOT)]),
("a knocked-out wounded enemy contests", [(G, WOUND, EARLY + WOUND)]),
("the rule is read at the start of the struggle, not in its upkeep", [(G, "if (holds && Contests(attacker, defender)) continue;", "if (holds && Contests(attacker, defender) && StateOf(defender).Conscious) continue;")]),
("the automatic blows go on against a knocked-out enemy that contests", [(B, "ground.Contests(actor, victim)) continue;", "ground.Contests(actor, victim) && ground.StateOf(victim).Conscious) continue;")]),
("only the player's executions are contested by a knocked-out enemy", [(G, RULE, " || (attacker.IsPlayer && victim.Tuning is { ContestsKnockedOut: true })")]),
# E3-3: consciousness
("the struggle wakes the enemy up (the knock-out goes back to zero)", [(G, ADDED, ADDED + "            StateOf(victim).KnockedOutLeft = 0f;\n")]),
("the struggle stops the countdown of the knock-out", [(G, "        else if (state.KnockedOutLeft > 0f)\n", "        else if (state.KnockedOutLeft > 0f && StruggleOf(actor) is null)\n")]),
("a knocked-out enemy may reverse the struggle", [(G, "if (!StateOf(defender).Conscious) return BlockUnconscious;", "if (!StateOf(defender).Conscious && defender.Tuning is null) return BlockUnconscious;")]),
("E3-4: a knocked-out enemy starts with less gauge", [(G, "            var started = new Struggle(attacker, victim, position, gauge, _world.Time);", "            if (!StateOf(victim).Conscious) gauge = MathF.Min(0.99f, gauge + 0.15f);\n            var started = new Struggle(attacker, victim, position, gauge, _world.Time);")]),
# resolution
("the rule alone gives no tuning (a level with the rule and no coefficient)", [(V, "return values.Count == 0 && !contests ? null", "return values.Count == 0 ? null")]),
("a level with the rule alone counts as neutral", [(L, "DuoEscapable && !ContestKnockedOut && Enemies", "DuoEscapable && Enemies")]),
("the coefficients reach the non-hostile characters", [(V, "!actor.IsPlayer && player is not null && actor != player && actor.IsHostileTo(player);", "!actor.IsPlayer && player is not null && actor != player;")]),
("the player gets a tuning", [(W, "if (!isPlayer && Difficulty is not null)", "if (Difficulty is not null)"), (V, "!actor.IsPlayer && player is not null && actor != player && actor.IsHostileTo(player);", "player is not null && (actor.IsPlayer || actor.IsHostileTo(player));")]),
("the strength of the level does not reach the finishing side", [(V, "Attack = Times(own.Attack, strength),", "Attack = own.Attack,")]),
("the strength of the level does not reach the escaping side", [(V, "Escape = Times(own.Escape, strength),", "Escape = own.Escape,")]),
("the vision of the level is not read by the camera D", [('src/TopDown.Core/Fairness/ThreatFraming.cs', "MathF.Min(weapon, brain.VisionRange)", "MathF.Min(weapon, actor.Definition.Ai.VisionRange * _world.Modifier.EnemyVision)")]),
# styles (E3-7, architecture only)
("the difficulty ignores the style", [(V, "ActorGroundValues own = styled ?? ground.ValuesOf(actor.Definition.Id);", "ActorGroundValues own = ground.ValuesOf(actor.Definition.Id);")]),
("the style is forgotten for the player", [(W, "if (Definitions.StyleOf?.Invoke(actor) is { } style)", "if (!isPlayer && Definitions.StyleOf?.Invoke(actor) is { } style)")]),
("attack and escape are swapped", [(G, "values.Attack /", "values.Escape /"), (G, "defender.Escape /", "defender.Attack /")]),
("the finishing side reads the plain strength", [(G, "values.Attack /", "values.Strength /")]),
("the escaping side reads the plain strength", [(G, "defender.Escape /", "defender.Strength /")]),
("a style is on by default in the game", [('src/TopDown.Core/Definitions/DefinitionSet.cs', "CombatStyle?>? StyleOf { get; set; }", "CombatStyle?>? StyleOf { get; set; } = _ => new(\"x\", new Dictionary<string, float> { [\"strength\"] = 1.1f });")]),
# loader
("the exception is accepted by the loader for Easy and Normal", [(C, "else if (value && !DifficultyKeys.MayContestKnockedOut(name))", "else if (value && string.Empty.Length > 0)")]),
("the rule of the file is not read", [(C, "                        contests = value;\n", "                        contests = false;\n")]),
("the order of the levels is not checked", [(C, "        CheckOrder(levels);\n", "")]),
("the order of the levels is checked the wrong way", [(C, "value < easier.Value)", "value > easier.Value)")]),
# matrix
("matrix: Extreme goes back to the rate of A7 (1.5)", [(P, '        "ground.pressRate": 1.25,\n        "ground.strength": 1.1,\n        "ground.resistance": 1.1,', '        "ground.pressRate": 1.5,\n        "ground.strength": 1.1,\n        "ground.resistance": 1.1,')]),
("matrix: Easy keeps the vision of Normal", [(P, '        "ai.visionRange": 0.85,\n', '')]),
("matrix: Hard loses the exception", [(P, '      // E3-3: a knocked-out enemy contests its execution. It stays knocked out, even if it wins (E3-5).\n      "rules": { "execution.contestKnockedOut": true }\n', '')]),
("matrix: Normal gets a coefficient", [(P, '"normal": {},', '"normal": { "enemies": { "ground.pressRate": 1.1 } },')]),
# log
("the log hides the value asked when a bound acts", [(D, "(v.Capped ?", "(v.Capped && string.Empty.Length > 0 ?")]),
("the log hides the exception", [(D, "if (tuning.ContestsKnockedOut) parts", "if (tuning.ContestsKnockedOut && string.Empty.Length > 0) parts")]),
]


def run(at, command):
    return subprocess.run(command, shell=True, cwd=at, capture_output=True, text=True).stdout


def tests(at, only):
    out = run(at, "dotnet test tests/TopDown.Tests -c Release --no-build" + (" --filter FullyQualifiedName~Action04" if only else "") + " 2>&1")
    summary = [l.strip() for l in out.splitlines() if "Passed!" in l or "Failed!" in l]
    return sorted(set(re.findall(r"^\s+Failed (\S+)", out, re.M))), summary[-1] if summary else "?"


def mutate(at, mid, desc, edits):
    saved = {}
    try:
        for f, old, new in edits:
            p = os.path.join(at, f)
            text = open(p).read()
            saved.setdefault(p, text)
            if text.count(old) != 1: return f"{mid}  N/A (found {text.count(old)} times in {f})  {desc}\n"
            open(p, 'w').write(text.replace(old, new))
        built = run(at, "dotnet build tests/TopDown.Tests -c Release --nodeReuse:false 2>&1")
        if " 0 Error(s)" not in built:
            return f"{mid}  COMPILE  {desc}\n" + "\n".join(sorted(set(re.findall(r"error \w+: [^\[]*", built))))[:600] + "\n"
        fails, summary = tests(at, True)
        if not fails: fails, summary = tests(at, False)
        text = f"{mid}  {'KILLED' if fails else 'SURVIVED'}  {desc}\n    {', '.join(sorted({f for f, _, _ in edits}))}\n    {summary}\n"
        for f in fails[:6]: text += f"    - {f.replace('TopDown.Tests.', '')}\n"
        return text + (f"    ... and {len(fails) - 6} more\n" if len(fails) > 6 else "")
    finally:
        for p, text in saved.items(): open(p, 'w').write(text)


only = set(sys.argv[1:])
os.makedirs(OUT, exist_ok=True)
free = Queue()
for n in range(WORKERS):
    copy = f"{OUT}/copy{n}"
    shutil.rmtree(copy, ignore_errors=True)
    shutil.copytree(R, copy, ignore=shutil.ignore_patterns("bin", "obj"))
    free.put(copy)


def work(item):
    i, (desc, edits) = item
    at = free.get()
    try:
        text = mutate(at, f"M{i:02d}", desc, edits)
        print(text.splitlines()[0], flush=True)
        return text
    finally:
        free.put(at)


with ThreadPoolExecutor(WORKERS) as pool:
    results = list(pool.map(work, [x for x in enumerate(M, 1) if not only or f"M{x[0]:02d}" in only]))
open(f"{OUT}/mutations.txt", "w").write("".join(results))
print({k: sum(1 for r in results if f"  {k}" in r.splitlines()[0]) for k in ("KILLED", "SURVIVED", "COMPILE", "N/A")})
