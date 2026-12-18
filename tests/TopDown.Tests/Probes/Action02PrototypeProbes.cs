using System.Globalization;
using System.Numerics;
using System.Text;
using TopDown.Content;
using TopDown.Core.Ai;
using TopDown.Core.Definitions;
using TopDown.Core.Fairness;
using TopDown.Core.Geometry;
using TopDown.Core.World;

namespace TopDown.Tests.Probes;

/// <summary>
/// Measures of the ACTION-02 prototype (mengpo1/pain#26, docs/review/action-02): variants A, B and C compared.
/// Inert in a normal test run: set PAIN_PROBE_OUT to a directory to run them, for instance
/// <c>PAIN_PROBE_OUT=/tmp/probe dotnet test tests/TopDown.Tests -c Release --filter Action02PrototypeProbes</c>.
/// Fixed seeds: two runs give the same files.
/// </summary>
public class Action02PrototypeProbes
{
    private const float Dt = Action02Support.Dt;

    private static string? Out => Environment.GetEnvironmentVariable("PAIN_PROBE_OUT") is { Length: > 0 } o ? o : null;

    private static void Save(string name, string text)
    {
        Directory.CreateDirectory(Out!);
        File.WriteAllText(Path.Combine(Out!, name + ".txt"), text);
    }

    private static string I(FormattableString s) => s.ToString(CultureInfo.InvariantCulture);

    internal static readonly string[] Levels = ["demo", "warehouse", "offices", "a02_hall", "a02_corridors"];

    /// <summary>The height asked on every tile of the levels, as a map: 4, 5 and 6 for 400, 500 and 615.</summary>
    [Fact]
    public void Framing_maps()
    {
        if (Out is null) return;
        ContentDatabase content = Action02Support.LoadPrototype();
        var text = new StringBuilder();
        foreach (string id in Levels)
        {
            GameWorld world = GameWorld.Create(content.Levels[id], content.Definitions, 1);
            FramingMap map = world.Fairness!.Map;
            var counts = new SortedDictionary<float, int>();
            text.AppendLine(I($"{id}  ({map.Width} x {map.Height})  after anticipation | before"));
            for (int y = 0; y < map.Height; y++)
            {
                var row = new StringBuilder();
                var raw = new StringBuilder();
                for (int x = 0; x < map.Width; x++)
                {
                    float asked = map.At(x, y);
                    row.Append(Symbol(asked));
                    raw.Append(Symbol(map.RawAt(x, y)));
                    if (asked > 0f) counts[asked] = counts.GetValueOrDefault(asked) + 1;
                }

                text.AppendLine(I($"  {row}   {raw}"));
            }

            text.AppendLine("  tiles per height: " + string.Join(", ", counts.Select(c => I($"{c.Key:0} = {c.Value}"))));
            text.AppendLine();
        }

        Save("a02_framing_maps", text.ToString());
    }

    private static char Symbol(float asked) => asked <= 0f ? '#' : asked < 450f ? '4' : asked < 560f ? '5' : '6';

    private static FairnessSettings Settings(FairnessVariant variant, Action<FairnessSettings>? change = null)
    {
        FairnessSettings settings = Action02Support.Variant(Action02Support.LoadPrototype().Fairness!.Settings, variant);
        change?.Invoke(settings);
        return settings;
    }

    private static GameWorld World(LevelDefinition level, FairnessSettings? settings, int seed = 1) =>
        GameWorld.Create(level, Action02Support.With(Action02Support.LoadPrototype().Definitions, settings), seed);

    /// <summary>Width and height of the view at rest: the reference (640 x 360 or 512 x 384) or the framing's height at the screen ratio.</summary>
    private static (float Width, float Height) View(GameWorld world, bool wide) =>
        world.Fairness is { FramingActive: true } fairness
            ? (fairness.Director.ViewHeight * (wide ? 16f / 9f : 4f / 3f), fairness.Director.ViewHeight)
            : wide ? (640f, 360f) : (512f, 384f);

    private const float Body = 10f;

