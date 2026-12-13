using System.Diagnostics;
using System.Globalization;
using System.Numerics;
using System.Text;
using TopDown.Content;
using TopDown.Core.Definitions;
using TopDown.Core.Ground;
using TopDown.Core.World;

namespace TopDown.Tests.Probes;

/// <summary>
/// ACTION-03 measurement probes (mengpo1/pain#27, review folder docs/review/action-03). They do nothing in a normal
/// test run: set PAIN_PROBE_OUT to a directory (and PAIN_PROBE_TAG to a label) to run them, for instance
/// <c>PAIN_PROBE_OUT=/tmp/probe PAIN_PROBE_TAG=action03 dotnet test tests/TopDown.Tests -c Release --filter Action03Probes</c>.
/// Each writes a text file named after the probe and the tag. They play the prototype pack (tools/Prototypes/action03)
/// with its trial values and its presets; fixed seeds, so two runs give the same files (except the step cost).
/// </summary>
public class Action03Probes
{
    private const float Dt = 1f / 120f;
    private const int Seeds = 40;

    private static string? Out => Environment.GetEnvironmentVariable("PAIN_PROBE_OUT") is { Length: > 0 } o ? o : null;
    private static string Tag => Environment.GetEnvironmentVariable("PAIN_PROBE_TAG") is { Length: > 0 } t ? t : "run";

    private static void Save(string name, string text)
    {
        Directory.CreateDirectory(Out!);
        File.WriteAllText(Path.Combine(Out!, $"{name}_{Tag}.txt"), text);
    }

    private static string I(FormattableString s) => s.ToString(CultureInfo.InvariantCulture);

    private static ContentDatabase Pack(string? preset = null, Action<GroundSettings>? configure = null)
    {
        ContentDatabase pack = Action03PackTests.Pack();
        if (preset is not null) pack.Definitions.Ground = pack.Ground!.Preset(preset) ?? throw new ArgumentException(preset);
        if (configure is not null) configure(pack.Definitions.Ground!);
        return pack;
    }

    /// <summary>The attacker scene with one enemy of the given kind next to the player, nothing else.</summary>
    private static GameWorld Pair(ContentDatabase pack, string enemy, string? enemyWeapon, string? playerWeapon, int seed, float gap = 0.7f)
    {
        LevelDefinition level = BodyWidthTests.Copy(pack.Levels["a03_agresseur"]);
        level.Weapons.Clear();
        level.Player.Position = new Vector2(8f, 5f);
        level.Player.WeaponId = playerWeapon ?? LevelBuilder.NoWeapon;
        LevelActor other = level.Actors[0];
        other.Definition = enemy;
        other.Position = new Vector2(8f + gap, 5f);
        other.WeaponId = enemy == "dog" ? null : enemyWeapon ?? LevelBuilder.NoWeapon;
        other.Behavior = AiBehavior.Dormant;
        return GameWorld.Create(level, pack.Definitions, seed);
    }

    private sealed record Result(StruggleOutcome? Outcome, float Seconds, int AttackerPresses, int DefenderPresses, float Endurance, bool DefenderAlive);

