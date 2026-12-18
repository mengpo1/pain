using System.Globalization;
using System.Numerics;
using System.Text;
using System.Text.Json;
using TopDown.Content;
using TopDown.Content.Json;
using TopDown.Core.Definitions;
using TopDown.Core.Ground;
using TopDown.Core.Presentation.Impacts;
using TopDown.Core.World;

namespace TopDown.Tests.Probes;

/// <summary>
/// ACTION-03/E4 measurement probes (mengpo1/pain#43, review folder docs/review/action-03-e4). Inert in a normal test run:
/// set PAIN_PROBE_OUT to a directory to run them, for instance
/// <c>PAIN_PROBE_OUT=/tmp/probe4 PAIN_PROBE_TAG=e4 dotnet test tests/TopDown.Tests -c Release --filter Action03E4Probes</c>.
/// They play the E4 pack (over action03, e1, e2 and e3) under its three presets: "e3" (0.10 each, the comparator), "e4-125"
/// and "e4-15". Every other value is the pack's. Same seeds for the three variants, so a line differs from the next by the
/// steps alone. Times are simulation seconds (steps of 1/120 s); the report converts them to real time (§ 5).
/// </summary>
public class Action03E4Probes
{
    private const float Dt = 1f / 120f;
    private const int Seeds = 40;
    private static readonly string[] Variants = ["e3", "e4-125", "e4-15"];
    private static readonly float[] Rates = [2f, 3f, 4f, 6f, 8f, 10f];

    private static string? Out => Environment.GetEnvironmentVariable("PAIN_PROBE_OUT") is { Length: > 0 } o ? o : null;
    private static string Tag => Environment.GetEnvironmentVariable("PAIN_PROBE_TAG") is { Length: > 0 } t ? t : "run";

    private static void Save(string name, string text)
    {
        Directory.CreateDirectory(Out!);
        File.WriteAllText(Path.Combine(Out!, $"{name}_{Tag}.txt"), text);
    }

    private static string I(FormattableString s) => s.ToString(CultureInfo.InvariantCulture);

    private static readonly Lazy<ContentDatabase> E4 = new(() => Action03E3Support.Load("action03", "action03e1", "action03e2", "action03e3", "action03e4"));

    /// <summary>A fresh copy of the E4 rules under a variant, with an optional change on top.</summary>
    private static ContentDatabase Pack(string variant, Action<GroundSettings>? configure = null)
    {
        ContentDatabase pack = E4.Value;
        pack.Definitions.Ground = Clone(pack.Ground!.Preset(variant) ?? throw new ArgumentException(variant));
        configure?.Invoke(pack.Definitions.Ground!);
        return pack;
    }

    /// <summary>A copy (the catalog's settings are shared: a change must not leak to the next line).</summary>
    private static GroundSettings Clone(GroundSettings settings) =>
        JsonSerializer.Deserialize<GroundSettings>(JsonSerializer.Serialize(settings, ContentJson.Options), ContentJson.Options)!;

    /// <summary>The AI on the floor does not press (a passive opponent): only the player moves the gauge.</summary>
    private static void Passive(GroundSettings s)
    {
        foreach (string id in new[] { "default", "thug", "brute", "a03e1_rival" })
        {
            s.Actors.TryGetValue(id, out ActorGroundSettings? values);
            values ??= new ActorGroundSettings();
            values.PressRate = 0f;
            s.Actors[id] = values;
        }
    }

    private sealed record Result(StruggleOutcome? Outcome, float Seconds, int PlayerPresses, int OtherPresses, string Counters, float SecondSeconds, StruggleOutcome? SecondOutcome);