    // ------------------------------------------------------------------ what each screen really shows

    /// <summary>
    /// The three heights of the framing on the screens of the study: what whole factors make of them, against
    /// the continuous modes, which show exactly the height asked.
    /// </summary>
    [Fact]
    public void Levels_on_screen()
    {
        if (Out is null) return;
        var text = new StringBuilder();
        text.AppendLine("# Visible height on screen for the heights 400 / 500 / 615 asked by the framing (user zoom 1).");
        text.AppendLine("# integer: factor = round(screen height / asked), visible = screen height / factor. continuous (nearest, sharp, bilinear, screen): visible = asked.");
        text.AppendLine("screen\tinteger factors\tinteger visible heights\tdistinct\tcontinuous factors");
        foreach ((string name, int width, int height) in Action02E0Probes.Screens)
        {
            float[] asked = [400f, 500f, 615f];
            int[] factors = asked.Select(a => Math.Max(1, (int)MathF.Round(height / a))).ToArray();
            string visible = string.Join(" / ", factors.Select(f => I($"{(float)height / f:0}")));
            text.AppendLine(I($"{name}\t{string.Join(" / ", factors)}\t{visible}\t{factors.Distinct().Count()}\t{string.Join(" / ", asked.Select(a => I($"{height / a:0.00}")))}"));
        }

        Save("a02_levels_on_screen", text.ToString());
    }

    // ------------------------------------------------------------------ duels in an empty hall

    private static LevelDefinition Duel(Vector2 guardOffset, string weapon)
    {
        ContentDatabase content = Action02Support.LoadPrototype();
        LevelDefinition level = Action02Support.Hall(content, 40);
        level.Player.Position = new Vector2(19.5f, 19.5f);
        level.Player.WeaponId = LevelBuilder.NoWeapon;
        float facing = Geo.RadToDeg(MathF.Atan2(-guardOffset.Y, -guardOffset.X));
        level.Actors.Add(Action02Support.Guard("shooter", new Vector2(19.5f, 19.5f) + guardOffset / 32f, facing, weapon));
        return level;
    }

    private sealed record Outcome(float Aim, float Shot, float Death, Vector2 ShotFrom, bool OnWide, bool OnNarrow, float ViewHeight);

    private static Outcome RunDuel(LevelDefinition level, FairnessSettings? settings, int seed, Vector2 move, float moveFrom = 0f)
    {
        GameWorld world = World(level, settings, seed);
        Actor guard = world.Actors.First(a => !a.IsPlayer);
        float aim = float.NaN, shot = float.NaN, death = float.NaN, viewHeight = float.NaN;
        Vector2 from = default;
        bool onWide = false, onNarrow = false;
        for (int s = 1; s <= 6 * 120 && float.IsNaN(death); s++)
        {
            float time = s * Dt;
            world.Step(Dt, new PlayerCommands { Move = time >= moveFrom ? move : Vector2.Zero, AimTarget = world.Player.Position + new Vector2(0f, 60f) });
            foreach (GameEvent e in world.Events)
            {
                if (e is AimStarted && float.IsNaN(aim)) aim = time;
                if (e is ShotFired fired && fired.Shooter == guard && float.IsNaN(shot))
                {
                    shot = time;
                    from = guard.Position - world.Player.Position;
                    (float wide, float height) = View(world, wide: true);
                    (float narrow, _) = View(world, wide: false);
                    viewHeight = height;
                    onWide = Action02E0Probes.OnScreen(guard.Position, world.Player.Position, wide, height, Body);
                    onNarrow = Action02E0Probes.OnScreen(guard.Position, world.Player.Position, narrow, height == 360f ? 384f : height, Body);
                }

                if (e is PlayerDied) death = time;
            }

            world.ClearEvents();
        }

        return new Outcome(aim, shot, death, from, onWide, onNarrow, viewHeight);
    }