    /// <summary>
    /// One struggle to its end. The player presses <paramref name="playerRate"/> times per second, evenly spaced; the
    /// other side is the pack's AI (its rate, reaction and irregularity). Stops at the end of the struggle or after
    /// <paramref name="limit"/> seconds (a lasting tie).
    /// </summary>
    private static Result Fight(ContentDatabase pack, bool playerAttacks, string position, float playerRate, int seed,
        string enemy = "thug", string? attackerWeapon = null, float limit = 30f, float? stepSeconds = null)
    {
        float dt = stepSeconds ?? Dt;
        GameWorld world = Pair(pack, enemy, playerAttacks ? null : attackerWeapon, playerAttacks ? attackerWeapon : null, seed);
        Actor other = world.Actors.First(a => a != world.Player);
        Actor attacker = playerAttacks ? world.Player : other;
        Actor defender = playerAttacks ? other : world.Player;
        world.Ground!.PreferOverride = position;
        world.Combat.ApplyHit(defender, new Hit(0f, "thrown", true, 2f, Vector2.UnitX, 0f, attacker, HitMethod.Thrown));
        if (playerAttacks) world.Step(dt, new PlayerCommands { InteractPressed = true, AimTarget = defender.Position });
        else if (!world.Combat.TryExecute(attacker)) throw new InvalidOperationException("The attacker could not start.");

        Struggle? struggle = null;
        for (int i = 0; i < 240 && struggle is null; i++)
        {
            world.Step(dt, new PlayerCommands { AimTarget = defender.Position });
            struggle = world.Ground.StruggleOf(attacker);
        }

        if (struggle is null) throw new InvalidOperationException($"No struggle ({position}, {enemy}).");
        if (struggle.Position != position) throw new InvalidOperationException($"Position {struggle.Position}, not {position}.");
        float start = world.Time, budget = 1f;
        while (world.Time - start < limit && world.Ground.StruggleOf(attacker) is not null)
        {
            var commands = new PlayerCommands { AimTarget = defender.Position };
            if (playerRate > 0f && budget >= 1f - 1e-4f)
            {
                commands.StrugglePressed = true;
                budget -= 1f;
            }

            world.Step(dt, commands);
            budget += playerRate * dt;
        }

        StruggleOutcome? outcome = world.Events.OfType<StruggleEnded>().LastOrDefault()?.Outcome;
        return new Result(outcome, world.Time - start, struggle.AttackerPresses, struggle.DefenderPresses, world.Player.Ground?.Endurance ?? 1f, defender.IsAlive);
    }

    private static string Row(IEnumerable<Result> results, bool defenderIsPlayer)
    {
        Result[] all = results.ToArray();
        int free = all.Count(r => r.Outcome == StruggleOutcome.DefenderBrokeFree);
        int finished = all.Count(r => r.Outcome == StruggleOutcome.AttackerWon);
        int letGo = all.Count(r => r.Outcome == StruggleOutcome.AttackerLetGo);
        int open = all.Count(r => r.Outcome is null);
        float mean = all.Average(r => r.Seconds), min = all.Min(r => r.Seconds), max = all.Max(r => r.Seconds);
        float endurance = all.Average(r => r.Endurance);
        _ = defenderIsPlayer;
        return I($"free {free * 100 / all.Length,3}%  finished {finished * 100 / all.Length,3}%  let go {letGo * 100 / all.Length,3}%  undecided {open * 100 / all.Length,3}%  seconds mean {mean,5:0.00} min {min,5:0.00} max {max,5:0.00}  player endurance at the end {endurance * 100f,3:0}%");
    }

    private static readonly float[] Rates = [0f, 2f, 3f, 4f, 5f, 6f, 7f, 8f, 10f, 12f, 15f];
    private static readonly string[] Positions = [GroundSettings.Lateral, GroundSettings.LateralHold, GroundSettings.Mounted];

    // ------------------------------------------------------------------ E0: the base rules, measured

    /// <summary>E0. Base rules (no ground.json): how long each existing cause keeps a character down, by itself.</summary>
    [Fact]
    public void P1_base_fall_timelines()
    {
        if (Out is null) return;
        var text = new StringBuilder();
        text.AppendLine("ACTION-03 E0 - base rules (shipped ACTION content, no floor rules): seconds on the floor, then getting up, per cause.");
        text.AppendLine("The victim does nothing: every get-up is automatic.");
        text.AppendLine();
        ContentDatabase action = BodyWidthTests.Load("action");
        (string Name, HitMethod Method, string Type, float Duration)[] causes =
        [
            ("punch (unarmed, 2.2 s)", HitMethod.Melee, "unarmed", action.Definitions.Weapons["unarmed"].KnockdownDuration),
            ("thrown bat (2.5 s)", HitMethod.Thrown, "thrown", action.Definitions.Weapons["bat"].Throw.KnockdownDuration),
            ("thrown pistol (2 s)", HitMethod.Thrown, "thrown", action.Definitions.Weapons["pistol"].Throw.KnockdownDuration),
            ("wooden door (2.6 s)", HitMethod.Door, "door", action.Definitions.Doors["door_wood"].KnockdownDuration),
            ("metal door (3 s)", HitMethod.Door, "door", action.Definitions.Doors["door_metal"].KnockdownDuration),
        ];
        foreach (string victim in new[] { "player", "thug", "guard", "brute", "dog" })
        {
            foreach (var cause in causes)
            {
                GameWorld world = BaseScene(action, victim, out Actor target);
                world.Combat.ApplyHit(target, new Hit(0f, cause.Type, true, cause.Duration, Vector2.UnitX, 0f, null, cause.Method));
                bool floored = target.State == ActorState.KnockedDown;
                (float down, float up) = TimeDown(world, target);
                text.AppendLine(floored
                    ? I($"{victim,-7} {cause.Name,-24} knocked down {down,5:0.000} s, getting up {up - down,5:0.000} s, standing after {up,5:0.000} s")
                    : I($"{victim,-7} {cause.Name,-24} never knocked down (immune): dazed, acting again after {up,5:0.000} s"));
            }
        }

        text.AppendLine();
        text.AppendLine("Timer overwritten by a second fall (thug, first fall: wooden door 2.6 s; second fall at t = 1 s):");
        foreach ((string name, float second) in new[] { ("thrown pistol 2 s", 2f), ("punch 2.2 s", 2.2f), ("metal door 3 s", 3f), ("short 0.5 s (minimum 1.2 s applies)", 0.5f) })
        {
            GameWorld world = BaseScene(action, "thug", out Actor target);
            world.Combat.ApplyHit(target, new Hit(0f, "door", true, 2.6f, Vector2.UnitX, 0f, null, HitMethod.Door));
            for (int i = 0; i < 120; i++) world.Step(Dt, default);
            world.Combat.ApplyHit(target, new Hit(0f, "thrown", true, second, Vector2.UnitX, 0f, null, HitMethod.Thrown));
            (float down, float up) = TimeDown(world, target);
            text.AppendLine(I($"  second fall {name,-36} knocked down until t = {down,5:0.000} s (alone: 2.600 s), standing at t = {up,5:0.000} s"));
        }

        Save("p1_base_falls", text.ToString());
    }