    /// <summary>
    /// One struggle between the player and one or two enemies (lateral or astride), on the a03e1_lateral floor. The player
    /// presses at <paramref name="playerRate"/> (evenly spaced; the cap of 10/s applies as in game); the AI follows the pack.
    /// <paramref name="reversal"/>: when the player wins astride and rolls the attacker over, the new struggle (the player
    /// attacks) is played on at the same rate and measured too.
    /// </summary>
    private static Result Fight(ContentDatabase pack, int attackers, string position, float playerRate, int seed, string enemy = "thug",
        string weapon = "none", bool playerAttacks = false, string? configuration = null, float limit = 30f, bool reversal = false, string playerWeapon = "none")
    {
        LevelDefinition level = BodyWidthTests.Copy(pack.Levels["a03e1_lateral"]);
        level.Weapons.Clear();
        level.Actors.Clear();
        level.Player.Position = new Vector2(8f, 5f);
        level.Player.WeaponId = playerWeapon;
        for (int i = 0; i < attackers; i++)
        {
            level.Actors.Add(new LevelActor
            {
                Id = $"a{i}", Definition = enemy, Behavior = AiBehavior.Dormant, WeaponId = weapon,
                Position = new Vector2(8f, 5f) + (i == 0 ? new Vector2(0.7f, -0.3f) : new Vector2(0.2f, 0.95f)),
            });
        }

        GameWorld world = GameWorld.Create(level, pack.Definitions, seed);
        GroundSystem ground = world.Ground!;
        ground.PreferOverride = position;
        ground.PreferDuoOverride = configuration;
        if (reversal) ground.ReversalOverride = ReversalSettings.Contextual;
        Actor first = world.Actors[1];
        Actor defender = playerAttacks ? first : world.Player;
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
        float budget = 1f;
        void Play(Func<bool> going)
        {
            while (going())
            {
                var c = new PlayerCommands { AimTarget = first.Position };
                if (playerRate > 0f && budget >= 1f - 1e-4f) { c.StrugglePressed = true; budget -= 1f; }
                world.Step(Dt, c);
                budget += playerRate * Dt;
            }
        }

        int Presses(Actor a) => a.Ground?.Counted ?? 0;
        int OthersPresses() => world.Actors.Where(a => !a.IsPlayer).Sum(Presses);
        float start = world.Time;
        int player0 = Presses(world.Player), others0 = OthersPresses();
        Play(() => world.Time - start < limit && ground.StruggleOf(defender) is not null);
        float end = world.Time;
        StruggleOutcome? outcome = world.Events.OfType<StruggleEnded>().LastOrDefault()?.Outcome;
        string counters = string.Join("+", world.Events.OfType<CounterAttack>().Select(c => c.Kind));
        int player1 = Presses(world.Player), others1 = OthersPresses();

        float second = float.NaN;
        StruggleOutcome? secondOutcome = null;
        if (reversal && outcome == StruggleOutcome.DefenderReversed)
        {
            // The rolled attacker is now under the player: the new struggle begins after the roll.
            Struggle? next = null;
            for (int i = 0; i < 240 && next is null; i++)
            {
                var c = new PlayerCommands { AimTarget = first.Position };
                world.Step(Dt, c);
                budget += playerRate * Dt;
                next = ground.StruggleOf(first);
            }

            if (next is not null)
            {
                int before = world.Events.OfType<StruggleEnded>().Count();
                float from = world.Time;
                Play(() => world.Time - from < limit && ground.StruggleOf(first) is not null);
                second = world.Time - from;
                secondOutcome = world.Events.OfType<StruggleEnded>().Skip(before).LastOrDefault()?.Outcome;
            }
        }

        return new Result(outcome, end - start, player1 - player0, others1 - others0, counters, second, secondOutcome);
    }

    private static IReadOnlyList<Result> Many(Func<int, Result> run) => Enumerable.Range(1, Seeds).Select(run).ToList();

    private static double Sd(IEnumerable<double> values)
    {
        var list = values.ToList();
        if (list.Count < 2) return 0;
        double mean = list.Average();
        return Math.Sqrt(list.Sum(v => (v - mean) * (v - mean)) / (list.Count - 1));
    }

