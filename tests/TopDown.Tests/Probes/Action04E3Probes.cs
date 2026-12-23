using System.Globalization;
using System.Numerics;
using System.Text;
using TopDown.Content;
using TopDown.Core.Ai;
using TopDown.Core.Definitions;
using TopDown.Core.Fairness;
using TopDown.Core.Ground;
using TopDown.Core.Geometry;
using TopDown.Core.World;
using TopDown.Desktop;

namespace TopDown.Tests.Probes;

/// <summary>
/// ACTION-04/E3a measurement probes (mengpo1/pain#59, review folder docs/review/action-04-e3a): the four levels as the pack
/// action04 ships them, on the integration chain, created as the game creates them. Inert in a normal test run: set
/// PAIN_PROBE_OUT to a directory to run them, for instance
/// <c>PAIN_PROBE_OUT=/tmp/probe dotnet test tests/TopDown.Tests -c Release --filter Action04E3Probes</c>.
/// Fixed seeds, the same for the four levels: a column differs from the next by the level alone. Simulation seconds.
/// </summary>
public class Action04E3Probes
{
    private const float Dt = 1f / 120f;
    private const int Seeds = 40;
    private const float Limit = 30f;
    private static readonly string[] Levels = ["easy", "normal", "hard", "extreme"];

    private static string? Out => Environment.GetEnvironmentVariable("PAIN_PROBE_OUT") is { Length: > 0 } o ? o : null;

    private static void Save(string name, StringBuilder text)
    {
        Directory.CreateDirectory(Out!);
        File.WriteAllText(Path.Combine(Out!, name + ".txt"), text.ToString());
    }

    private static string I(FormattableString s) => s.ToString(CultureInfo.InvariantCulture);

    private static readonly Lazy<ContentDatabase> Loaded = new(() => Action04Support.Chain(withAction04: true));
    private static ContentDatabase Pack => Loaded.Value;

    private static GameWorld Create(LevelDefinition scene, string level, int seed, ModifierDefinition? modifier = null) =>
        DifficultySelection.CreateWorld(scene, Pack.Definitions, seed, modifier, Pack.Difficulty!.Level(level));

    private static LevelDefinition Room(string playerWeapon, params (string Definition, Vector2 Offset, string Weapon)[] others)
    {
        LevelDefinition room = BodyWidthTests.Copy(Pack.Levels["a03e1_lateral"]);
        room.Weapons.Clear();
        room.Actors.Clear();
        room.Player.Position = new Vector2(8f, 5f);
        room.Player.WeaponId = playerWeapon;
        foreach ((string definition, Vector2 offset, string weapon) in others)
            room.Actors.Add(new LevelActor { Id = $"a{room.Actors.Count}", Definition = definition, Behavior = AiBehavior.Dormant, WeaponId = weapon, Position = room.Player.Position + offset });
        return room;
    }

    // ------------------------------------------------------------------ the floor (T4, T20)

    /// <summary>End: 'k' killed without a struggle, 'w' the attacker won, 'f' the defender broke free, 'l' the attacker let go, 'u' undecided.</summary>
    private sealed record Fight(char End, float Seconds);