    private static GameWorld BaseScene(ContentDatabase content, string victim, out Actor target)
    {
        LevelDefinition level = BodyWidthTests.Copy(content.Levels["arena"]);
        level.Actors.Clear();
        level.Weapons.Clear();
        level.Triggers.Clear();
        if (victim != "player")
        {
            level.Actors.Add(new LevelActor
            {
                Id = "victim", Definition = victim, Position = level.Player.Position + new Vector2(3f, 0f), Behavior = AiBehavior.Dormant,
                WeaponId = victim == "dog" ? null : LevelBuilder.NoWeapon,
            });
        }

        GameWorld world = GameWorld.Create(level, content.Definitions, seed: 1);
        target = victim == "player" ? world.Player : world.Actors.First(a => a != world.Player);
        return world;
    }

    /// <summary>World time when the character stops being knocked down, and when it is active again.</summary>
    private static (float Down, float Up) TimeDown(GameWorld world, Actor target)
    {
        float down = float.NaN;
        for (int i = 0; i < 120 * 12; i++)
        {
            world.Step(Dt, new PlayerCommands { AimTarget = world.Player.Position + Vector2.UnitX });
            if (float.IsNaN(down) && target.State != ActorState.KnockedDown) down = world.Time;
            if (target.State == ActorState.Active) return (down, world.Time);
        }

        return (down, float.NaN);
    }

    // ------------------------------------------------------------------ getting up by effort