    /// <summary>Outcome rates, then length (mean ± sd, min–max) and counted presses (player / opponents, means).</summary>
    private static string Row(IReadOnlyList<Result> all)
    {
        int free = all.Count(r => r.Outcome == StruggleOutcome.DefenderBrokeFree);
        int finished = all.Count(r => r.Outcome == StruggleOutcome.AttackerWon);
        int open = all.Count(r => r.Outcome is null);
        int reversed = all.Count(r => r.Outcome == StruggleOutcome.DefenderReversed);
        int other = all.Count - free - finished - open - reversed;
        var s = all.Select(r => (double)r.Seconds).ToList();
        return I($"free {free * 100 / all.Count,3}%  finished {finished * 100 / all.Count,3}%  undecided {open * 100 / all.Count,3}%{(reversed > 0 ? I($"  rolled over {reversed * 100 / all.Count}%") : "")}{(other > 0 ? I($"  other {other * 100 / all.Count}%") : "")}  ")
            + I($"time {s.Average(),5:0.00} ± {Sd(s),4:0.00} s ({s.Min(),5:0.00}-{s.Max(),5:0.00})  presses player {all.Average(r => r.PlayerPresses),4:0.0} / AI {all.Average(r => r.OtherPresses),4:0.0}");
    }

    private static string Header(string title, StringBuilder text)
    {
        text.AppendLine(title);
        text.AppendLine(I($"{Seeds} seeds per line, the same for the three variants. Struggles stopped after 30 s of simulation (undecided)."));
        text.AppendLine("'presses' = presses the rules ACCEPTED (counted), means per struggle: the player's, the AI's (all enemies).");
        text.AppendLine();
        return "";
    }

    // ------------------------------------------------------------------ E4-1 the player defends

    private static readonly (string Name, string Enemy, string Weapon, string Position)[] DefenceCases =
    [
        ("unarmed thug, lateral (start 0.30)", "thug", "none", GroundSettings.Lateral),
        ("unarmed thug, astride (start 0.50)", "thug", "none", GroundSettings.Mounted),
        ("thug with a bat (force 2.5), lateral", "thug", "bat", GroundSettings.Lateral),
        ("thug with a knife (force 3), astride", "thug", "knife", GroundSettings.Mounted),
        ("brute (strength and resistance 1.25), lateral", "brute", "none", GroundSettings.Lateral),
    ];

    [Fact]
    public void E4_1_the_player_defends_against_one_attacker()
    {
        if (Out is null) return;
        var text = new StringBuilder();
        Header("ACTION-03/E4 - the player on the floor against one AI attacker: active (the pack's 2/s, irregular by 15 %) or passive (0/s).", text);
        foreach (var c in DefenceCases)
        {
            foreach (bool passive in new[] { false, true })
            {
                text.AppendLine(I($"{c.Name}, attacker {(passive ? "PASSIVE" : "active 2/s")}"));
                foreach (float rate in Rates)
                    foreach (string variant in Variants)
                        text.AppendLine(I($"  {variant,-7} player {rate,4:0}/s  {Row(Many(seed => Fight(Pack(variant, passive ? Passive : null), 1, c.Position, rate, seed, c.Enemy, c.Weapon)))}"));
                text.AppendLine();
            }
        }

        Save("e4_1_joueur_defend", text.ToString());
    }

    // ------------------------------------------------------------------ E4-2 the player attacks

    [Fact]
    public void E4_2_the_player_attacks_one_AI()
    {
        if (Out is null) return;
        var text = new StringBuilder();
        Header("ACTION-03/E4 - the player finishes off a thug on the floor, conscious: defender active (2/s) or passive. 'finished' = the player won.", text);
        foreach ((string name, string position, string weapon) in new[]
                 {
                     ("lateral, unarmed (start 0.30)", GroundSettings.Lateral, "none"),
                     ("astride, unarmed (start 0.50)", GroundSettings.Mounted, "none"),
                     ("lateral, the player holds a bat (force 2.5)", GroundSettings.Lateral, "bat"),
                     ("astride, the player holds a knife (force 3)", GroundSettings.Mounted, "knife"),
                 })
        {
            foreach (bool passive in new[] { false, true })
            {
                text.AppendLine(I($"{name}, defender {(passive ? "PASSIVE" : "active 2/s")}"));
                foreach (float rate in Rates)
                    foreach (string variant in Variants)
                        text.AppendLine(I($"  {variant,-7} player {rate,4:0}/s  {Row(Many(seed => Fight(Pack(variant, passive ? Passive : null), 1, position, rate, seed, playerAttacks: true, playerWeapon: weapon)))}"));
                text.AppendLine();
            }
        }

        Save("e4_2_joueur_attaque", text.ToString());
    }