    /// <summary>
    /// The player presses at <paramref name="rate"/> per second, evenly spaced. When it attacks, the target is thrown down
    /// conscious, or knocked out by a door for <paramref name="knockedOut"/> seconds. Timed from the start of the struggle
    /// (from the order when there is none).
    /// </summary>
    private static Fight Play(string level, int seed, float rate, bool playerAttacks, string position, string enemy = "thug", string enemyWeapon = "none",
        string playerWeapon = "none", float knockedOut = 0f, int enemies = 1)
    {
        var others = new List<(string, Vector2, string)> { (enemy, new Vector2(0.7f, -0.3f), enemyWeapon) };
        if (enemies == 2) others.Add((enemy, new Vector2(0.2f, 0.95f), enemyWeapon));
        GameWorld world = Create(Room(playerWeapon, [.. others]), level, seed);
        GroundSystem ground = world.Ground!;
        ground.PreferOverride = position;
        if (enemies == 2) ground.PreferDuoOverride = DuoSettings.LateralPair;
        Actor first = world.Actors[1], defender = playerAttacks ? first : world.Player;
        world.Combat.ApplyHit(defender, knockedOut > 0f
            ? new Hit(0f, "door", true, knockedOut, Vector2.UnitX, 0f, null, HitMethod.Door)
            : new Hit(0f, "thrown", true, 2f, Vector2.UnitX, 0f, null, HitMethod.Thrown));
        defender.Velocity = Vector2.Zero;
        if (playerAttacks) world.Step(Dt, new PlayerCommands { InteractPressed = true, AimTarget = defender.Position });
        else if (!world.Combat.TryExecute(first)) throw new InvalidOperationException($"The {enemy} could not start.");
        if (enemies == 2 && !world.Combat.TryExecute(world.Actors[2])) throw new InvalidOperationException("The second could not join.");
        if (playerAttacks && first.State != ActorState.BeingExecuted) throw new InvalidOperationException($"The {enemy} is not being executed.");

        // As in the measures of the specification: the hand starts pressing with the struggle, not while the attacker gets into
        // position. Without a struggle to come (knocked out, Easy and Normal), a press lands the next blow: from the order.
        float budget = 1f, start = world.Time;
        bool seen = false, contested = knockedOut == 0f || first.Tuning is { ContestsKnockedOut: true };
        while (world.Time - start < Limit)
        {
            var c = new PlayerCommands { AimTarget = first.Position };
            bool pressing = seen || !contested;
            if (pressing && budget >= 1f - 1e-4f) { c.StrugglePressed = true; budget -= 1f; }
            world.Step(Dt, c);
            if (pressing) budget += rate * Dt;
            if (!seen && world.Events.OfType<StruggleStarted>().Any()) { seen = true; start = world.Time; }
            if (world.Events.OfType<StruggleEnded>().LastOrDefault() is { } end && ground.StruggleOf(defender) is null)
                return new Fight(end.Outcome switch { StruggleOutcome.AttackerWon => 'w', StruggleOutcome.DefenderBrokeFree => 'f', _ => 'l' }, world.Time - start);
            if (!defender.IsAlive) return new Fight('k', world.Time - start);
        }

        return new Fight('u', Limit);
    }

    private static string Cell(IReadOnlyList<Fight> all)
    {
        string ends = string.Join("+", all.GroupBy(f => f.End).OrderByDescending(g => g.Count()).Select(g => $"{g.Key}{g.Count() * 100 / all.Count}"));
        double mean = all.Average(f => f.Seconds), sd = Math.Sqrt(all.Sum(f => (f.Seconds - mean) * (f.Seconds - mean)) / (all.Count - 1));
        return I($"{ends} {mean:0.00}±{sd:0.00}");
    }

    private static void Table(StringBuilder text, string title, float[] rates, Func<string, float, int, Fight> run)
    {
        text.AppendLine(title);
        text.AppendLine(I($"  {"rate",-6}{"easy",-26}{"normal",-26}{"hard",-26}{"extreme",-26}"));
        foreach (float rate in rates)
            text.AppendLine(I($"  {rate + "/s",-6}") + string.Concat(Levels.Select(l => $"{Cell([.. Enumerable.Range(1, Seeds).Select(s => run(l, rate, s))]),-26}")));
        text.AppendLine();
    }

    private static readonly float[] Rates = [2f, 3f, 4f, 6f, 8f, 10f];

    private static readonly (string Name, string Position, string Weapon)[] Attacks =
    [
        ("lateral, unarmed", GroundSettings.Lateral, "none"), ("astride, unarmed", GroundSettings.Mounted, "none"),
        ("lateral, bat", GroundSettings.Lateral, "bat"), ("lateral, knife", GroundSettings.Lateral, "knife"), ("astride, knife", GroundSettings.Mounted, "knife"),
    ];

    private const string Legend = "Ends in % of the seeds: k = killed without a struggle, w = the attacker won, f = the defender broke free, l = the attacker let go, u = undecided after 30 s. Then the time, mean ± sd, in s from the start of the struggle (from the order for k).";