    /// <summary>Seconds from the fall to standing, per press rate, cause and preset (the player, nobody near).</summary>
    [Fact]
    public void P2_get_up_durations()
    {
        if (Out is null) return;
        var text = new StringBuilder();
        text.AppendLine("ACTION-03 - getting up by effort (prototype pack): seconds from the fall to standing again, the player alone.");
        text.AppendLine("Evenly spaced presses from the first step. '-' = still on the floor after 20 s. Shipped ACTION get-up animation: 0.1 s (included).");
        text.AppendLine();
        (string Label, HitMethod Method, string Type, float Duration)[] causes =
        [
            ("thrown object (conscious)", HitMethod.Thrown, "thrown", 2.5f),
            ("wooden door (knocked out 2.6 s)", HitMethod.Door, "door", 2.6f),
            ("metal door (knocked out 3 s)", HitMethod.Door, "door", 3f),
            ("test baton (knocked out 2.5 s)", HitMethod.Melee, "blunt", 2.5f),
        ];
        foreach (string? preset in new[] { null, "pressions-perdues", "trois-pressions", "huit-pressions", "plafond-6", "sans-plafond", "reveil-rapide", "fatigue-forte" })
        {
            ContentDatabase pack = Pack(preset);
            GroundSettings settings = pack.Definitions.Ground!;
            text.AppendLine(I($"preset {preset ?? "(trial values)"}: {settings.GetUp.Presses} presses, at most {settings.Presses.MaxPerSecond}/s (an early press is {settings.Presses.Early.ToString().ToLowerInvariant()}), delay {settings.GetUp.Delay} s"));
            text.Append("  presses per second       ");
            foreach (float rate in Rates) text.Append(I($"{rate,7:0}"));
            text.AppendLine();
            foreach (var cause in causes)
            {
                text.Append(I($"  {cause.Label,-32}"));
                foreach (float rate in Rates)
                {
                    GameWorld world = Pair(pack, "thug", null, null, seed: 1, gap: 6f);
                    world.Combat.ApplyHit(world.Player, new Hit(0f, cause.Type, true, cause.Duration, Vector2.UnitX, 0f, null, cause.Method));
                    float budget = 1f, standing = float.NaN;
                    for (int i = 0; i < 120 * 20; i++)
                    {
                        var commands = new PlayerCommands { AimTarget = world.Player.Position + Vector2.UnitX };
                        if (rate > 0f && budget >= 1f - 1e-4f)
                        {
                            commands.StrugglePressed = true;
                            budget -= 1f;
                        }

                        world.Step(Dt, commands);
                        budget += rate * Dt;
                        if (world.Player.State == ActorState.Active)
                        {
                            standing = world.Time;
                            break;
                        }
                    }

                    text.Append(float.IsNaN(standing) ? "      -" : I($"{standing,7:0.00}"));
                }

                text.AppendLine();
            }

            text.AppendLine();
        }

        text.AppendLine("Base rules for comparison (automatic): thrown bat 2.5 + 0.1 s, wooden door 2.6 + 0.1 s, metal door 3.0 + 0.1 s, whatever the player does.");
        text.AppendLine();
        text.AppendLine("An AI character alone (pack values: 3 presses/s +-15 %, reaction 0.3 s), 40 seeds, thrown object then wooden door:");
        foreach (string? preset in new[] { null, "trois-pressions", "huit-pressions", "ia-lente", "ia-rapide" })
        {
            foreach ((HitMethod method, string type, float duration) in new[] { (HitMethod.Thrown, "thrown", 2.5f), (HitMethod.Door, "door", 2.6f) })
            {
                var times = new List<float>();
                for (int seed = 1; seed <= Seeds; seed++)
                {
                    GameWorld world = Pair(Pack(preset), "thug", null, null, seed, gap: 6f);
                    Actor thug = world.Actors.First(a => a != world.Player);
                    world.Combat.ApplyHit(thug, new Hit(0f, type, true, duration, Vector2.UnitX, 0f, null, method));
                    for (int i = 0; i < 120 * 20 && thug.State != ActorState.Active; i++) world.Step(Dt, new PlayerCommands { AimTarget = world.Player.Position - Vector2.UnitX });
                    times.Add(world.Time);
                }

                text.AppendLine(I($"  {preset ?? "(trial values)",-16} {type,-7} mean {times.Average(),5:0.00} s  min {times.Min(),5:0.00}  max {times.Max(),5:0.00}"));
            }
        }

        Save("p2_get_up", text.ToString());
    }

    // ------------------------------------------------------------------ struggle: durations and outcomes