    // ------------------------------------------------------------------ E4-3 pairs

    [Fact]
    public void E4_3_pairs_against_the_player()
    {
        if (Out is null) return;
        var text = new StringBuilder();
        Header("ACTION-03/E4 - two unarmed thugs (2/s each, irregular) against the player (start 0.60); then the same pair passive.", text);
        foreach ((string configuration, string position) in new[] { (DuoSettings.LateralPair, GroundSettings.Lateral), (DuoSettings.HoldAndStrike, GroundSettings.Mounted) })
        {
            foreach (bool passive in new[] { false, true })
            {
                text.AppendLine(I($"{configuration} (first attacker {position}), pair {(passive ? "PASSIVE" : "active 2/s each")}"));
                foreach (float rate in Rates)
                    foreach (string variant in Variants)
                    {
                        var all = Many(seed => Fight(Pack(variant, passive ? Passive : null), 2, position, rate, seed, configuration: configuration));
                        string counters = string.Join(", ", all.Where(r => r.Counters.Length > 0).GroupBy(r => r.Counters).Select(g => $"{g.Key} x{g.Count()}"));
                        text.AppendLine(I($"  {variant,-7} player {rate,4:0}/s  {Row(all)}   {counters}"));
                    }

                text.AppendLine();
            }
        }

        Save("e4_3_duos", text.ToString());
    }

    // ------------------------------------------------------------------ E4-4 after a reversal

    [Fact]
    public void E4_4_after_a_reversal()
    {
        if (Out is null) return;
        var text = new StringBuilder();
        Header("ACTION-03/E4 - astride, reversal on (contextual): the player wins against a thug at 2/s, rolls it over, then finishes it\n"
            + "off pressing on at the same rate (the thug defends at 2/s from the astride start). First: the player's defence; then: the new struggle.", text);
        foreach (float rate in Rates)
            foreach (string variant in Variants)
            {
                var all = Many(seed => Fight(Pack(variant), 1, GroundSettings.Mounted, rate, seed, reversal: true));
                var rolled = all.Where(r => !float.IsNaN(r.SecondSeconds)).ToList();
                string after = rolled.Count == 0 ? "no reversal"
                    : I($"after the roll ({rolled.Count}/{Seeds}): finished {rolled.Count(r => r.SecondOutcome == StruggleOutcome.AttackerWon) * 100 / rolled.Count,3}%  ")
                      + I($"free {rolled.Count(r => r.SecondOutcome == StruggleOutcome.DefenderBrokeFree) * 100 / rolled.Count,3}%  time {rolled.Average(r => r.SecondSeconds),5:0.00} ± {Sd(rolled.Select(r => (double)r.SecondSeconds)),4:0.00} s (min {rolled.Min(r => r.SecondSeconds),5:0.00})");
                text.AppendLine(I($"  {variant,-7} player {rate,4:0}/s  defence: {Row(all)}"));
                text.AppendLine(I($"                         {after}"));
            }

        Save("e4_4_retournement", text.ToString());
    }

    // ------------------------------------------------------------------ E4-5 the fastest ends