    /// <summary>
    /// One gunman facing an idle player in an empty hall, from every side and distance: when the first shot
    /// leaves, from where, and whether the shooter is then inside the view at rest. A (reference) against C.
    /// </summary>
    [Fact]
    public void Duels_in_an_empty_hall()
    {
        if (Out is null) return;
        var text = new StringBuilder();
        text.AppendLine("# Empty hall of 40 tiles, idle player in the middle, one guard facing it. Times in seconds; 'from' is the shooter's offset from the player at the first shot.");
        text.AppendLine("# on screen: inside the view at rest, body of 10 units included. A: 640 x 360 (16:9) and 512 x 384 (4:3). C: the framing's height (615 in this hall) at each ratio.");
        text.AppendLine("weapon\tdirection\tdistance\tA shot\tA from\tA on16:9\tA on4:3\tA death\tC aim\tC shot\tC from\tC on16:9\tC on4:3\tC death");
        (string Name, Vector2 Direction)[] directions = [("above", new(0f, -1f)), ("right", new(1f, 0f)), ("diagonal", Vector2.Normalize(new Vector2(1f, -1f)))];
        int offA = 0, offANarrow = 0, offC = 0, offCNarrow = 0, shots = 0;
        foreach (string weapon in new[] { "pistol", "smg", "shotgun", "rifle" })
        {
            foreach ((string name, Vector2 direction) in directions)
            {
                foreach (float distance in new[] { 120f, 200f, 280f, 360f, 430f })
                {
                    LevelDefinition level = Duel(direction * distance, weapon);
                    Outcome a = RunDuel(level, Settings(FairnessVariant.A), 1, Vector2.Zero), c = RunDuel(level, Settings(FairnessVariant.C), 1, Vector2.Zero);
                    if (float.IsNaN(a.Shot) && float.IsNaN(c.Shot)) continue;
                    shots++;
                    if (!a.OnWide) offA++;
                    if (!a.OnNarrow) offANarrow++;
                    if (!c.OnWide) offC++;
                    if (!c.OnNarrow) offCNarrow++;
                    text.AppendLine(I($"{weapon}\t{name}\t{distance:0}\t{a.Shot:0.000}\t({a.ShotFrom.X:0}, {a.ShotFrom.Y:0})\t{Yes(a.OnWide)}\t{Yes(a.OnNarrow)}\t{a.Death:0.000}\t{c.Aim:0.000}\t{c.Shot:0.000}\t({c.ShotFrom.X:0}, {c.ShotFrom.Y:0})\t{Yes(c.OnWide)}\t{Yes(c.OnNarrow)}\t{c.Death:0.000}"));
                }
            }
        }

        text.AppendLine(I($"# first shots from outside the view at rest, of {shots}: A {offA} in 16:9 and {offANarrow} in 4:3; C {offC} in 16:9 and {offCNarrow} in 4:3"));
        Save("a02_duels", text.ToString());
    }

    private static string Yes(bool value) => value ? "yes" : "NO";

