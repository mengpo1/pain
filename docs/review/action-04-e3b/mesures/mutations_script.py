"""ACTION-04/E3b mutations (docs/review/action-04-e3b): applies each mutation to a COPY of the branch, rebuilds, runs the
E3b tests, then those of ACTION-04, then the whole suite as long as none sees it, restores. The copies (one per worker) are made in /tmp.
Usage: python3 mutations_script.py [M01 M02 ...]   (result in /tmp/mutA4E3b/mutations.txt). M01 to M40: first delivery; M41 to M70: R1 and R2; M71 to M87: R3; M88 on: R4."""
import os, re, shutil, subprocess, sys
from concurrent.futures import ThreadPoolExecutor
from queue import Queue
R = os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "..", ".."))
OUT, WORKERS = "/tmp/mutA4E3b", 3
A = 'src/TopDown.Core/World/Actor.cs'
B = 'src/TopDown.Core/World/Combat.cs'
W = 'src/TopDown.Core/World/GameWorld.cs'
G = 'src/TopDown.Core/Ground/GroundSystem.cs'
V = 'src/TopDown.Core/Difficulty/DifficultyResolver.cs'
L = 'src/TopDown.Core/Difficulty/DifficultyLevel.cs'
S = 'src/TopDown.Core/Definitions/PunchSettings.cs'
C = 'src/TopDown.Content/DifficultyLoader.cs'
X = 'src/TopDown.Content/ContentValidator.cs'
K = 'src/TopDown.Content/ContentLoader.cs'
P = 'tools/Prototypes/action04/difficulty.json'
N = 'tools/Prototypes/action04/punches.json'
F = 'tools/Prototypes/action04/ground.json'
T = 'src/TopDown.Core/Ground/GroundSettings.cs'
TAKEN = "            if (target.TakePunch(striker.Impact, punches.Recovery, _world.Time))\n            {\n"
STANDING = "balance <= 1f || !(TakesPunchesStanding || IsStaggered)"
M = [
# who resists
("the balance is active in Normal (every enemy starts with 4)", [(N, '"default": { "impact": 1, "balance": 1,', '"default": { "impact": 1, "balance": 4,')]),
("the balance of Extreme reaches the player", [(W, "        if (actor.Tuning is { } tuning)\n", "        if (isPlayer && Difficulty is { } own) actor.Strike = actor.Strike with { Balance = own.Coefficient(TopDown.Core.Difficulty.DifficultyKeys.Balance) };\n        if (actor.Tuning is { } tuning)\n")]),
("the loader accepts the balance outside Extreme", [(C, "asDouble != 1.0 && !DifficultyKeys.MayChange(level, key)", "asDouble != 1.0 && string.Empty.Length > 0")]),
("the balance is allowed in Hard (loader and model)", [(L, "key != Balance || level == Extreme;", "key != Balance || level is Extreme or Hard;")]),
("the model accepts the balance outside Extreme", [(L, "if (coefficient != 1f && !DifficultyKeys.MayChange(name, key))", "if (coefficient != 1f && !DifficultyKeys.MayChange(name, key) && string.Empty.Length > 0)")]),
("the dog resists like the others", [(N, '"dog": { "balanceAt": { "hard": 2, "extreme": 2 },', '"dog": { "balance": 1,')]),
("the brute resists on its balance instead of its immunity", [(B, "is { } punches && !immune\n", "is { } punches\n"), (V, "strike is { } punches && !actor.Definition.KnockdownImmune", "strike is { } punches")]),
# number of punches
("Extreme asks for three punches", [(P, '"combat.balance": 4', '"combat.balance": 3')]),
("one punch too many (falls below the balance, not at it)", [(A, "return BalanceLost < balance - BalanceTolerance;", "return BalanceLost <= balance + BalanceTolerance;")]),
("no tolerance for float noise", [(A, "BalanceLost < balance - BalanceTolerance", "BalanceLost < balance")]),
("every punch counts for one, whatever the impact", [(A, "BalanceLost += impact;", "BalanceLost += 1f;")]),
# separation
("the strength serves as the impact", [(B, "target.TakePunch(striker.Impact,", "target.TakePunch(hit.Source is { } by ? _world.Ground?.ValuesOf(by).Strength ?? 1f : 1f,")]),
("a punch taken costs health", [(B, TAKEN, TAKEN + "                target.Health -= 1f;\n")]),
("a punch taken makes the weapon fall", [(B, TAKEN, TAKEN + "                DropWeapon(target, hit.Direction * 60f);\n")]),
("the impact of the striker's style also multiplies its strength", [(V, "float strength = Times(own.Strength, style.Coefficient(CombatStyle.Strength));", "float strength = Times(Times(own.Strength, style.Coefficient(CombatStyle.Strength)), style.Coefficient(CombatStyle.Impact));")]),
("the punches wear the knock-out condition: the last one always knocks out", [(B, "            _world.Ground?.OnKnockedDown(target, hit);\n", "            _world.Ground?.OnKnockedDown(target, hit);\n            if (target.Tuning is not null && hit.DamageType == StrikeValues.PunchType && _world.Ground is { } g) g.StateOf(target).KnockedOutLeft = 1f;\n")]),
# the stagger
("the stagger opens the enemy to the next hit", [(B, "!target.IsStaggered && Rules.Combat", "Rules.Combat")]),
("the stagger is not recognised: the second punch floors", [(A, "_staggered = State == ActorState.Stunned;", "_staggered = false;")]),
("no stagger at all", [(B, "                target.Stagger(MathF.Max(hit.StunDuration, target.PunchStagger * striker.Stagger));\n", "")]),
("the stagger lasts twice as long", [(N, '"hard": 0.5, "extreme": 0.45', '"hard": 1.0, "extreme": 0.9')]),
("another daze during the stagger keeps the exemption", [(A, "        if (duration <= 0f) return;\n        _staggered = false;\n", "        if (duration <= 0f) return;\n")]),
("the stagger ignores the style of the striker", [(B, "target.PunchStagger * striker.Stagger", "target.PunchStagger")]),
# the recovery
("the balance never recovers", [(A, "if (time - _lastPunchTime > recovery + TimerTolerance) BalanceLost = 0f;", "if (time - _lastPunchTime > recovery + 1e9f) BalanceLost = 0f;")]),
("the balance recovers after one second", [(N, '"recovery": 1.5', '"recovery": 1')]),
("the wait is counted from the first punch", [(A, "        _lastPunchTime = time;\n", "        if (BalanceLost == 0f) _lastPunchTime = time;\n")]),
("the balance is not whole after a fall", [(A, "        if (state == ActorState.KnockedDown) BalanceLost = 0f;\n", "")]),
# which blows, which states
("every knock-down blow in melee is taken on the balance", [(B, "Method: HitMethod.Melee, DamageType: StrikeValues.PunchType }", "Method: HitMethod.Melee }")]),
("thrown things are taken on the balance too", [(B, "Knockdown: true, Method: HitMethod.Melee, DamageType", "Knockdown: true, DamageType")]),
("a character on the floor or getting up resists", [(A, STANDING, "balance <= 1f")]),
("dazed by something else, it resists", [(A, "|| IsStaggered)", "|| State == ActorState.Stunned)")]),
("an enemy finishing somebody off does not resist", [(A, "=> CanAct || State == ActorState.Executing || (", "=> CanAct || (")]),
# the layers
("the difficulty ignores the style of the target", [(V, "DifficultyKeys.Balance, punches.Balance, 1f,", "DifficultyKeys.Balance, 1f, 1f,")]),
("the style is forgotten for the player", [(W, "if (Definitions.Punches is not null) actor.Strike", "if (Definitions.Punches is not null && !isPlayer) actor.Strike")]),
("a character listed with one value loses the default of the other", [(S, "own?.Impact ?? shared?.Impact ?? 1f", "own is not null ? own.Impact ?? 1f : shared?.Impact ?? 1f")]),
("the file is not read", [(K, "Punches = punches is null ? null : TryDeserialize", "Punches = punches is null || string.Empty.Length == 0 ? null : TryDeserialize")]),
("the rule runs without the file", [('src/TopDown.Core/Definitions/DefinitionSet.cs', "public PunchSettings? Punches { get; init; }", "public PunchSettings? Punches { get; init => field = value ?? new PunchSettings(); }")]),
# after the counter-review
("a staggering enemy stops a door like a wall", [('src/TopDown.Core/World/DoorSystem.cs', "(actor.CanAct || actor.IsStaggered)", "actor.CanAct")]),
("a staggering enemy can be finished off standing", [(B, "target.State == ActorState.Stunned && !target.IsStaggered && Rules.Execution", "target.State == ActorState.Stunned && Rules.Execution")]),
("a recovery shorter than the stagger is accepted", [('src/TopDown.Content/ContentValidator.cs', "punches.Recovery <= punches.Stagger)", "punches.Recovery < 0f)")]),
("a resistance without its file is silent", [('src/TopDown.Content/ContentValidator.cs', "l.Coefficient(TopDown.Core.Difficulty.DifficultyKeys.Balance) != 1f)", "l.Coefficient(TopDown.Core.Difficulty.DifficultyKeys.Balance) > 99f)")]),
# R1: the brake
("R1: no brake at all", [(B, "            target.BrakeUnderPunch();\n", "")]),
("R1: the brake comes after the shove", [(B, "            target.BrakeUnderPunch();\n", ""), (B, "                target.Velocity += hit.Direction * hit.Knockback * punches.Recoil;\n", "                target.Velocity += hit.Direction * hit.Knockback * punches.Recoil;\n                target.Velocity *= target.PunchSpeedKept;\n")]),
("R1: only a punch taken standing brakes, not the one that floors", [(B, "            target.BrakeUnderPunch();\n", ""), (B, "                target.Velocity += hit.Direction * hit.Knockback * punches.Recoil;\n", "                target.Velocity = target.Velocity * target.PunchSpeedKept + hit.Direction * hit.Knockback * punches.Recoil;\n")]),
("R1: the second punch brakes the shove of the first", [(A, "PunchSpeedKept < 1f && TakesPunchesStanding", "PunchSpeedKept < 1f && (TakesPunchesStanding || IsStaggered)")]),
("R1: a body on the floor is braked", [(A, "PunchSpeedKept < 1f && TakesPunchesStanding", "PunchSpeedKept < 1f")]),
("R1: the brake reaches whoever is neither the player nor its enemy", [(W, "&& (isPlayer || TopDown.Core.Difficulty.DifficultyResolver.Concerns(actor, Player)))", "&& string.Empty.Length == 0)")]),
("R1: the brake reaches the brute", [(W, "is { } kept && !definition.KnockdownImmune", "is { } kept"), (B, "is { } punches && !immune\n", "is { } punches\n")]),
("R1: the brake of Extreme serves every level", [(W, "kept.GetValueOrDefault(level, 1f)", 'kept.GetValueOrDefault("extreme", 1f)')]),
("R1: a level not listed is stopped dead", [(W, "kept.GetValueOrDefault(level, 1f)", "kept.GetValueOrDefault(level, 0f)")]),
("R1: Normal keeps some speed", [(N, '"normal": 0,', '"normal": 0.1,')]),
("R1: the recoil is not read", [(B, "hit.Knockback * punches.Recoil", "hit.Knockback * 0.5f")]),
("R1: a share above 1 is accepted", [('src/TopDown.Content/ContentValidator.cs', "kept >= 0f && kept <= 1f", "kept >= 0f")]),
# R2: the dog
("R2: the dog falls at the first punch in Hard", [(N, '"hard": 2, "extreme": 2', '"hard": 1, "extreme": 2')]),
("R2: the balance of the level is multiplied by the coefficient too", [(V, "values.Add(new TunedValue(DifficultyKeys.Balance, punches.Balance, own, own));", "Add(values, level, DifficultyKeys.Balance, own, 1f, float.PositiveInfinity);")]),
("R2: the balance of the level forgets the style", [(W, "            balanceAt *= style.Coefficient(TopDown.Core.Difficulty.CombatStyle.Balance);\n", "")]),
("R2: the balance of the level is lost where the level is neutral", [(V, "(level.IsNeutral && balanceAt is null)", "level.IsNeutral")]),
("R2: a crouching dog falls at the first punch", [(A, " || (State == ActorState.Leaping && LeapPhase != LeapPhase.Airborne);", ";")]),
("R2: a dog in the air takes the punch standing", [(A, " && LeapPhase != LeapPhase.Airborne);", ");")]),
("R2: the punch does not end the leap", [(A, "        if (State == ActorState.Leaping) EndLeap(Definition.Ai.Leap?.Cooldown ?? 0f);\n", "")]),
("R2: a punch lets the dog leap again at once", [(A, "EndLeap(Definition.Ai.Leap?.Cooldown ?? 0f)", "EndLeap(0f)")]),
("R2: the dog struggles", [(G, "|| DiesUnder(attacker, victim) || attacker.ExecutesAlone) return false;", "|| attacker.ExecutesAlone) return false;"), (B, "if (_world.Ground?.DiesUnder(actor, victim) == true)", "if (_world.Ground?.DiesUnder(actor, victim) == true && !_world.Ground.Contests(actor, victim))")]),
("R2: it dies before the end of the wind-up", [(B, "            if (actor.ExecutionElapsed < actor.NextStrikeAt) continue;\n", "            if (actor.ExecutionElapsed < actor.NextStrikeAt && _world.Ground?.DiesUnder(actor, victim) != true) continue;\n")]),
("R2: it dies before the player is there", [(B, "if (inPlace) FinishContested(actor);", "FinishContested(actor);")]),
("R2: a wall keeps the player from ever being there", [(B, "return left <= 0.5f || left > distance - 0.1f;", "return left <= 0.5f;")]),
("R2: it takes the usual blows", [(B, "if (inPlace) FinishContested(actor);", "if (inPlace) Strike(actor, victim, weapon, Geo.NormalizeOrZero(toVictim), scale);")]),
("R2: it dies from beside too", [(G, " && PositionOf(attacker.ExecutionAnimation) == GroundSettings.Mounted;", ";")]),
("R2: the rule is for everybody", [(G, "Settings.Enabled && Settings.DiesWhenMounted(victim.Definition.Id) && ", "Settings.Enabled && ")]),
("R2: the rule stays with the floor rules off", [(G, "Settings.Enabled && Settings.DiesWhenMounted", "Settings.DiesWhenMounted")]),
("R2: the default entry is not read", [('src/TopDown.Core/Ground/GroundSettings.cs', " ?? Actors.GetValueOrDefault(DefaultKey)?.DiesWhenMounted ?? false", " ?? false")]),
("R2: the fall alone kills", [(B, "            _world.Ground?.OnKnockedDown(target, hit);\n", "            _world.Ground?.OnKnockedDown(target, hit);\n            if (_world.Ground?.Settings.DiesWhenMounted(target.Definition.Id) == true) Kill(target, hit);\n")]),
# R3 (section 13)
("R3: the player falls at the first punch", [(N, '"player": { "balance": 2, ', '"player": { "balance": 1, ')]),
("R3: two punches in Hard are lost for the ordinary enemies", [(N, '"balanceAt": { "hard": 2 }, "staggerAt"', '"staggerAt"')]),
("R3: the dog takes the stagger of the humans", [(N, '"extreme": 2 }, "stagger": 0.3 }', '"extreme": 2 } }')]),
("R3: the stagger of the level is not read", [(S, "if (values.StaggerAt is { } levels && levels.TryGetValue(level, out float at)) return at;\n", "")]),
("R3: the stagger of the character is not read", [(S, "if (values.Stagger is { } own) return own;", "")]),
("R3: the stagger is the one of the file again", [(B, "target.PunchStagger * striker.Stagger", "punches.Stagger * striker.Stagger")]),
("R3: the daze of the weapon is lost", [(B, "MathF.Max(hit.StunDuration, target.PunchStagger * striker.Stagger)", "target.PunchStagger * striker.Stagger")]),
("R3: no respite", [(B, "MathF.Max(source.AttackCooldown, target.PunchRespite)", "source.AttackCooldown")]),
("R3: the respite shortens a longer cooldown", [(B, "MathF.Max(source.AttackCooldown, target.PunchRespite)", "target.PunchRespite")]),
("R3: the respite holds the player back too", [(S, "Actors.GetValueOrDefault(actorId)?.Respite ??", "Actors.GetValueOrDefault(\"player\")?.Respite ??")]),
("R3: the player is not braked", [(W, "(isPlayer || TopDown.Core.Difficulty.DifficultyResolver.Concerns(actor, Player))", "TopDown.Core.Difficulty.DifficultyResolver.Concerns(actor, Player)")]),
("R3: the coefficients of the enemies reach the player", [(W, "if (!isPlayer && Difficulty is not null)", "if (Difficulty is not null)"), (V, " || !Concerns(actor, player)) return null;", ") return null;")]),
("R3: without a difficulty, the staggers are those of Extreme", [(W, "Difficulty?.Name ?? TopDown.Core.Difficulty.DifficultyKeys.Normal;", "Difficulty?.Name ?? \"extreme\";")]),
("R3: a stagger as long as the recovery is accepted", [(X, "else if (seconds >= punches.Recovery)", "else if (seconds > punches.Recovery)")]),
("R3: a respite as long as the recovery is accepted", [(X, "respite < punches.Recovery)", "respite <= punches.Recovery)")]),
("R3: a balance per level on the player goes unnoticed", [(X, "if (actor == \"player\" && values.BalanceAt", "if (actor == \"nobody\" && values.BalanceAt")]),
("R3: the run is not stopped dead in Extreme", [(N, '"hard": 0, "extreme": 0 }', '"hard": 0, "extreme": 0.2 }')]),
# R4: one press executes
("R4: attacker and defender swapped: the player on the floor is the one that no longer struggles", [(G, "attacker.IsPlayer && !victim.IsPlayer\n", "!attacker.IsPlayer && victim.IsPlayer\n")]),
("R4: whoever attacks, the player on the floor no longer struggles", [(G, "attacker.IsPlayer && !victim.IsPlayer\n", "true\n")]),
("R4: the AI between themselves are concerned", [(G, "attacker.IsPlayer && !victim.IsPlayer\n", "!victim.IsPlayer\n")]),
("R4: the level is not read", [(G, "Settings.Struggle.SinglePress.Contains(_world.Difficulty?.Name ?? Difficulty.DifficultyKeys.Normal)", "Settings.Struggle.SinglePress.Count > 0")]),
("R4: Hard too in the pack", [(F, '["easy", "normal"]', '["easy", "normal", "hard"]')]),
("R4: Normal forgotten in the pack", [(F, '["easy", "normal"]', '["easy"]')]),
("R4: without a difficulty, never", [(G, "Contains(_world.Difficulty?.Name ?? Difficulty.DifficultyKeys.Normal)", "Contains(_world.Difficulty?.Name ?? \"\")")]),
("R4: active by default, without the pack", [(T, "public List<string> SinglePress { get; set; } = new();", "public List<string> SinglePress { get; set; } = [\"normal\"];")]),
("R4: the anatomy is not read: the dog beside the player too", [(G, "        && Settings.Struggle.SinglePressAnatomies.Contains(victim.Definition.Anatomy)\n", "")]),
("R4: astride the dog too", [(G, " && !victim.IsWounded && !DiesUnder(attacker, victim);", " && !victim.IsWounded;"), (G, "        && Settings.Struggle.SinglePressAnatomies.Contains(victim.Definition.Anatomy)\n", "")]),
("R4: a shot too", [(G, "        && attacker.ExecutionAnimation != ExecutionAnimation.Shoot && !victim.IsWounded", "        && !victim.IsWounded")]),
("R4: a wounded enemy too", [(G, "ExecutionAnimation.Shoot && !victim.IsWounded &&", "ExecutionAnimation.Shoot &&")]),
("R4: a conscious enemy still struggles", [(G, " || attacker.ExecutesAlone) return false;", ") return false;")]),
("R4: each blow of the fists needs a press again", [(B, "execution.StrikeOnInput && !actor.ExecutesAlone;", "execution.StrikeOnInput;")]),
("R4: no press is needed in any execution, at any level", [(B, "execution.StrikeOnInput && !actor.ExecutesAlone;", "execution.StrikeOnInput && string.Empty.Length > 0;")]),
("R4: dead as soon as the place is taken", [(B, "if (_world.Ground?.DiesUnder(actor, victim) == true)", "if (_world.Ground?.DiesUnder(actor, victim) == true || actor.ExecutesAlone)")]),
("R4: a player that turns a struggle over executes without another press", [(B, "animation, strikes, side)) return false;\n        actor.Velocity", "animation, strikes, side)) return false;\n        _world.Ground?.OnExecutionStarted(actor, victim);\n        actor.Velocity")]),
("R4: no letting go", [(G, "            if (letGo)\n            {\n                LetGo(player);", "            letGo = false;\n            if (letGo)\n            {\n                LetGo(player);")]),
("R4: letting go picks up or throws as well", [(G, "                LetGo(player);\n                _playerSwallowUntil = _world.Time + Settings.Presses.SwallowAfter;\n", "                LetGo(player);\n                _playerSwallowUntil = _world.Time + Settings.Presses.SwallowAfter;\n                letGo = false;\n")]),
("R4: a key held down since before the press lets go", [(G, "        _moveReleased = false;\n", "        _moveReleased = true;\n")]),
("R4: the release of the keys carries over to the next execution", [(G, "        _moveReleased = false;\n", "")]),
("R4: letting go, then again at once", [(G, "        player.EndExecution();\n        StateOf(player).NoExecuteUntil = _world.Time + Settings.Struggle.RetryDelay;\n", "        player.EndExecution();\n")]),
("R4: letting go counts as a struggle won by the victim", [(G, "if (victim is not null) Release(victim, 0f, won: false);", "if (victim is not null) Release(victim, 0f, won: true);")]),
("R4: letting go after the final blow", [(G, "            if (player.ExecutionFinished)\n            {\n                letGo =", "            if (player.ExecutionFinished && string.Empty.Length > 0)\n            {\n                letGo =")]),
("R4: mashing in the recovery chains a second execution", [(G, "return letGo || commands.InteractPressed;", "return letGo;")]),
("R4: letting go just too late throws the weapon", [(G, "letGo = Settings.Struggle.LetGo == LetGoInput.Throw && commands.PickupOrThrowPressed;", "letGo = false;")]),
("R4: mashing right after the recovery chains a second execution", [(G, " || (commands.InteractPressed && _world.Time < _executeSwallowUntil);", ";")]),
("R4: the presses of the execution are not swallowed (attack)", [(G, "                _playerSwallowUntil = _world.Time + Settings.Presses.SwallowAfter;\n            }\n\n            return true;", "                _playerSwallowUntil = _world.Time + Settings.Presses.SwallowAfter;\n            }\n\n            return false;")]),
("R4: after letting go, the mashed key attacks", [(G, "                LetGo(player);\n                _playerSwallowUntil = _world.Time + Settings.Presses.SwallowAfter;\n", "                LetGo(player);\n")]),
("R4: the player stays marked after a normal end", [(A, "        ExecutionFinished = false;\n        ExecutesAlone = false;\n        SetState(ActorState.Active);", "        ExecutionFinished = false;\n        SetState(ActorState.Active);")]),
("R4: the player stays marked after an interruption", [(A, "        ExecutionFinished = false;\n        ExecutesAlone = false;\n        MoveIntent", "        ExecutionFinished = false;\n        MoveIntent")]),
("R4: an unknown level goes unnoticed", [(X, "ground.Struggle.SinglePress.Where(l => !", "ground.Struggle.SinglePress.Where(l => l.Length == 0 && !")]),
]


def run(at, command):
    return subprocess.run(command, shell=True, cwd=at, capture_output=True, text=True).stdout


def tests(at, only):
    out = run(at, "dotnet test tests/TopDown.Tests -c Release --no-build" + (f" --filter FullyQualifiedName~{only}" if only else "") + " 2>&1")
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
        for only in ("Action04E3b", "Action04", None):
            fails, summary = tests(at, only)
            if fails: break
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