    [Fact]
    public void E4_5_nothing_becomes_near_instant()
    {
        if (Out is null) return;
        var text = new StringBuilder();
        text.AppendLine("ACTION-03/E4 - the fastest possible ends: one side at the cap (10/s), the other passive, one seed (the AI irregularity");
        text.AppendLine("plays no part). Seconds of simulation from the first counted step of the struggle to its end, and counted presses.");
        text.AppendLine();
        (string Name, Func<string, Result> Run)[] cases =
        [
            ("player frees itself, lateral, thug passive", v => Fight(Pack(v, Passive), 1, GroundSettings.Lateral, 10f, 1)),
            ("player frees itself, astride, thug passive", v => Fight(Pack(v, Passive), 1, GroundSettings.Mounted, 10f, 1)),
            ("player frees itself, pair passive (lateralPair)", v => Fight(Pack(v, Passive), 2, GroundSettings.Lateral, 10f, 1, configuration: DuoSettings.LateralPair)),
            ("player finishes, lateral, unarmed, thug passive", v => Fight(Pack(v, Passive), 1, GroundSettings.Lateral, 10f, 1, playerAttacks: true)),
            ("player finishes, astride, knife, thug passive", v => Fight(Pack(v, Passive), 1, GroundSettings.Mounted, 10f, 1, playerAttacks: true, playerWeapon: "knife")),
            ("thug finishes the passive player, lateral, unarmed (2/s)", v => Fight(Pack(v), 1, GroundSettings.Lateral, 0f, 1)),
            ("thug finishes the passive player, astride, knife (2/s)", v => Fight(Pack(v), 1, GroundSettings.Mounted, 0f, 1, weapon: "knife")),
            ("thug at the cap (10/s) finishes the passive player, astride, knife", v => Fight(Pack(v, s => s.Actors["default"] = new ActorGroundSettings { PressRate = 10f }), 1, GroundSettings.Mounted, 0f, 1, weapon: "knife")),
            ("pair finishes the passive player (holdAndStrike, 2/s each)", v => Fight(Pack(v), 2, GroundSettings.Mounted, 0f, 1, configuration: DuoSettings.HoldAndStrike)),
        ];
        foreach ((string name, Func<string, Result> run) in cases)
        {
            text.AppendLine(name);
            foreach (string variant in Variants)
            {
                Result r = run(variant);
                text.AppendLine(I($"  {variant,-7} {r.Outcome} in {r.Seconds,5:0.00} s, presses player {r.PlayerPresses} / AI {r.OtherPresses}"));
            }
        }

        Save("e4_5_extremes", text.ToString());
    }

    // ------------------------------------------------------------------ E4-6 ties and symmetry

    [Fact]
    public void E4_6_ties_and_symmetry()
    {
        if (Out is null) return;
        var text = new StringBuilder();
        text.AppendLine("ACTION-03/E4 - (a) equal cadence: the player defends at the AI's 2/s (lateral, unarmed), 120 s at most; the steps");
        text.AppendLine("do not decide a lasting tie, the head start and fatigue do. (b) Symmetry player / AI: regular AI (no irregularity),");
        text.AppendLine("the player defending at r against the AI at 2/s, then the rival (an AI of another side) defending at r the same way.");
        text.AppendLine();
        foreach (string variant in Variants)
            text.AppendLine(I($"  (a) {variant,-7} both at 2/s: {Row(Many(seed => Fight(Pack(variant), 1, GroundSettings.Lateral, 2f, seed, limit: 120f)))}"));
        text.AppendLine();
        Action<GroundSettings> regular = s => s.Ai.Jitter = 0f;
        foreach (string variant in Variants)
            foreach (float rate in new[] { 3f, 5f, 8f })
            {
                Result player = Fight(Pack(variant, regular), 1, GroundSettings.Lateral, rate, 1);
                Result rival = Rival(Pack(variant, s => { regular(s); s.Actors["a03e1_rival"] = new ActorGroundSettings { PressRate = rate, Reaction = 0f }; }));
                text.AppendLine(I($"  (b) {variant,-7} defender at {rate}/s: player {player.Outcome} in {player.Seconds:0.000} s; rival (AI) {rival.Outcome} in {rival.Seconds:0.000} s"));
            }

        Save("e4_6_egalites_symetrie", text.ToString());
    }