    /// <summary>
    /// The same duel with a player who starts running sideways at some moment: does the first bullet hit, and
    /// when does the player die, over 100 seeds. The aim of C steadies 120 ms before the shot; A aims where the
    /// player is when it fires.
    /// </summary>
    [Fact]
    public void Dodging_the_first_shot()
    {
        if (Out is null) return;
        var text = new StringBuilder();
        text.AppendLine("# Guard above the player, 100 seeds. The player stands, then runs to the right (250 u/s) from 'moveFrom' on.");
        text.AppendLine("# The pistol's bullet flies at 2300 u/s; the revolver hits at once. hitByFirst: runs where the first shot wounds or kills. deaths within 6 s, median time of death among them.");
        text.AppendLine("weapon\tdistance\tvariant\tpreset\tmoveFrom\tfirstShot\thitByFirst/100\tdeaths/100\tmedianDeath");
        ContentDatabase content = Action02Support.LoadPrototype();
        var cases = new List<(string Variant, string Preset, FairnessSettings? Settings)>
        {
            ("A", "-", Settings(FairnessVariant.A)),
            ("C", "base 600/120", Settings(FairnessVariant.C)),
            ("C", "steady 0", Settings(FairnessVariant.C, s => s.Engagement.SteadyTime = 0f)),
        };
        foreach (string preset in new[] { "court-400-80", "long-800-160" })
            cases.Add(("C", preset, Action02Support.Variant(content.Fairness!.Presets.Single(p => p.Name == preset).Settings, FairnessVariant.C)));
        foreach ((string weapon, float distance) in new[] { ("pistol", 200f), ("revolver", 200f), ("pistol", 80f) })
        {
            foreach ((string variant, string preset, FairnessSettings? settings) in cases)
            {
                // Never; from the start; shortly before the shot of each case (0.1 s and 0.05 s before).
                float shotAt = RunDuel(Duel(new Vector2(0f, -distance), weapon), settings, 1, Vector2.Zero).Shot;
                foreach ((string label, float moveFrom) in new[] { ("never", 99f), ("0.00", 0f), ("shot-0.20", shotAt - 0.2f), ("shot-0.10", shotAt - 0.1f), ("shot-0.05", shotAt - 0.05f) })
                {
                    var deaths = new List<float>();
                    int hitByFirst = 0;
                    for (int seed = 1; seed <= 100; seed++)
                    {
                        Outcome o = RunDuel(Duel(new Vector2(0f, -distance), weapon), settings, seed, Vector2.UnitX, moveFrom);
                        if (!float.IsNaN(o.Death)) deaths.Add(o.Death);
                        if (!float.IsNaN(o.Death) && o.Death - o.Shot < distance / 2000f + 0.06f) hitByFirst++;
                    }

                    deaths.Sort();
                    string median = deaths.Count == 0 ? "-" : I($"{deaths[deaths.Count / 2]:0.000}");
                    text.AppendLine(I($"{weapon}\t{distance:0}\t{variant}\t{preset}\t{label}\t{shotAt:0.000}\t{hitByFirst}\t{deaths.Count}\t{median}"));
                }
            }
        }

        Save("a02_dodge", text.ToString());
    }

    // ------------------------------------------------------------------ sight lines of the levels