    [Fact]
    public void The_player_finishes_an_enemy()
    {
        if (Out is null) return;
        var text = new StringBuilder();
        text.AppendLine(I($"ACTION-04/E3a, T4 and T20: the player finishes an enemy, at each level of the pack (e4-15), {Seeds} seeds per cell.")).AppendLine(Legend).AppendLine();
        foreach ((string name, string position, string weapon) in Attacks)
        {
            Table(text, $"THUG KNOCKED OUT by a wooden door (2.6 s), {name}", Rates, (l, r, s) => Play(l, s, r, true, position, playerWeapon: weapon, knockedOut: 2.6f));
            Table(text, $"THUG CONSCIOUS on the floor, {name}", Rates, (l, r, s) => Play(l, s, r, true, position, playerWeapon: weapon));
        }

        foreach (string enemy in new[] { "guard", "dog" })
            foreach ((string name, string position, string weapon) in Attacks.Take(2).Append(Attacks[4]))
                Table(text, $"{enemy.ToUpperInvariant()} KNOCKED OUT (2.6 s), {name}", [3f, 4f, 6f], (l, r, s) => Play(l, s, r, true, position, enemy, playerWeapon: weapon, knockedOut: 2.6f));
        foreach (float seconds in new[] { 2f, 2.6f, 3f })
            Table(text, I($"THUG KNOCKED OUT for {seconds:0.0} s, lateral, unarmed"), [3f, 4f, 6f], (l, r, s) => Play(l, s, r, true, GroundSettings.Lateral, knockedOut: seconds));
        Save("e3a_1_executions", text);
    }

    [Fact]
    public void The_player_defends()
    {
        if (Out is null) return;
        var text = new StringBuilder();
        text.AppendLine(I($"ACTION-04/E3a, T4: the player defends, at each level of the pack (e4-15), {Seeds} seeds per cell. Extreme WITHOUT the strict pair (E4).")).AppendLine(Legend).AppendLine();
        foreach ((string name, string enemy, string weapon, string position, int count) in new[]
                 {
                     ("a thug, unarmed, lateral", "thug", "none", GroundSettings.Lateral, 1), ("a thug, unarmed, astride", "thug", "none", GroundSettings.Mounted, 1),
                     ("a thug with a bat, lateral", "thug", "bat", GroundSettings.Lateral, 1), ("a thug with a knife, astride", "thug", "knife", GroundSettings.Mounted, 1),
                     ("a guard, unarmed, lateral", "guard", "none", GroundSettings.Lateral, 1), ("a brute, lateral", "brute", "none", GroundSettings.Lateral, 1),
                     ("a pair of unarmed thugs", "thug", "none", GroundSettings.Lateral, 2),
                 })
            Table(text, $"THE PLAYER UNDER {name}", Rates, (l, r, s) => Play(l, s, r, false, position, enemy, weapon, enemies: count));
        Save("e3a_2_defences", text);
    }

    // ------------------------------------------------------------------ T3b, T14: order of the results, getting up

