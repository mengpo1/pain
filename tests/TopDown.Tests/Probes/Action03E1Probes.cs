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
/// ACTION-03/E1 measurement probes (mengpo1/pain#31, review folder docs/review/action-03-e1). Inert in a normal test run:
/// set PAIN_PROBE_OUT to a directory to run them, for instance
/// <c>PAIN_PROBE_OUT=/tmp/probe PAIN_PROBE_TAG=e1 dotnet test tests/TopDown.Tests -c Release --filter Action03E1Probes</c>.
/// They play the E1 pack (tools/Prototypes/action03e1 over action03) with its trial values, and its preset "e0" as the
/// comparator; the pack's AI (its rate, reaction, irregularity); fixed seeds, so two runs give the same files (except the step cost).
/// </summary>
public class Action03E1Probes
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

    /// <summary>The E1 pack, under its own values ("e1") or a preset ("e0"…), with an optional change on top.</summary>
    private static ContentDatabase Pack(string rules, Action<GroundSettings>? configure = null)
    {
        ContentDatabase pack = Action03E1PackTests.Pack();
        pack.Definitions.Ground = rules == "e1" ? pack.Ground!.Settings : pack.Ground!.Preset(rules) ?? throw new ArgumentException(rules);
        configure?.Invoke(pack.Definitions.Ground!);
        return pack;
    }

    private static readonly float[] Rates = [0f, 2f, 3f, 4f, 5f, 6f, 8f, 10f];

    private sealed record Result(StruggleOutcome? Outcome, float Seconds, bool DefenderAlive, float ControlBack, float AttackersBack, string Counters);

    /// <summary>
    /// The player (or the rival, an AI of another side) on the floor, conscious; one or two enemies of <paramref name="enemy"/>
    /// next to it, the first engages, the second joins. The player presses at <paramref name="playerRate"/> (evenly
    /// spaced); every AI follows the pack. After the struggle: time until the defender is up and acting (pressing on at
    /// the same rate), and until the first attacker acts again.
    /// </summary>
    private static Result Fight(ContentDatabase pack, int attackers, string position, float playerRate, int seed, string enemy = "thug",
        string weapon = "none", bool playerDefends = true, bool playerAttacks = false, string? configuration = null, float limit = 30f)
    {
        LevelDefinition level = BodyWidthTests.Copy(pack.Levels["a03e1_lateral"]);
        level.Weapons.Clear();
        level.Actors.Clear();
        level.Player.Position = playerDefends || playerAttacks ? new Vector2(8f, 5f) : new Vector2(2f, 2f);
        level.Player.WeaponId = LevelBuilder.NoWeapon;
        for (int i = 0; i < attackers; i++)
        {
            level.Actors.Add(new LevelActor
            {
                Id = $"a{i}", Definition = enemy, Behavior = AiBehavior.Dormant, WeaponId = enemy == "dog" ? null : weapon,
                Position = new Vector2(8f, 5f) + (i == 0 ? new Vector2(0.7f, -0.3f) : new Vector2(0.2f, 0.95f)),
            });
        }

        if (!playerDefends && !playerAttacks)
            level.Actors.Add(new LevelActor { Id = "rival", Definition = "a03e1_rival", Position = new Vector2(8f, 5f), Behavior = AiBehavior.Dormant, WeaponId = LevelBuilder.NoWeapon });
        GameWorld world = GameWorld.Create(level, pack.Definitions, seed);
        GroundSystem ground = world.Ground!;
        ground.PreferOverride = position;
        ground.PreferDuoOverride = configuration;
        Actor first = world.Actors[1];
        Actor defender = playerAttacks ? first : playerDefends ? world.Player : world.Actors[^1];
        world.Combat.ApplyHit(defender, new Hit(0f, "thrown", true, 2f, Vector2.UnitX, 0f, null, HitMethod.Thrown));
        defender.Velocity = Vector2.Zero;
        if (playerAttacks) world.Step(Dt, new PlayerCommands { InteractPressed = true, AimTarget = defender.Position });
        else if (!world.Combat.TryExecute(first)) throw new InvalidOperationException("The first attacker could not start.");
        if (attackers == 2 && !world.Combat.TryExecute(world.Actors[2])) throw new InvalidOperationException("The second could not join.");

        Struggle? struggle = null;
        for (int i = 0; i < 240 && struggle is null; i++)
        {
            world.Step(Dt, new PlayerCommands { AimTarget = defender.Position });
            struggle = ground.StruggleOf(defender);
        }

        if (struggle is null) throw new InvalidOperationException("No struggle.");
        float start = world.Time, budget = 1f;
        bool Press(ref PlayerCommands c)
        {
            if (playerRate <= 0f || budget < 1f - 1e-4f) return false;
            c.StrugglePressed = true;
            budget -= 1f;
            return true;
        }

        while (world.Time - start < limit && ground.StruggleOf(defender) is not null)
        {
            var commands = new PlayerCommands { AimTarget = defender.Position };
            Press(ref commands);
            world.Step(Dt, commands);
            budget += playerRate * Dt;
        }

        float end = world.Time;
        StruggleOutcome? outcome = world.Events.OfType<StruggleEnded>().LastOrDefault()?.Outcome;
        string counters = string.Join("+", world.Events.OfType<CounterAttack>().Select(c => c.Kind));
        float control = float.NaN, back = float.NaN;
        if (outcome == StruggleOutcome.DefenderBrokeFree)
        {
            // The defender presses on at its rate (the player) or by its AI; the attackers recover by themselves.
            for (int i = 0; i < 120 * 8 && (float.IsNaN(control) || float.IsNaN(back)); i++)
            {
                var commands = new PlayerCommands { AimTarget = defender.Position };
                if (defender.IsPlayer) Press(ref commands);
                world.Step(Dt, commands);
                budget += playerRate * Dt;
                if (float.IsNaN(control) && defender.State == ActorState.Active) control = world.Time - end;
                if (float.IsNaN(back) && first.CanAct) back = world.Time - end;
            }
        }

        return new Result(outcome, end - start, defender.IsAlive, control, back, counters);
    }

    // Mean over the attackers that act again within 8 s; those that do not (a leg wound) are counted apart.
    private static string Back(IReadOnlyList<Result> won)
    {
        var back = won.Where(r => !float.IsNaN(r.AttackersBack)).ToList();
        string mean = back.Count == 0 ? "  -  " : I($"{back.Average(r => r.AttackersBack),5:0.00}");
        int legs = won.Count(r => r.Counters.Contains(CounterSettings.LegName));
        return I($"{mean} s [{won.Count - back.Count} not back in 8 s, {legs} leg wounds]");
    }

    private static string Row(IReadOnlyList<Result> all)
    {
        int free = all.Count(r => r.Outcome == StruggleOutcome.DefenderBrokeFree);
        int finished = all.Count(r => r.Outcome == StruggleOutcome.AttackerWon);
        int letGo = all.Count(r => r.Outcome == StruggleOutcome.AttackerLetGo);
        int open = all.Count(r => r.Outcome is null);
        var won = all.Where(r => r.Outcome == StruggleOutcome.DefenderBrokeFree).ToList();
        string seconds = I($"{all.Average(r => r.Seconds),5:0.00} s (min {all.Min(r => r.Seconds),5:0.00}, max {all.Max(r => r.Seconds),5:0.00})");
        return I($"free {free * 100 / all.Count,3}%  finished {finished * 100 / all.Count,3}%  let go {letGo * 100 / all.Count,3}%  undecided {open * 100 / all.Count,3}%  length {seconds}");
    }

    private static IReadOnlyList<Result> Many(Func<int, Result> run) => Enumerable.Range(1, Seeds).Select(run).ToList();

    // ------------------------------------------------------------------ E1-1 getting up

    [Fact]
    public void E1_1_getting_up_E0_against_E1()
    {
        if (Out is null) return;
        var text = new StringBuilder();
        text.AppendLine("ACTION-03/E1 - getting up, E0 (preset e0) against E1. Seconds from the fall (or from the win) until the player is up");
        text.AppendLine("and acting, pressing at a steady rate. Knock-out durations are the same in both (door 2.6 s).");
        text.AppendLine();
        foreach ((string name, HitMethod method, string type, float seconds) in new[] { ("thrown object (conscious)", HitMethod.Thrown, "thrown", 2f), ("wooden door (2.6 s out)", HitMethod.Door, "door", 2.6f) })
        {
            text.AppendLine(name);
            foreach (float rate in Rates.Where(r => r > 0f))
            {
                string row = I($"  {rate,4:0}/s");
                foreach (string rules in new[] { "e0", "e1" })
                {
                    ContentDatabase pack = Pack(rules);
                    LevelDefinition level = BodyWidthTests.Copy(pack.Levels["a03e1_lateral"]);
                    level.Actors.Clear();
                    GameWorld world = GameWorld.Create(level, pack.Definitions, 1);
                    world.Combat.ApplyHit(world.Player, new Hit(0f, type, true, seconds, Vector2.UnitX, 0f, null, method));
                    float budget = 1f, t = float.NaN;
                    for (int i = 0; i < 120 * 12 && float.IsNaN(t); i++)
                    {
                        var c = new PlayerCommands();
                        if (budget >= 1f - 1e-4f) { c.StrugglePressed = true; budget -= 1f; }
                        world.Step(Dt, c);
                        budget += rate * Dt;
                        if (world.Player.State == ActorState.Active) t = world.Time;
                    }

                    row += I($"   {rules}: {t,5:0.00} s");
                }

                text.AppendLine(row);
            }
        }

        text.AppendLine();
        text.AppendLine("After a won struggle (lateral, one unarmed thug, the player pressing at the rate): seconds from the win until");
        text.AppendLine("the player acts; and until the attacker acts again (E0: push and stagger; E1: counter-attack).");
        foreach (float rate in new[] { 4f, 6f, 8f, 10f })
        {
            string row = I($"  {rate,4:0}/s");
            foreach (string rules in new[] { "e0", "e1" })
            {
                var won = Many(seed => Fight(Pack(rules), 1, GroundSettings.Lateral, rate, seed)).Where(r => r.Outcome == StruggleOutcome.DefenderBrokeFree).ToList();
                row += won.Count == 0 ? I($"   {rules}: never won")
                    : I($"   {rules}: player {won.Average(r => r.ControlBack),5:0.00} s, attacker {Back(won)} ({won.Count}/{Seeds} won)");
            }

            text.AppendLine(row);
        }

        Save("e1_1_relevement", text.ToString());
    }

    // ------------------------------------------------------------------ E1-2 the player defends against one attacker

    [Fact]
    public void E1_2_the_player_defends_against_one_attacker()
    {
        if (Out is null) return;
        var text = new StringBuilder();
        text.AppendLine(I($"ACTION-03/E1 - the player on the floor against one AI attacker that presses at the pack's rate (E0 3/s, E1 2/s,"));
        text.AppendLine(I($"irregular by 15 %). {Seeds} seeds per line. Struggle stopped after 30 s (undecided)."));
        text.AppendLine();
        (string Name, string Enemy, string Weapon, string Position, Action<GroundSettings>? Change)[] cases =
        [
            ("unarmed thug, lateral (stomp)", "thug", "none", GroundSettings.Lateral, null),
            ("unarmed thug, held from the side (stomp filed as lateralHold)", "thug", "none", GroundSettings.LateralHold,
                s => s.AnimationPositions["stomp"] = GroundSettings.LateralHold),
            ("unarmed thug, astride (head bash)", "thug", "none", GroundSettings.Mounted, null),
            ("thug with a bat, lateral", "thug", "bat", GroundSettings.Lateral, null),
            ("thug with a knife, astride (stab)", "thug", "knife", GroundSettings.Mounted, null),
            ("brute, lateral (stomp)", "brute", "none", GroundSettings.Lateral, null),
        ];
        foreach (var c in cases)
        {
            text.AppendLine(c.Name);
            foreach (string rules in new[] { "e0", "e1" })
            {
                foreach (float rate in Rates)
                {
                    string position = c.Position == GroundSettings.LateralHold ? GroundSettings.Lateral : c.Position;
                    var all = Many(seed => Fight(Pack(rules, c.Change), 1, position, rate, seed, c.Enemy, c.Weapon));
                    text.AppendLine(I($"  {rules} player {rate,4:0}/s  {Row(all)}"));
                }
            }

            text.AppendLine();
        }

        Save("e1_2_joueur_defend", text.ToString());
    }

    // ------------------------------------------------------------------ E1-3 the player attacks one AI defender

    [Fact]
    public void E1_3_the_player_attacks_one_AI()
    {
        if (Out is null) return;
        var text = new StringBuilder();
        text.AppendLine(I($"ACTION-03/E1 - the player finishes off an unarmed thug on the floor, conscious, which defends at the pack's rate."));
        text.AppendLine(I($"{Seeds} seeds per line. 'free' = the AI broke free; 'finished' = the player won."));
        text.AppendLine();
        foreach (string position in new[] { GroundSettings.Lateral, GroundSettings.Mounted })
        {
            text.AppendLine(position);
            foreach (string rules in new[] { "e0", "e1" })
            {
                foreach (float rate in Rates)
                    text.AppendLine(I($"  {rules} player {rate,4:0}/s  {Row(Many(seed => Fight(Pack(rules), 1, position, rate, seed, playerAttacks: true, playerDefends: false)))}"));
            }
        }

        Save("e1_3_joueur_attaque", text.ToString());
    }

    // ------------------------------------------------------------------ E1-4 pairs

    [Fact]
    public void E1_4_pairs_against_the_player_and_against_an_AI()
    {
        if (Out is null) return;
        var text = new StringBuilder();
        text.AppendLine(I($"ACTION-03/E1 - two unarmed thugs (2 presses/s each, irregular) against the player pressing at a steady rate,"));
        text.AppendLine(I($"and against the rival (an AI of another side, 2 presses/s). {Seeds} seeds per line. E0 has no pairs: the 'e0' line"));
        text.AppendLine("is one thug alone, for comparison. Counter-attacks: what the defender's win did to the two (first+second).");
        text.AppendLine();
        foreach ((string configuration, string position) in new[] { (DuoSettings.LateralPair, GroundSettings.Lateral), (DuoSettings.HoldAndStrike, GroundSettings.Mounted), (DuoSettings.DoubleHold, GroundSettings.Lateral) })
        {
            text.AppendLine(I($"{configuration} (first attacker {position})"));
            foreach (float rate in Rates)
            {
                var pair = Many(seed => Fight(Pack("e1"), 2, position, rate, seed, configuration: configuration));
                var alone = Many(seed => Fight(Pack("e0"), 1, position, rate, seed));
                string counters = string.Join(", ", pair.Where(r => r.Counters.Length > 0).GroupBy(r => r.Counters).Select(g => $"{g.Key} x{g.Count()}"));
                text.AppendLine(I($"  player {rate,4:0}/s  e1 pair  {Row(pair)}   {counters}"));
                text.AppendLine(I($"                e0 alone {Row(alone)}"));
            }

            var rival = Many(seed => Fight(Pack("e1"), 2, position, 0f, seed, playerDefends: false, configuration: configuration));
            text.AppendLine(I($"  rival (AI) 2/s     e1 pair  {Row(rival)}"));
            text.AppendLine();
        }

        Save("e1_4_duos", text.ToString());
    }

    // ------------------------------------------------------------------ E1-5 symmetry and the collective bonus

    [Fact]
    public void E1_5_symmetry_and_the_collective_bonus()
    {
        if (Out is null) return;
        var text = new StringBuilder();
        text.AppendLine("ACTION-03/E1 - symmetry, no hidden advantage, and the pair's formula. Regular AI (no irregularity), fatigue as");
        text.AppendLine("in the pack. Same rates on both sides of the comparison: the same length must come out.");
        text.AppendLine();
        Action<GroundSettings> regular = s => s.Ai.Jitter = 0f;
        foreach (float rate in new[] { 3f, 5f, 8f })
        {
            Result player = Fight(Pack("e1", regular), 2, GroundSettings.Lateral, rate, 1);
            Result ai = Fight(Pack("e1", s => { regular(s); s.Actors["a03e1_rival"] = new ActorGroundSettings { PressRate = rate, Reaction = 0f }; }),
                2, GroundSettings.Lateral, 0f, 1, playerDefends: false);
            text.AppendLine(I($"  pair at 2/s each against a defender at {rate}/s: player defends {player.Outcome} in {player.Seconds:0.000} s, rival (AI) defends {ai.Outcome} in {ai.Seconds:0.000} s"));
        }

        text.AppendLine();
        text.AppendLine("A pair at r presses/s each against one attacker at 1.25 r (the same weighted push): the defender at 1.4 r,");
        text.AppendLine("so that the fight lasts and the press grid weighs little; lateral, no fatigue, regular, both from gauge 0.6.");
        Action<GroundSettings> flat = s => { regular(s); s.Fatigue.PerPress = 0f; };
        foreach (float r in new[] { 2f, 3f, 4f })
        {
            Result pair = Fight(Pack("e1", s => { flat(s); s.Actors["default"] = new ActorGroundSettings { PressRate = r, Reaction = 0.3f }; }), 2, GroundSettings.Lateral, 1.4f * r, 1, limit: 120f);
            // One attacker alone from the same gauge as the pair (0.6) at 1.25 r.
            Result alone = Fight(Pack("e1", s =>
            {
                flat(s);
                s.Actors["default"] = new ActorGroundSettings { PressRate = r * 1.25f, Reaction = 0.3f };
                s.Positions[GroundSettings.Lateral].Start = 0.6f;
            }), 1, GroundSettings.Lateral, 1.4f * r, 1, limit: 120f);
            text.AppendLine(I($"  r = {r}: pair {pair.Outcome} in {pair.Seconds:0.000} s; one at {r * 1.25f} {alone.Outcome} in {alone.Seconds:0.000} s"));
        }

        Save("e1_5_symetrie", text.ToString());
    }

    // ------------------------------------------------------------------ E1-6 control back, counter by counter

    [Fact]
    public void E1_6_control_back_after_a_win()
    {
        if (Out is null) return;
        var text = new StringBuilder();
        text.AppendLine("ACTION-03/E1 - after the defender's win: seconds until the player acts (pressing on at 6/s), until the countered");
        text.AppendLine("attacker acts again. One unarmed thug (or two). No invulnerability anywhere: these are windows, not shields.");
        text.AppendLine();
        foreach ((string name, string position, int attackers, string? configuration, Action<GroundSettings>? change) in new (string, string, int, string?, Action<GroundSettings>?)[]
                 {
                     ("lateral: kneel", GroundSettings.Lateral, 1, null, s => s.Counters.Leg.Chance = 0f),
                     ("lateral: leg (chance forced to 1)", GroundSettings.Lateral, 1, null, s => s.Counters.Leg.Chance = 1f),
                     ("astride: projection", GroundSettings.Mounted, 1, null, null),
                     ("pair lateralPair: kneel + second", GroundSettings.Lateral, 2, DuoSettings.LateralPair, s => s.Counters.Leg.Chance = 0f),
                     ("pair holdAndStrike: projection + second", GroundSettings.Mounted, 2, DuoSettings.HoldAndStrike, null),
                     ("E0 push (preset e0)", GroundSettings.Lateral, 1, null, null),
                 })
        {
            string rules = name.StartsWith("E0", StringComparison.Ordinal) ? "e0" : "e1";
            Result r = Fight(Pack(rules, change), attackers, position, 8f, 1, configuration: configuration);
            text.AppendLine(I($"  {name,-44} won in {r.Seconds,5:0.00} s ({r.Counters}); player acts after {r.ControlBack,5:0.00} s; first attacker acts after {r.AttackersBack,5:0.00} s"));
        }

        Save("e1_6_reprise", text.ToString());
    }

    // ------------------------------------------------------------------ E1-7 fatigue and step cost

    [Fact]
    public void E1_7_fatigue_and_step_cost()
    {
        if (Out is null) return;
        var text = new StringBuilder();
        text.AppendLine("ACTION-03/E1 - fatigue E0 against E1: the player defends at the AI's rate (a lasting tie), lateral, unarmed thug, stopped after 120 s.");
        foreach (string rules in new[] { "e0", "e1" })
        {
            float aiRate = rules == "e0" ? 3f : 2f;
            var all = Many(seed => Fight(Pack(rules), 1, GroundSettings.Lateral, aiRate, seed, limit: 120f));
            text.AppendLine(I($"  {rules} both at {aiRate}/s: {Row(all)}"));
        }

        text.AppendLine();
        // Cost of a step in a struggle against a pair (Release build, this machine).
        ContentDatabase pack = Pack("e1");
        var watch = new Stopwatch();
        int steps = 0;
        for (int seed = 1; seed <= 10; seed++)
        {
            LevelDefinition level = BodyWidthTests.Copy(pack.Levels["a03e1_groupe"]);
            GameWorld world = GameWorld.Create(level, pack.Definitions, seed);
            world.Combat.ApplyHit(world.Player, new Hit(0f, "thrown", true, 2f, Vector2.UnitX, 0f, null, HitMethod.Thrown));
            for (int i = 0; i < 120 * 6; i++)
            {
                var c = new PlayerCommands { StrugglePressed = i % 20 == 0 };
                watch.Start();
                world.Step(Dt, c);
                watch.Stop();
                steps++;
            }
        }

        text.AppendLine(I($"Step cost, group scene (4 enemies, pairs, struggles): {watch.Elapsed.TotalMilliseconds * 1000.0 / steps:0.0} µs per step (budget 8333 µs)."));
        Save("e1_7_fatigue_cout", text.ToString());
    }
}