    /// <summary>
    /// For each armed guard at its post and each tile from which it sees the player: is the guard inside the
    /// view at rest (A: nominal view; B and C: the view the tile asks for), and may it start to aim from there
    /// under C (inside the envelope)?
    /// </summary>
    [Fact]
    public void Sight_lines_per_variant()
    {
        if (Out is null) return;
        var text = new StringBuilder();
        text.AppendLine("# Guard at its post, player on each walkable tile where the guard has range and line of sight. Body of 10 units inside the frame.");
        text.AppendLine("# A: view 640 x 360 (16:9) / 512 x 384 (4:3). B, C: view of the height the tile asks for. C 'may aim': inside the envelope; 'aim unseen': may aim while outside the view.");
        text.AppendLine("level\trule\tsightLines\tA off16:9\tA off4:3\tB off16:9\tB off4:3\tC mayAim\tC mustApproach\tC aimUnseen16:9\tC aimUnseen4:3");
        foreach (GenericFraming rule in new[] { GenericFraming.Room, GenericFraming.Sight, GenericFraming.None })
        {
            int all = 0, allA = 0, allANarrow = 0, allB = 0, allBNarrow = 0, allAim = 0, allUnseen = 0, allUnseenNarrow = 0;
            foreach (string id in Levels.Prepend("first_night"))
            {
                FairnessSettings settings = Settings(FairnessVariant.C, s => s.Framing.GenericRule = rule);
                GameWorld world = World(Action02Support.LoadPrototype().Levels[id], settings);
                FairnessRuntime fairness = world.Fairness!;
                int lines = 0, offA = 0, offANarrow = 0, offB = 0, offBNarrow = 0, mayAim = 0, unseen = 0, unseenNarrow = 0;
                foreach (Actor guard in world.Actors.Where(a => !a.IsPlayer && a.Weapon is { Definition.IsFirearm: true }))
                {
                    for (int y = 0; y < world.Map.Height; y++)
                    {
                        for (int x = 0; x < world.Map.Width; x++)
                        {
                            if (!world.Pathfinder.IsWalkable(x, y)) continue;
                            Vector2 at = world.Map.TileCenter(x, y);
                            float distance = Vector2.Distance(at, guard.Position);
                            if (distance > guard.Brain!.VisionRange + world.Player.Radius || distance < 1f) continue;
                            if (!world.Physics.HasLineOfSight(guard.Position, at, Blocking.Vision)) continue;
                            lines++;
                            if (!Action02E0Probes.OnScreen(guard.Position, at, 640f, 360f, Body)) offA++;
                            if (!Action02E0Probes.OnScreen(guard.Position, at, 512f, 384f, Body)) offANarrow++;
                            float height = fairness.Map.At(at);
                            bool onWide = Action02E0Probes.OnScreen(guard.Position, at, height * 16f / 9f, height, Body);
                            bool onNarrow = Action02E0Probes.OnScreen(guard.Position, at, height * 4f / 3f, height, Body);
                            if (!onWide) offB++;
                            if (!onNarrow) offBNarrow++;
                            float margin = settings.Engagement.Margin;
                            bool inside = MathF.Abs(guard.Position.X - at.X) <= height * settings.Framing.ReferenceAspect / 2f - margin
                                && MathF.Abs(guard.Position.Y - at.Y) <= height / 2f - margin;
                            if (!inside) continue;
                            mayAim++;
                            if (!onWide) unseen++;
                            if (!onNarrow) unseenNarrow++;
                        }
                    }
                }

                text.AppendLine(I($"{id}\t{rule}\t{lines}\t{offA}\t{offANarrow}\t{offB}\t{offBNarrow}\t{mayAim}\t{lines - mayAim}\t{unseen}\t{unseenNarrow}"));
                (all, allA, allANarrow, allB, allBNarrow) = (all + lines, allA + offA, allANarrow + offANarrow, allB + offB, allBNarrow + offBNarrow);
                (allAim, allUnseen, allUnseenNarrow) = (allAim + mayAim, allUnseen + unseen, allUnseenNarrow + unseenNarrow);
            }

            text.AppendLine(I($"TOTAL\t{rule}\t{all}\t{allA} ({100f * allA / all:0.0} %)\t{allANarrow} ({100f * allANarrow / all:0.0} %)\t{allB} ({100f * allB / all:0.0} %)\t{allBNarrow} ({100f * allBNarrow / all:0.0} %)\t{allAim}\t{all - allAim} ({100f * (all - allAim) / all:0.0} %)\t{allUnseen}\t{allUnseenNarrow}"));
        }

        Save("a02_sight_lines", text.ToString());
    }

    // ------------------------------------------------------------------ encounters along a walk

    /// <summary>Where the player walks in each level, in tiles: through the rooms where the armed guards are.</summary>
    internal static readonly Dictionary<string, Vector2[]> Routes = new()
    {
        ["a02_hall"] = [new(6, 14), new(12, 14), new(18, 14.5f), new(25, 14.5f), new(25, 6), new(38, 6)],
        ["a02_hall_crowd"] = [new(6, 14), new(12, 14), new(18, 14.5f), new(25, 14.5f), new(25, 6), new(38, 6)],
        ["a02_corridors"] = [new(23, 15), new(23, 11), new(34, 11), new(44, 11)],
        ["demo"] = [new(7, 14), new(7, 6), new(20, 5), new(32, 5), new(32, 14), new(24, 15)],
        ["warehouse"] = [new(13, 8), new(25, 10), new(40, 5), new(33, 17), new(33, 24)],
        ["offices"] = [new(4, 8), new(12, 5), new(25, 6), new(40, 4), new(25, 17), new(15, 17)],
    };

    internal sealed class Walker(GameWorld world, Vector2[] route)
    {
        private readonly List<Vector2> _path = new();
        private int _leg, _index;