    [Fact]
    public void Order_of_the_results()
    {
        if (Out is null) return;
        var text = new StringBuilder();
        text.AppendLine(I($"ACTION-04/E3a, T3b: measured results by level, {Seeds} seeds. easy / normal / hard / extreme."));
        foreach ((string name, string enemy, string weapon, string position, int count) in new[]
                 {
                     ("a thug, unarmed, lateral", "thug", "none", GroundSettings.Lateral, 1), ("a thug with a knife, astride", "thug", "knife", GroundSettings.Mounted, 1),
                     ("a brute, lateral", "brute", "none", GroundSettings.Lateral, 1), ("a pair of thugs", "thug", "none", GroundSettings.Lateral, 2),
                 })
        {
            string Threshold(string level)
            {
                for (float rate = 1f; rate <= 10f; rate += 0.5f)
                    if (Enumerable.Range(1, Seeds).Count(s => Play(level, s, rate, false, position, enemy, weapon, enemies: count).End is 'f' or 'l') * 10 >= Seeds * 9) return I($"{rate:0.0}/s");
                return ">10/s";
            }

            text.AppendLine($"  lowest rate that frees the player 9 times out of 10, {name}: {string.Join(" / ", Levels.Select(Threshold))}");
        }

        foreach (string enemy in new[] { "thug", "guard", "dog", "brute" })
        {
            string Distance(string level)
            {
                float seen = 0f;
                LevelDefinition hall = Action02Support.Hall(Pack, 60);
                hall.Player.Position = new Vector2(10f, 30f);
                for (int units = 100; units <= 600; units += 5)
                {
                    hall.Actors.Clear();
                    hall.Actors.Add(new LevelActor { Id = "a", Definition = enemy, Behavior = AiBehavior.Dormant, WeaponId = "none", Position = new Vector2(10f + units / 32f, 30f), FacingDegrees = 180f });
                    GameWorld world = Create(hall, level, 1);
                    if (world.Actors[1].Brain!.CanSee(world.Player)) seen = units;
                }

                return I($"{seen:0}");
            }

            text.AppendLine($"  farthest the player is seen, {enemy}, in units (steps of 5): {string.Join(" / ", Levels.Select(Distance))}");
        }

        foreach (string scene in new[] { "a04_perception", "i01_combinee", "a02_hall_crowd", "warehouse", "offices" })
        {
            string Alerted(string level)
            {
                var counts = Enumerable.Range(1, Seeds).Select(seed =>
                {
                    GameWorld world = Create(Pack.Levels[scene], level, seed);
                    world.Player.Health = 1e6f;
                    var told = new HashSet<Actor>();
                    var walker = new Action02PrototypeProbes.Walker(world, Action02PrototypeProbes.Routes.GetValueOrDefault(scene) ?? []);
                    for (int i = 0; i < 120 * 8; i++)
                    {
                        world.Step(Dt, walker.Next());
                        told.UnionWith(world.Actors.Where(a => a.Brain?.State == AiState.Chase));
                        world.ClearEvents();
                    }

                    return (double)told.Count;
                }).ToList();
                double mean = counts.Average();
                return I($"{mean:0.00}±{Math.Sqrt(counts.Sum(c => (c - mean) * (c - mean)) / (counts.Count - 1)):0.00}");
            }

            text.AppendLine($"  enemies that gave chase within 8 s, {scene}: {string.Join(" / ", Levels.Select(Alerted))}");
        }

        text.AppendLine().AppendLine("T14: a thug left alone, from the fall to standing (s, mean and range)");
        foreach ((string name, HitMethod method, float seconds) in new[] { ("conscious fall", HitMethod.Thrown, 2f), ("wooden door", HitMethod.Door, 2.6f) })
        {
            string Up(string level)
            {
                var times = Enumerable.Range(1, Seeds).Select(seed =>
                {
                    GameWorld world = Create(Room("none", ("thug", new Vector2(5f, 0f), "none")), level, seed);
                    Actor thug = world.Actors[1];
                    world.Combat.ApplyHit(thug, new Hit(0f, "door", true, seconds, Vector2.UnitX, 0f, null, method));
                    while (!thug.CanAct && world.Time < 20f) world.Step(Dt, default);
                    return world.Time;
                }).ToList();
                return I($"{times.Average():0.00} ({times.Min():0.00}-{times.Max():0.00})");
            }

            text.AppendLine($"  {name}: {string.Join(" / ", Levels.Select(Up))}");
        }

        Save("e3a_3_ordre", text);
    }

    // ------------------------------------------------------------------ T6: the camera D

    private sealed class Tally
    {
        public int Runs, Deaths, Shots, ShotsOff, FirstShots, FirstOff;
        public readonly List<float> Notice = [];
        public float Wide, Duration;

        public string Row()
        {
            Notice.Sort();
            string notice = Notice.Count == 0 ? "-" : I($"{Notice[0]:0.00}/{Notice[Notice.Count / 2]:0.00}");
            return I($"{Deaths}/{Runs}\t{Shots}\t{ShotsOff}\t{FirstShots}\t{FirstOff}\t{notice}\t{100f * Wide / MathF.Max(Dt, Duration):0.0} %");
        }
    }