    /// <summary>The rival (an AI of another side) on the floor at the player's place, attacked by a thug at 2/s.</summary>
    private static Result Rival(ContentDatabase pack)
    {
        LevelDefinition level = BodyWidthTests.Copy(pack.Levels["a03e1_lateral"]);
        level.Weapons.Clear();
        level.Actors.Clear();
        level.Player.Position = new Vector2(2f, 2f);
        level.Player.WeaponId = LevelBuilder.NoWeapon;
        level.Actors.Add(new LevelActor { Id = "a0", Definition = "thug", Behavior = AiBehavior.Dormant, WeaponId = "none", Position = new Vector2(8.7f, 4.7f) });
        level.Actors.Add(new LevelActor { Id = "rival", Definition = "a03e1_rival", Position = new Vector2(8f, 5f), Behavior = AiBehavior.Dormant, WeaponId = LevelBuilder.NoWeapon });
        GameWorld world = GameWorld.Create(level, pack.Definitions, 1);
        world.Ground!.PreferOverride = GroundSettings.Lateral;
        Actor rival = world.Actors[^1];
        world.Combat.ApplyHit(rival, new Hit(0f, "thrown", true, 2f, Vector2.UnitX, 0f, null, HitMethod.Thrown));
        rival.Velocity = Vector2.Zero;
        if (!world.Combat.TryExecute(world.Actors[1])) throw new InvalidOperationException("The thug could not start.");
        for (int i = 0; i < 240 && world.Ground.StruggleOf(rival) is null; i++) world.Step(Dt, new PlayerCommands());
        float start = world.Time;
        while (world.Time - start < 30f && world.Ground.StruggleOf(rival) is not null) world.Step(Dt, new PlayerCommands());
        return new Result(world.Events.OfType<StruggleEnded>().LastOrDefault()?.Outcome, world.Time - start, 0, 0, "", float.NaN, null);
    }

    // ------------------------------------------------------------------ E4-7 the red, E3 against E4

    [Fact]
    public void E4_7_the_red_at_several_gauges()
    {
        if (Out is null) return;
        var text = new StringBuilder();
        text.AppendLine("ACTION-03/E4 - the stress picture, E3 charter against E4 charter, the player pinned (lateral, one thug; and against a pair),");
        text.AppendLine("the gauge held at each value for 3 s (settled). Edge opacity at the read time / once the beat pulse is over, spread of the edges");
        text.AppendLine("(share of the clear middle taken), veil opacity, danger. The E3 numbers must not move with the E4 pack's absence.");
        text.AppendLine();
        ContentDatabase e3 = Action03E3Support.Pack3(), e4 = E4.Value;
        foreach (bool pair in new[] { false, true })
        {
            text.AppendLine(pair ? "against a pair" : "against one attacker");
            foreach (float gauge in new[] { 0.05f, 0.2f, 0.3f, 0.45f, 0.6f, 0.75f, 0.9f, 0.98f })
            {
                string row = I($"  gauge {gauge,4:0.00}");
                foreach ((string name, ContentDatabase pack) in new[] { ("E3", e3), ("E4", e4) })
                {
                    (StressMeter meter, float now) = Held(pack, gauge, pair);
                    float low = meter.Vignette(Between(meter, now)), high = meter.Vignette(now);
                    row += I($"   {name}: level {meter.Level:0.00} edges {low:0.00}/{high:0.00} spread {meter.Spread():0.00} veil {meter.Veil():0.00} danger {meter.Danger:0.00}");
                }

                text.AppendLine(row);
            }
        }

        text.AppendLine();
        text.AppendLine("Decay (E4): danger and veil, seconds after the gauge drops from 0.95 to 0.1 (winning the struggle back):");
        {
            StressMeter meter = new(e4.Impacts!.Stress);
            GameWorld world = Pinned(e4, false, out Struggle struggle);
            SetGauge(struggle, 0.95f);
            for (int i = 0; i < 360; i++) { world.Step(Dt, new PlayerCommands()); SetGauge(struggle, 0.95f); meter.Update(world, Dt); }
            string row = "";
            for (int i = 1; i <= 240; i++)
            {
                world.Step(Dt, new PlayerCommands());
                SetGauge(struggle, 0.1f);
                meter.Update(world, Dt);
                if (i % 30 == 0) row += I($"  {i * Dt:0.00} s: {meter.Danger:0.00}/{meter.Veil():0.00}");
            }

            text.AppendLine(row);
        }

        Save("e4_7_rouge", text.ToString());
    }