    /// <summary>The player defends against the pack's AI: outcome and duration per position and press rate.</summary>
    [Fact]
    public void P3_player_defends()
    {
        if (Out is null) return;
        var text = new StringBuilder();
        text.AppendLine(I($"ACTION-03 - the player on the floor against an AI attacker (prototype pack, {Seeds} seeds per line, 30 s limit)."));
        text.AppendLine("The AI presses at its own rate (thug: 3/s +-15 %, reaction 0.3 s); the player at the given rate, evenly spaced.");
        text.AppendLine("free = the player pushed the attacker back; finished = final blow; let go = the spent AI gave up; undecided = still struggling at 30 s.");
        text.AppendLine();
        foreach (string position in Positions)
        {
            // No shipped execution is a hold from the side: the dog's bite is filed there (hypothesis), so the dog attacks.
            string enemy = position == GroundSettings.LateralHold ? "dog" : "thug";
            text.AppendLine(position == GroundSettings.LateralHold
                ? "lateralHold - dog (bite; strength 0.8, 4 presses/s, reaction 0.2 s), trial values"
                : I($"{position} - unarmed thug, trial values"));
            foreach (float rate in Rates)
                text.AppendLine(I($"  player {rate,2:0}/s  ") + Row(Enumerable.Range(1, Seeds).Select(seed => Fight(Pack(), false, position, rate, seed, enemy)), true));
            text.AppendLine();
        }

        text.AppendLine("By attacker and weapon (player at 6 presses/s, then 8/s):");
        (string Label, string Enemy, string? Weapon, string Position)[] attackers =
        [
            ("thug, bare hands, lateral", "thug", null, GroundSettings.Lateral),
            ("thug, bare hands, mounted", "thug", null, GroundSettings.Mounted),
            ("thug, test baton, lateral", "thug", "a03_baton", GroundSettings.Lateral),
            ("thug, pipe, lateral", "thug", "pipe", GroundSettings.Lateral),
            ("thug, bat, lateral", "thug", "bat", GroundSettings.Lateral),
            ("thug, knife, mounted", "thug", "knife", GroundSettings.Mounted),
            ("brute (strength 1.5), lateral", "brute", null, GroundSettings.Lateral),
            ("dog, bite (lateralHold)", "dog", null, GroundSettings.LateralHold),
        ];
        foreach (float rate in new[] { 6f, 8f, 10f })
        {
            foreach (var attacker in attackers)
            {
                string row;
                try
                {
                    row = Row(Enumerable.Range(1, Seeds).Select(seed => Fight(Pack(), false, attacker.Position, rate, seed, attacker.Enemy, attacker.Weapon)), true);
                }
                catch (InvalidOperationException e)
                {
                    row = "not measured: " + e.Message;
                }

                text.AppendLine(I($"  {rate,2:0}/s {attacker.Label,-28} ") + row);
            }

            text.AppendLine();
        }

        text.AppendLine("By preset (unarmed thug; player at 6 presses/s):");
        foreach (string? preset in new[] { null, "ia-lente", "ia-rapide", "sans-fatigue", "fatigue-forte", "plafond-6", "sans-plafond", "pressions-perdues", "positions-egales" })
        {
            foreach (string position in new[] { GroundSettings.Lateral, GroundSettings.Mounted })
                text.AppendLine(I($"  {preset ?? "(trial values)",-17} {position,-8} ") + Row(Enumerable.Range(1, Seeds).Select(seed => Fight(Pack(preset), false, position, 6f, seed)), true));
        }

        text.AppendLine();
        text.AppendLine("Faster than the limit of 10 presses/s (mounted, unarmed thug): an early press waits (trial values) or is lost (preset pressions-perdues):");
        foreach (string? preset in new[] { null, "pressions-perdues" })
        {
            foreach (float rate in new[] { 8f, 10f, 11f, 12f, 13f, 15f, 20f })
                text.AppendLine(I($"  {preset ?? "(trial values)",-17} player {rate,2:0}/s  ") + Row(Enumerable.Range(1, Seeds).Select(seed => Fight(Pack(preset), false, GroundSettings.Mounted, rate, seed)), true));
        }

        Save("p3_player_defends", text.ToString());
    }

    /// <summary>The player attacks a conscious AI on the floor: outcome and duration per position and press rate.</summary>
    [Fact]
    public void P4_player_attacks()
    {
        if (Out is null) return;
        var text = new StringBuilder();
        text.AppendLine(I($"ACTION-03 - the player finishing off a conscious AI (prototype pack, {Seeds} seeds per line, 30 s limit)."));
        text.AppendLine("The AI defends at its own rate (thug: 3/s +-15 %, reaction 0.3 s); the player presses at the given rate, evenly spaced.");
        text.AppendLine("finished = final blow by the player; free = the AI pushed the player back; undecided = still struggling at 30 s.");
        text.AppendLine();
        // Each weapon with the positions its shipped execution animations give (fists: stomp or head bash; pipe: smash; knife: stab).
        foreach ((string label, string? weapon, string position) in new (string, string?, string)[]
        {
            ("bare hands (stomp)", null, GroundSettings.Lateral), ("bare hands (head bash)", null, GroundSettings.Mounted),
            ("test baton", "a03_baton", GroundSettings.Lateral), ("pipe", "pipe", GroundSettings.Lateral), ("knife", "knife", GroundSettings.Mounted),
        })
        {
            text.AppendLine(I($"{position} - {label}"));
            foreach (float rate in Rates)
                text.AppendLine(I($"  player {rate,2:0}/s  ") + Row(Enumerable.Range(1, Seeds).Select(seed => Fight(Pack(), true, position, rate, seed, "thug", weapon)), false));
            text.AppendLine();
        }

        Save("p4_player_attacks", text.ToString());
    }