    private static void Watch(GameWorld world, (string Name, int Width, int Height) screen, Tally tally, float seconds, Func<PlayerCommands> commands)
    {
        var camera = new Action02E1Probes.CameraModel(screen, integer: false);
        ThreatFraming threats = world.Fairness!.Threats;
        threats.RestHalfSize = camera.RestHalf;
        camera.Snap(world.Player.Position);
        var shown = new Dictionary<Actor, float>();
        var fired = new HashSet<Actor>();
        tally.Runs++;
        for (int i = 0; i < seconds * 120f; i++)
        {
            PlayerCommands c = commands();
            world.Step(Dt, c);
            float scale = threats.Scale;
            camera.Update(world.Player.Position, c.AimTarget, false, world.Fairness.Settings.Threats.KeepThreatsInView ? threats.CentreBounds(camera.Half(scale)) : null);
            foreach (Actor a in world.Actors.Where(a => !a.IsPlayer)) shown[a] = camera.Shows(a.Position, scale) ? shown.GetValueOrDefault(a) + Dt : 0f;
            foreach (ShotFired shot in world.Events.OfType<ShotFired>().Where(s => !s.Shooter.IsPlayer))
            {
                bool off = !camera.Shows(shot.Shooter.Position, scale);
                tally.Shots++;
                if (off) tally.ShotsOff++;
                if (!fired.Add(shot.Shooter)) continue;
                tally.FirstShots++;
                if (off) tally.FirstOff++;
                tally.Notice.Add(off ? 0f : MathF.Max(0f, shown.GetValueOrDefault(shot.Shooter) - Dt));
            }

            world.ClearEvents();
            tally.Duration += Dt;
            if (scale > 1.001f) tally.Wide += Dt;
            if (!world.Player.IsAlive) { tally.Deaths++; break; }
        }
    }

    /// <summary>An armed guard appears at once in the line of sight of the player (screen removed at 0.5 s), as in Action02E1Probes.</summary>
    private static void Entry(string level, ModifierDefinition? modifier, (string, int, int) screen, string weapon, Vector2 direction, float distance, float turned, Tally tally)
    {
        LevelDefinition hall = Action02Support.Hall(Pack, 44);
        hall.Player.Position = new Vector2(21.5f, 21.5f);
        hall.Player.WeaponId = LevelBuilder.NoWeapon;
        hall.Actors.Add(Action02Support.Guard("shooter", hall.Player.Position + direction * distance / 32f, MathF.Atan2(-direction.Y, -direction.X) * 180f / MathF.PI + turned, weapon));
        GameWorld world = Create(hall, level, 3, modifier);
        Vector2 across = new(-direction.Y, direction.X), middle = world.Actors[1].Position - direction * 30f;
        Vector2 size = Vector2.Max(Vector2.Abs(across * 80f + direction * 10f), new Vector2(10f));
        Vector2 corner = middle - size * 0.5f;
        var blind = new Prop(new LevelProp { BlocksVision = true, BlocksProjectiles = true, BlocksMovement = true }, new RectF(corner.X, corner.Y, size.X, size.Y));
        world.AddProp(blind);
        int step = 0;
        Watch(world, screen, tally, 3.5f, () =>
        {
            if (++step == 60) world.RemoveProp(blind);
            return new PlayerCommands { AimTarget = world.Player.Position + direction * 60f };
        });
    }

    private const string Columns = "deaths/runs\tshots\toff screen\tfirst shots\toff screen\tnotice min/median (s)\ttime widened";