    // Edges between beats: 0.35 s after the last beat (the pulse is over); the meter is read-only, so a later time is enough.
    private static float Between(StressMeter meter, float now) => now + 0.36f;

    private static GameWorld Pinned(ContentDatabase pack, bool pair, out Struggle struggle)
    {
        ContentDatabase rules = pack;
        LevelDefinition level = BodyWidthTests.Copy(rules.Levels["a03e1_lateral"]);
        level.Weapons.Clear();
        level.Actors.Clear();
        level.Player.Position = new Vector2(8f, 5f);
        level.Player.WeaponId = LevelBuilder.NoWeapon;
        for (int i = 0; i < (pair ? 2 : 1); i++)
            level.Actors.Add(new LevelActor { Id = $"a{i}", Definition = "thug", Behavior = AiBehavior.Dormant, WeaponId = "none", Position = new Vector2(8f, 5f) + (i == 0 ? new Vector2(0.7f, -0.3f) : new Vector2(0.2f, 0.95f)) });
        // The attackers do not press: the gauge stays where the probe puts it.
        rules.Definitions.Ground = Clone(rules.Ground!.Settings);
        Passive(rules.Definitions.Ground);
        GameWorld world = GameWorld.Create(level, rules.Definitions, 1);
        world.Ground!.PreferOverride = GroundSettings.Lateral;
        world.Ground.PreferDuoOverride = pair ? DuoSettings.LateralPair : null;
        world.Combat.ApplyHit(world.Player, new Hit(0f, "thrown", true, 2f, Vector2.UnitX, 0f, null, HitMethod.Thrown));
        world.Player.Velocity = Vector2.Zero;
        world.Combat.TryExecute(world.Actors[1]);
        if (pair) world.Combat.TryExecute(world.Actors[2]);
        Struggle? found = null;
        for (int i = 0; i < 240 && found is null; i++) { world.Step(Dt, new PlayerCommands()); found = world.Ground.StruggleOf(world.Player); }
        struggle = found ?? throw new InvalidOperationException("No struggle.");
        return world;
    }

    private static void SetGauge(Struggle struggle, float gauge) => struggle.Gauge = gauge;

    private static (StressMeter, float) Held(ContentDatabase pack, float gauge, bool pair)
    {
        var meter = new StressMeter(pack.Impacts!.Stress);
        GameWorld world = Pinned(pack, pair, out Struggle struggle);
        for (int i = 0; i < 360 && world.Ground!.StruggleOf(world.Player) is not null; i++)
        {
            SetGauge(struggle, gauge);
            world.Step(Dt, new PlayerCommands());
            SetGauge(struggle, gauge);
            meter.Update(world, Dt);
        }

        return (meter, world.Time);
    }
    // ------------------------------------------------------------------ E4-8 the whole sound of a floor fight