        public PlayerCommands Next()
        {
            Actor player = world.Player;
            while (_leg < route.Length)
            {
                if (_index >= _path.Count)
                {
                    _path.Clear();
                    _index = 0;
                    Vector2 goal = world.Map.TileCenter((int)route[_leg].X, (int)route[_leg].Y);
                    if (Vector2.Distance(player.Position, goal) < 14f || !world.Pathfinder.FindPath(player.Position, goal, _path, player.Radius))
                    {
                        _leg++;
                        _path.Clear();
                        continue;
                    }
                }

                Vector2 to = _path[_index] - player.Position;
                if (to.Length() < 8f)
                {
                    _index++;
                    if (_index >= _path.Count) _leg++;
                    continue;
                }

                return new PlayerCommands { Move = Vector2.Normalize(to), AimTarget = player.Position + Vector2.Normalize(to) * 60f };
            }

            return new PlayerCommands { AimTarget = player.Position + Vector2.UnitX * 60f };
        }
    }

    private sealed class Tally
    {
        public int Runs, Deaths, Shots, ShotsOffWide, ShotsOffNarrow, FirstShots, FirstOffWide, FirstOffNarrow, Shooters;
        public readonly List<float> DeathTimes = new(), Notice = new(), Warning = new();
        public int GoalChanges;
        public float Moving, Duration;
    }

    /// <summary>
    /// The player walks a fixed route through each level without fighting back, 30 seeds per variant. Counted:
    /// enemy shots and those fired from outside the view at rest; for the first shot of each enemy, how long the
    /// enemy had been inside the view with a line of sight ("notice", negative share = shot before being seen)
    /// and, under C, how long its aim had been announced; the player's death.
    /// </summary>
    [Fact]
    public void Encounters_along_a_walk()
    {
        if (Out is null) return;
        var text = new StringBuilder();
        text.AppendLine("# The player walks a fixed route (250 u/s) without fighting back; 30 seeds; 30 s at most. View at rest: A 640 x 360 / 512 x 384, B and C the framing's height.");
        text.AppendLine("# notice: seconds the shooter had been inside the 16:9 view at rest with a line of sight before its first shot (0 = never seen before the shot).");
        text.AppendLine("level\tvariant\tdeaths\tmedianDeath\tshooters/run\tshots\tshotsOff16:9\tshotsOff4:3\tfirstShots\tfirstOff16:9\tfirstOff4:3\tnotice median\tnotice=0\tnotice<0.3s\twarning median\tviewChanges/run\ttimeChanging");
        foreach ((string id, Vector2[] route) in Routes)
        {
            foreach (FairnessVariant variant in new[] { FairnessVariant.A, FairnessVariant.B, FairnessVariant.C })
            {
                var tally = new Tally();
                for (int seed = 1; seed <= 30; seed++) Encounter(id, route, variant, seed, tally);
                tally.DeathTimes.Sort();
                tally.Notice.Sort();
                tally.Warning.Sort();
                string Median(List<float> values) => values.Count == 0 ? "-" : I($"{values[values.Count / 2]:0.00}");
                string Share(int part, int whole) => whole == 0 ? "-" : I($"{part} ({100f * part / whole:0} %)");
                text.AppendLine(I($"{id}\t{variant}\t{tally.Deaths}/{tally.Runs}\t{Median(tally.DeathTimes)}\t{(float)tally.Shooters / tally.Runs:0.0}\t{tally.Shots}\t{Share(tally.ShotsOffWide, tally.Shots)}\t{Share(tally.ShotsOffNarrow, tally.Shots)}\t{tally.FirstShots}\t{Share(tally.FirstOffWide, tally.FirstShots)}\t{Share(tally.FirstOffNarrow, tally.FirstShots)}\t{Median(tally.Notice)}\t{Share(tally.Notice.Count(n => n <= 0f), tally.Notice.Count)}\t{Share(tally.Notice.Count(n => n < 0.3f), tally.Notice.Count)}\t{Median(tally.Warning)}\t{(float)tally.GoalChanges / tally.Runs:0.0}\t{100f * tally.Moving / MathF.Max(0.001f, tally.Duration):0.0} %"));
            }
        }

        Save("a02_encounters", text.ToString());
    }