    [Fact]
    public void The_camera_by_level_and_modifier()
    {
        if (Out is null) return;
        var text = new StringBuilder();
        text.AppendLine("ACTION-04/E3a, T6: variant D on the pack, by level and modifier. notice: how long the shooter had been wholly on screen before its first shot.");
        ModifierDefinition?[] modifiers = [null, .. Pack.Definitions.Modifiers.Values.OrderBy(m => m.Id, StringComparer.Ordinal)];
        var screens = new[] { Action02E1Probes.Screens[0], Action02E1Probes.Screens[3] };
        Vector2[] directions = [-Vector2.UnitY, Vector2.UnitX, Vector2.Normalize(new Vector2(1f, -1f))];

        void Entries(string title, Func<string, Tally> run)
        {
            text.AppendLine().AppendLine(title).AppendLine($"level\t{Columns}");
            foreach (string level in Levels) text.AppendLine($"{level}\t{run(level).Row()}");
        }

        foreach (ModifierDefinition? modifier in modifiers)
        {
            text.AppendLine().AppendLine($"WALKS, modifier {modifier?.Id ?? "none"} (6 scenes, 2 screens, 10 seeds, 20 s at most, no fighting back)").AppendLine($"level\t{Columns}");
            foreach (string level in Levels)
            {
                var tally = new Tally();
                foreach (string scene in new[] { "a02_hall", "a02_hall_crowd", "a02_corridors", "a02_opposed", "warehouse", "offices" })
                    foreach (var screen in screens)
                        for (int seed = 1; seed <= 10; seed++)
                        {
                            GameWorld world = Create(Pack.Levels[scene], level, seed, modifier);
                            Vector2[] route = Action02PrototypeProbes.Routes.GetValueOrDefault(scene) ?? [new(21, 12), new(14, 15), new(28, 15), new(21, 22)];
                            Watch(world, screen, tally, 20f, new Action02PrototypeProbes.Walker(world, route).Next);
                        }

                text.AppendLine($"{level}\t{tally.Row()}");
            }

            Entries($"SUDDEN ENTRY into sight, modifier {modifier?.Id ?? "none"} (pistol and rifle, 3 directions, 200 to 430 units, 2 screens)", level =>
            {
                var tally = new Tally();
                foreach (var screen in screens)
                    foreach (string weapon in new[] { "pistol", "rifle" })
                        foreach (Vector2 direction in directions)
                            foreach (float distance in new[] { 200f, 260f, 320f, 380f, 430f }) Entry(level, modifier, screen, weapon, direction, distance, 0f, tally);
                return tally;
            });
        }

        // T6e: the leftover configurations of the study. The view and the enemies' eyes do not ask the same question.
        Entries("T6e, guard with its back half turned (100 degrees)", level =>
        {
            var tally = new Tally();
            foreach (Vector2 direction in directions)
                foreach (float distance in new[] { 200f, 320f, 430f }) Entry(level, null, screens[1], "pistol", direction, distance, 100f, tally);
            return tally;
        });
        Entries("T6e, a02_sight (glass, door, table, crates, patrol behind a pillar), 10 seeds", level =>
        {
            var tally = new Tally();
            for (int seed = 1; seed <= 10; seed++)
            {
                GameWorld world = Create(Pack.Levels["a02_sight"], level, seed);
                Watch(world, screens[1], tally, 20f, new Action02PrototypeProbes.Walker(world, [new(9, 10), new(14, 8), new(16, 4), new(14, 18), new(9, 22)]).Next);
            }

            return tally;
        });
        ThreatFramingSettings framing = Pack.Definitions.Fairness!.Threats;
        ThreatReach shipped = framing.Reach;
        foreach (ThreatReach reach in new[] { ThreatReach.Weapon, ThreatReach.Unlimited })
        {
            framing.Reach = reach;
            try
            {
                Entries($"T6e, reach '{reach}' (not the pack's), sudden entry, 16:9", level =>
                {
                    var tally = new Tally();
                    foreach (Vector2 direction in directions)
                        foreach (float distance in new[] { 200f, 320f, 430f }) Entry(level, null, screens[1], "pistol", direction, distance, 0f, tally);
                    return tally;
                });
            }
            finally { framing.Reach = shipped; }
        }

        var far = new ModifierDefinition { Id = "probe-vision-1.3", EnemyVision = 1.3f };
        Entries("T6d, vision x1.3 (NOT used by any level), sudden entry at 430 to 550 units, 2 screens", level =>
        {
            var tally = new Tally();
            foreach (var screen in screens)
                foreach (Vector2 direction in directions)
                    foreach (float distance in new[] { 430f, 490f, 550f }) Entry(level, far, screen, "rifle", direction, distance, 0f, tally);
            return tally;
        });
        Save("e3a_4_camera", text);
    }
}