    [Fact]
    public void E4_8_the_sound_budget_heart_and_E2_cues_included()
    {
        if (Out is null) return;
        var text = new StringBuilder();
        text.AppendLine("ACTION-03/E4 - every sound of the floor rules, as the screen plays them: the charter's (its own cap: 6 per 0.25 s),");
        text.AppendLine("the heartbeat (outside that cap) and the E2 feedback cues of ground.json (outside it too, one per cue every 0.6 s),");
        text.AppendLine("or the E1 sound they replace. Not counted: weapons, footsteps, pain of the shipped game. 12 s of each E2 scene, the");
        text.AppendLine("player pressing at the rate under an attacker, seed 7919. 'most' = most sounds started in any 0.25 s window; 'loud' =");
        text.AppendLine("largest sum of their volumes (before the player's volume settings) in such a window; heart = its share of the starts.");
        text.AppendLine();
        foreach (string scene in new[] { "a03e2_duo", "a03e2_coup_bas", "a03e2_retournement", "a03e2_armes" })
        {
            text.AppendLine(scene);
            foreach (float rate in new[] { 0f, 4f, 8f })
                foreach ((string name, ContentDatabase pack) in new[] { ("E3", Action03E3Support.Pack3()), ("E4", E4.Value) })
                {
                    pack.Definitions.Ground = pack.Ground!.Settings;
                    var starts = Sounds(pack, scene, rate);
                    int most = 0;
                    float loud = 0f;
                    foreach ((float t, _, _) in starts)
                    {
                        var window = starts.Where(x => x.Time >= t && x.Time < t + 0.25f).ToList();
                        most = Math.Max(most, window.Count);
                        loud = MathF.Max(loud, window.Sum(x => x.Volume));
                    }

                    int heart = starts.Count(x => x.Kind == "heart"), cues = starts.Count(x => x.Kind == "e2");
                    text.AppendLine(I($"  {name} player {rate,2:0}/s  {starts.Count,3} sounds ({starts.Count / 12f:0.0}/s; heart {heart}, E2 cues {cues}, charter {starts.Count - heart - cues})  most {most} per 0.25 s  loud {loud:0.00}"));
                }
        }

        Save("e4_8_budget_audio", text.ToString());
    }

    private static List<(float Time, float Volume, string Kind)> Sounds(ContentDatabase pack, string scene, float rate)
    {
        GameWorld world = GameWorld.Create(pack.Levels[scene], pack.Definitions, seed: 7919);
        var show = new Action03E3Support.Show(world, pack.Impacts);
        var stress = new StressMeter(pack.Impacts!.Stress);
        var cues = new TopDown.Core.Presentation.CuePicker();
        world.Combat.ApplyHit(world.Player, new Hit(0f, "thrown", true, 2f, -Vector2.UnitX, 120f, null, HitMethod.Thrown));
        foreach (Actor enemy in world.Actors.Where(a => a.Brain is not null && a.Faction == "enemy")) enemy.Brain!.AlertTo(world.Player);
        var starts = new List<(float, float, string)>();
        float press = 1f;
        int seen = 0;
        for (int i = 0; i < 120 * 12; i++)
        {
            var commands = new PlayerCommands { AimTarget = world.Player.Position + Vector2.UnitX };
            if (rate > 0f && world.Player.State == ActorState.BeingExecuted && (press += rate * Dt) >= 1f) { press -= 1f; commands.StrugglePressed = true; }
            int before = show.Cues.Count;
            show.Step(commands);
            foreach ((float t, FxCue cue) in show.Cues.Skip(before).Where(c => c.Cue.Kind == FxKind.Sound)) starts.Add((t, cue.Amount, "charter"));
            foreach (GameEvent e in world.Events.Skip(seen))
            {
                (string cue, bool recover) = e switch
                {
                    CounterAttack c => ($"counter.{c.Kind}", false),
                    CounterRecovered r => ($"counter.{r.Kind}", true),
                    _ => ("", false),
                };
                if (cue.Length == 0) continue;
                if (world.Ground!.Settings.Feedback.TryGetValue(cue, out FeedbackCueSettings? settings) && (recover ? settings.Recover.Count : settings.Impact.Count + settings.Voice.Count) > 0)
                    foreach (string _ in cues.Pick(cue, settings, recover, world.Time)) starts.Add((world.Time, settings.Volume, "e2"));
                else if (!recover && !show.Director.Covers(cue)) starts.Add((world.Time, 1f, "e2"));
            }

            seen = world.Events.Count;
            stress.Update(world, Dt);
            if (stress.Beat && stress.Settings.Heartbeat.Count > 0) starts.Add((world.Time, stress.Settings.Volume * (0.6f + 0.4f * stress.Level), "heart"));
        }

        return starts;
    }
}