    /// <summary>
    /// Symmetry: the same two characters, the same rates, once with the player attacking and once defending. With equal
    /// coefficients (preset positions-egales, no irregularity, no reaction) the gauge moves by the same amounts either way.
    /// </summary>
    [Fact]
    public void P5_symmetry_and_order()
    {
        if (Out is null) return;
        var text = new StringBuilder();
        text.AppendLine("ACTION-03 - symmetry and update order (preset positions-egales, AI without irregularity nor reaction, no fatigue).");
        text.AppendLine("Both sides press at the same rate, the player by key, the other one through the AI scheduler.");
        text.AppendLine();
        foreach (float rate in new[] { 3f, 5f, 8f, 10f })
        {
            foreach (bool playerAttacks in new[] { true, false })
            {
                ContentDatabase pack = Pack("positions-egales", s =>
                {
                    s.Ai.Jitter = 0f;
                    s.Ai.LetGoBelowEndurance = 0f;
                    s.Fatigue.PerPress = 0f;
                    s.Actors["default"].PressRate = rate;
                    s.Actors["default"].Reaction = 0f;
                    s.WeaponForce["unarmed"] = 1f;
                });
                Result result = Fight(pack, playerAttacks, GroundSettings.Lateral, rate, seed: 1, limit: 20f);
                text.AppendLine(I($"  {rate,2:0}/s each, player {(playerAttacks ? "attacks" : "defends")}: outcome {result.Outcome?.ToString() ?? "undecided after 20 s"}, attacker presses {result.AttackerPresses}, defender presses {result.DefenderPresses}"));
            }
        }

        text.AppendLine();
        text.AppendLine("Two AIs with the trial values, each position, 40 seeds (the attacker is the first or the second actor of the level):");
        foreach (string position in new[] { GroundSettings.Lateral, GroundSettings.Mounted })
        {
            foreach (bool attackerFirst in new[] { true, false })
            {
                int free = 0, finished = 0, letGo = 0, open = 0;
                var seconds = new List<float>();
                for (int seed = 1; seed <= Seeds; seed++)
                {
                    (StruggleOutcome? outcome, float time) = AiDuel(Pack(), position, attackerFirst, seed);
                    seconds.Add(time);
                    if (outcome == StruggleOutcome.DefenderBrokeFree) free++;
                    else if (outcome == StruggleOutcome.AttackerWon) finished++;
                    else if (outcome == StruggleOutcome.AttackerLetGo) letGo++;
                    else open++;
                }

                text.AppendLine(I($"  {position,-12} attacker updated {(attackerFirst ? "first " : "second")}: free {free * 100 / Seeds,3}%  finished {finished * 100 / Seeds,3}%  let go {letGo * 100 / Seeds,3}%  undecided {open * 100 / Seeds,3}%  mean {seconds.Average(),5:0.00} s"));
            }
        }

        Save("p5_symmetry", text.ToString());
    }