    private static void Encounter(string id, Vector2[] route, FairnessVariant variant, int seed, Tally tally)
    {
        GameWorld world = World(Action02Support.LoadPrototype().Levels[id], Settings(variant), seed);
        var walker = new Walker(world, route);
        var seenFor = new Dictionary<Actor, float>();
        var aimedAt = new Dictionary<Actor, float>();
        var fired = new HashSet<Actor>();
        float goal = world.Fairness!.Director.Goal;
        tally.Runs++;
        for (int s = 1; s <= 30 * 120; s++)
        {
            float time = s * Dt;
            world.Step(Dt, walker.Next());
            Actor player = world.Player;
            (float wide, float height) = View(world, wide: true);
            (float narrow, float narrowHeight) = View(world, wide: false);
            foreach (Actor actor in world.Actors)
            {
                if (actor.IsPlayer || !actor.IsAlive) continue;
                bool seen = Action02E0Probes.OnScreen(actor.Position, player.Position, wide, height, Body)
                    && world.Physics.HasLineOfSight(player.Position, actor.Position, Blocking.Vision);
                seenFor[actor] = seen ? seenFor.GetValueOrDefault(actor) + Dt : 0f;
            }

            foreach (GameEvent e in world.Events)
            {
                switch (e)
                {
                    case AimStarted aim:
                        aimedAt[aim.Enemy] = time;
                        break;
                    case ShotFired shot when !shot.Shooter.IsPlayer:
                        bool onWide = Action02E0Probes.OnScreen(shot.Shooter.Position, player.Position, wide, height, Body);
                        bool onNarrow = Action02E0Probes.OnScreen(shot.Shooter.Position, player.Position, narrow, narrowHeight, Body);
                        tally.Shots++;
                        if (!onWide) tally.ShotsOffWide++;
                        if (!onNarrow) tally.ShotsOffNarrow++;
                        if (fired.Add(shot.Shooter))
                        {
                            tally.FirstShots++;
                            tally.Shooters++;
                            if (!onWide) tally.FirstOffWide++;
                            if (!onNarrow) tally.FirstOffNarrow++;
                            tally.Notice.Add(MathF.Max(0f, seenFor.GetValueOrDefault(shot.Shooter) - Dt));
                            if (aimedAt.TryGetValue(shot.Shooter, out float since)) tally.Warning.Add(time - since);
                        }

                        break;
                    case PlayerDied:
                        tally.Deaths++;
                        tally.DeathTimes.Add(time);
                        break;
                }
            }

            world.ClearEvents();
            if (world.Fairness.FramingActive)
            {
                if (world.Fairness.Director.Goal != goal) tally.GoalChanges++;
                goal = world.Fairness.Director.Goal;
                if (world.Fairness.Director.Moving) tally.Moving += Dt;
            }

            tally.Duration += Dt;
            if (!player.IsAlive) break;
        }
    }

    // ------------------------------------------------------------------ cost