    /// <summary>Two identical thugs of opposite camps (the second one is a copy filed under another faction), the player far away.</summary>
    private static (StruggleOutcome? Outcome, float Seconds) AiDuel(ContentDatabase pack, string position, bool attackerFirst, int seed)
    {
        var actors = (Dictionary<string, ActorDefinition>)pack.Definitions.Actors;
        ActorDefinition rival = System.Text.Json.JsonSerializer.Deserialize<ActorDefinition>(
            System.Text.Json.JsonSerializer.Serialize(actors["thug"], TopDown.Content.Json.ContentJson.Options), TopDown.Content.Json.ContentJson.Options)!;
        rival.Id = "rival";
        rival.Faction = "rival";
        actors["rival"] = rival;
        LevelDefinition level = BodyWidthTests.Copy(pack.Levels["a03_agresseur"]);
        level.Weapons.Clear();
        level.Player.Position = new Vector2(2f, 2f);
        LevelActor first = level.Actors[0];
        first.Behavior = AiBehavior.Dormant;
        first.Position = new Vector2(11f, 7f);
        level.Actors.Add(new LevelActor { Id = "second", Definition = "rival", Position = new Vector2(11.7f, 7f), Behavior = AiBehavior.Dormant, WeaponId = LevelBuilder.NoWeapon });
        GameWorld world = GameWorld.Create(level, pack.Definitions, seed);
        Actor a = world.Actors.Where(x => x != world.Player).ElementAt(0), b = world.Actors.Where(x => x != world.Player).ElementAt(1);
        Actor attacker = attackerFirst ? a : b, defender = attackerFirst ? b : a;
        world.Ground!.PreferOverride = position;
        world.Combat.ApplyHit(defender, new Hit(0f, "thrown", true, 2f, Vector2.UnitX, 0f, attacker, HitMethod.Thrown));
        if (!world.Combat.TryExecute(attacker)) throw new InvalidOperationException("The attacker could not start.");
        float start = float.NaN;
        for (int i = 0; i < 120 * 40; i++)
        {
            world.Step(Dt, new PlayerCommands { AimTarget = world.Player.Position + Vector2.UnitX });
            if (world.Ground.StruggleOf(attacker) is { } current && current.Position != position) throw new InvalidOperationException($"Position {current.Position}, not {position}.");
            bool struggling = world.Ground.StruggleOf(attacker) is not null;
            if (float.IsNaN(start) && struggling) start = world.Time;
            if (!float.IsNaN(start) && !struggling) break;
        }

        return (world.Events.OfType<StruggleEnded>().LastOrDefault()?.Outcome, float.IsNaN(start) ? 0f : world.Time - start);
    }

    /// <summary>The same fights at 30, 60, 120 and 240 simulation steps per second: the cadence does not follow the frame rate.</summary>
    [Fact]
    public void P6_step_rate_independence()
    {
        if (Out is null) return;
        var text = new StringBuilder();
        text.AppendLine("ACTION-03 - the same struggle at several simulation step rates (the game steps at 120/s; a slow machine never changes that,");
        text.AppendLine("this only shows that nothing in the rules counts steps). Mounted, unarmed thug attacking, player defending.");
        text.AppendLine();
        foreach (float rate in new[] { 4f, 6f, 8f, 20f })
        {
            foreach (int stepsPerSecond in new[] { 30, 60, 120, 240 })
            {
                Result[] results = Enumerable.Range(1, Seeds).Select(seed => Fight(Pack(), false, GroundSettings.Mounted, rate, seed, stepSeconds: 1f / stepsPerSecond)).ToArray();
                text.AppendLine(I($"  player {rate,2:0}/s at {stepsPerSecond,3} steps/s: ") + Row(results, true) + I($"  counted presses of the player, mean {results.Average(r => r.DefenderPresses),5:0.0}"));
            }

            text.AppendLine();
        }

        Save("p6_step_rate", text.ToString());
    }

    /// <summary>Cost of the rules: time of a simulation step without them, with them idle, and with everybody on the floor pressing.</summary>
    [Fact]
    public void P7_step_cost()
    {
        if (Out is null) return;
        var text = new StringBuilder();
        text.AppendLine("ACTION-03 - cost of a simulation step (microseconds; median of 7 runs of 20000 steps; bench scene: the player and 6 characters).");
        text.AppendLine("Indicative: depends on the machine. The budget of a step at 120/s is 8333 microseconds.");
        text.AppendLine();
        (string Label, bool Rules, bool Floored)[] cases =
        [
            ("base rules, everybody standing", false, false),
            ("floor rules, everybody standing", true, false),
            ("floor rules, the 7 characters on the floor pressing for ever", true, true),
        ];
        foreach (var scenario in cases)
        {
            var runs = new List<double>();
            for (int run = 0; run < 7; run++)
            {
                ContentDatabase pack = Pack(null, s => s.GetUp.Presses = 1e9f);
                if (!scenario.Rules) pack.Definitions.Ground = null;
                GameWorld world = GameWorld.Create(pack.Levels["a03_banc"], pack.Definitions, seed: 1);
                if (scenario.Floored)
                {
                    foreach (Actor actor in world.Actors)
                        world.Combat.ApplyHit(actor, new Hit(0f, "thrown", true, 2f, Vector2.UnitX, 0f, null, HitMethod.Thrown));
                }

                for (int i = 0; i < 2000; i++) world.Step(Dt, new PlayerCommands { AimTarget = world.Player.Position + Vector2.UnitX });
                world.ClearEvents();
                var watch = Stopwatch.StartNew();
                for (int i = 0; i < 20000; i++)
                {
                    world.Step(Dt, new PlayerCommands { AimTarget = world.Player.Position + Vector2.UnitX, StrugglePressed = i % 12 == 0 });
                    if (i % 120 == 0) world.ClearEvents();
                }

                runs.Add(watch.Elapsed.TotalMilliseconds * 1000.0 / 20000.0);
                if (scenario.Floored && world.Actors.Any(a => a.State != ActorState.KnockedDown)) throw new InvalidOperationException("Somebody got up.");
            }

            runs.Sort();
            text.AppendLine(I($"  {scenario.Label,-62} {runs[3],7:0.00} microseconds per step (min {runs[0]:0.00}, max {runs[6]:0.00})"));
        }

        Save("p7_step_cost", text.ToString());
    }