    /// <summary>Cost on the processor: building the framing map, and a second of simulation with and without the rules.</summary>
    [Fact]
    public void Cost_of_the_simulation()
    {
        if (Out is null) return;
        var text = new StringBuilder();
        text.AppendLine("# Best of 5. Building the map happens once per level start. Steps: 20 s of a02_hall_crowd and warehouse with the fixed walk, in microseconds per step (a frame at 120 Hz has 8333).");
        text.AppendLine("level\tmap room (ms)\tmap sight (ms)\tstep none (us)\tstep A (us)\tstep B (us)\tstep C (us)");
        ContentDatabase content = Action02Support.LoadPrototype();
        foreach (string id in new[] { "a02_hall_crowd", "warehouse", "offices", "demo" })
        {
            GameWorld sample = World(content.Levels[id], Settings(FairnessVariant.B));
            double Build(GenericFraming rule)
            {
                FairnessSettings settings = Settings(FairnessVariant.B, s => s.Framing.GenericRule = rule);
                double best = double.MaxValue;
                for (int i = 0; i < 5; i++)
                {
                    var watch = System.Diagnostics.Stopwatch.StartNew();
                    for (int n = 0; n < 20; n++) FramingMap.Build(sample.Map, settings.Framing, settings.Zones.GetValueOrDefault(id));
                    best = Math.Min(best, watch.Elapsed.TotalMilliseconds / 20.0);
                }

                return best;
            }

            double Steps(FairnessSettings? settings)
            {
                double best = double.MaxValue;
                for (int i = 0; i < 5; i++)
                {
                    GameWorld world = World(content.Levels[id], settings, seed: 2);
                    var walker = new Walker(world, Routes.GetValueOrDefault(id) ?? Routes["a02_hall"]);
                    var watch = System.Diagnostics.Stopwatch.StartNew();
                    for (int s = 0; s < 2400; s++)
                    {
                        world.Step(Dt, walker.Next());
                        world.ClearEvents();
                    }

                    best = Math.Min(best, watch.Elapsed.TotalMilliseconds * 1000.0 / 2400.0);
                }

                return best;
            }

            text.AppendLine(I($"{id}\t{Build(GenericFraming.Room):0.000}\t{Build(GenericFraming.Sight):0.000}\t{Steps(null):0.0}\t{Steps(Settings(FairnessVariant.A)):0.0}\t{Steps(Settings(FairnessVariant.B)):0.0}\t{Steps(Settings(FairnessVariant.C)):0.0}"));
        }

        Save("a02_cost", text.ToString());
    }

    // ------------------------------------------------------------------ E0 follow-up: why some sight lines are one-way

    /// <summary>
    /// E0 found tile pairs seen one way only. They all have an end on a doorway (the closed door passes through
    /// the tile's centre) or inside a prop: places where nobody's centre can be. Checked here by leaving those out.
    /// </summary>
    [Fact]
    public void One_way_sight_lines_have_an_end_inside_a_door_or_a_prop()
    {
        if (Out is null) return;
        var text = new StringBuilder();
        text.AppendLine("level\tpairs\tasymmetric\tasymmetric without door tiles\tasymmetric without door tiles and props");
        ContentDatabase content = Action02Support.LoadProfile();
        foreach (string id in new[] { "first_night", "warehouse", "offices", "demo", "arena" })
        {
            GameWorld world = GameWorld.Create(content.Levels[id], content.Definitions, seed: 1);
            var tiles = new List<(Vector2 At, bool Door, bool Prop)>();
            for (int y = 0; y < world.Map.Height; y++)
            {
                for (int x = 0; x < world.Map.Width; x++)
                {
                    if (!world.Pathfinder.IsWalkable(x, y)) continue;
                    Vector2 at = world.Map.TileCenter(x, y);
                    tiles.Add((at, world.Map.IsJoint(x, y), world.Props.Any(p => p.Bounds.Contains(at))));
                }
            }

            int pairs = 0, asymmetric = 0, withoutDoors = 0, withoutBoth = 0;
            for (int i = 0; i < tiles.Count; i++)
            {
                for (int j = i + 1; j < tiles.Count; j++)
                {
                    if (Vector2.Distance(tiles[i].At, tiles[j].At) > 480f) continue;
                    pairs++;
                    bool there = world.Physics.HasLineOfSight(tiles[i].At, tiles[j].At, Blocking.Vision);
                    bool back = world.Physics.HasLineOfSight(tiles[j].At, tiles[i].At, Blocking.Vision);
                    if (there == back) continue;
                    asymmetric++;
                    if (tiles[i].Door || tiles[j].Door) continue;
                    withoutDoors++;
                    if (!tiles[i].Prop && !tiles[j].Prop) withoutBoth++;
                }
            }

            text.AppendLine(I($"{id}\t{pairs}\t{asymmetric}\t{withoutDoors}\t{withoutBoth}"));
        }

        Save("a02_reciprocity_causes", text.ToString());
    }
}