    /// <summary>The real scenes with a player who stands still and only presses on the floor: what happens, in order.</summary>
    [Fact]
    public void P8_scene_logs()
    {
        if (Out is null) return;
        var text = new StringBuilder();
        text.AppendLine("ACTION-03 - the attacker, group and dog scenes, the player standing still and pressing only on the floor (30 s, seed 1).");
        text.AppendLine();
        foreach (string scene in new[] { "a03_agresseur", "a03_groupe", "a03_chien" })
        {
            foreach (float rate in new[] { 0f, 4f, 6f, 8f, 10f })
            {
                ContentDatabase pack = Pack();
                GameWorld world = GameWorld.Create(pack.Levels[scene], pack.Definitions, seed: 1);
                text.AppendLine(I($"{scene}, player {rate:0} presses/s"));
                float budget = 1f;
                int seen = 0, attackerPresses = 0, defenderPresses = 0;
                for (int i = 0; i < 120 * 30 && world.Player.IsAlive; i++)
                {
                    var commands = new PlayerCommands { AimTarget = world.Player.Position + Vector2.UnitX };
                    bool floor = world.Player.State is ActorState.KnockedDown or ActorState.BeingExecuted;
                    if (floor && rate > 0f && budget >= 1f - 1e-4f)
                    {
                        commands.StrugglePressed = true;
                        budget -= 1f;
                    }

                    world.Step(Dt, commands);
                    budget = MathF.Min(1f, budget + rate * Dt);
                    for (; seen < world.Events.Count; seen++)
                    {
                        if (world.Events[seen] is StruggleStarted) attackerPresses = defenderPresses = 0;
                        if (world.Events[seen] is StruggleExchange exchange)
                        {
                            if (exchange.AttackerPressed) attackerPresses++;
                            if (exchange.DefenderPressed) defenderPresses++;
                        }

                        string? line = world.Events[seen] switch
                        {
                            ActorFloored e => I($"{Name(world, e.Actor)} on the floor, cause {e.Cause}, {(e.KnockedOut ? I($"knocked out {e.Seconds:0.00} s") : "conscious")}"),
                            ActorCameTo e => $"{Name(world, e.Actor)} comes to",
                            ActorRose e => $"{Name(world, e.Actor)} gets up",
                            StruggleStarted e => I($"struggle: {Name(world, e.Attacker)} on {Name(world, e.Defender)}, {e.Position}, gauge {e.Gauge:0.00}"),
                            StruggleEnded e => I($"struggle ends: {e.Outcome}, gauge {e.Gauge:0.00} (presses counted: attacker {attackerPresses}, defender {defenderPresses}; player endurance {world.Player.Ground?.Endurance ?? 1f:0.00})"),
                            ActorKilled e => $"{Name(world, e.Victim)} dies ({e.Method}, {e.DamageType})",
                            _ => null,
                        };
                        if (line is not null) text.AppendLine(I($"  {world.Time,6:0.00} s  {line}"));
                    }
                }

                text.AppendLine(I($"  -> at {world.Time:0.00} s: player {(world.Player.IsAlive ? world.Player.State.ToString() : "dead")}"));
                text.AppendLine();
            }
        }

        Save("p8_scene_logs", text.ToString());
    }

    private static string Name(GameWorld world, Actor actor) => actor == world.Player ? "player" : $"{actor.Definition.Id}#{actor.Id}";
}
