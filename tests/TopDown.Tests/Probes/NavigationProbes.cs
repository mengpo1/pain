using System.Diagnostics;
using System.Globalization;
using System.Numerics;
using System.Text;
using TopDown.Content;
using TopDown.Core.Ai;
using TopDown.Core.Definitions;
using TopDown.Core.Geometry;
using TopDown.Core.World;

namespace TopDown.Tests.Probes;

/// <summary>
/// IA-02A measurement probes (mengpo1/pain#20, review folder docs/review/ia-02a). They do nothing in a normal test run:
/// set PAIN_PROBE_OUT to a directory (and PAIN_PROBE_TAG to a label, "reference" or "ia02a") to run them, for instance
/// <c>PAIN_PROBE_OUT=/tmp/probe PAIN_PROBE_TAG=ia02a dotnet test tests/TopDown.Tests -c Release --filter NavigationProbes</c>.
/// Each writes a text file named after the probe and the tag. Fixed seeds: two runs give the same files.
/// </summary>
public class NavigationProbes
{
    private const float Dt = 1f / 120f;

    private static string? Out => Environment.GetEnvironmentVariable("PAIN_PROBE_OUT") is { Length: > 0 } o ? o : null;
    private static string Tag => Environment.GetEnvironmentVariable("PAIN_PROBE_TAG") is { Length: > 0 } t ? t : "run";

    private static void Save(string name, string text)
    {
        Directory.CreateDirectory(Out!);
        File.WriteAllText(Path.Combine(Out!, $"{name}_{Tag}.txt"), text);
    }

    private static string I(FormattableString s) => s.ToString(CultureInfo.InvariantCulture);

    private static readonly (string Profile, string Level, float[] Radii)[] Offered =
    [
        ("action", "first_night", [9f, 10f, 14f]), ("action", "warehouse", [9f, 10f, 14f]), ("action", "offices", [9f, 10f, 14f]),
        ("action", "arena", [9f, 10f, 14f]), ("action", "demo", [9f, 10f, 14f]),
        ("noct", "installation", [10f, 11f, 13f]), ("noct", "noct_demo", [10f, 11f, 13f]),
        ("signal", "outpost", [10f, 11f, 15f]), ("signal", "tunnels", [10f, 11f, 15f]),
    ];

    private static ContentDatabase Load(string profile) => BodyWidthTests.Load(profile);

    private static Vector2 Tile(Vector2 world) => world / 32f - new Vector2(0.5f);

    /// <summary>One enemy and the idle, unhurtable player. Navigation: told where the player is every step; real: nothing forced.</summary>
    private static (bool Reached, float Time, float MaxAway, Vector2 End) Chase(ContentDatabase content, string id, string enemy, Vector2 at, Vector2 player, bool real, float seconds, float? radius = null)
    {
        LevelDefinition level = BodyWidthTests.Copy(content.Levels[id]);
        level.Actors.Clear();
        level.Actors.Add(new LevelActor
        {
            Id = "hunter", Definition = enemy, Position = Tile(at), Behavior = AiBehavior.Guard,
            WeaponId = enemy is "thug" or "guard" or "brute" ? LevelBuilder.NoWeapon : null, FacingDegrees = Geo.RadToDeg(Geo.ToAngle(player - at)),
        });
        level.Player.Position = Tile(player);
        level.Weapons.Clear();
        level.Triggers.Clear();
        content.Definitions.Rules.Execution.EnemiesCanExecute = false;
        if (radius is { } r) content.Definitions.Actors[enemy].Radius = r;
        GameWorld world = GameWorld.Create(level, content.Definitions, seed: 1, modifier: new ModifierDefinition { Id = "bench", DamageTaken = 0f });
        Actor hunter = world.Actors.First(a => a != world.Player);
        hunter.Position = hunter.PreviousPosition = at;
        float away = 0f;
        for (int s = 1; s <= (int)(seconds / Dt); s++)
        {
            if (!real) hunter.Brain!.AlertTo(world.Player);
            world.Step(Dt, new PlayerCommands { AimTarget = player + Vector2.UnitX });
            world.Player.Position = world.Player.PreviousPosition = player;
            world.Player.Velocity = Vector2.Zero;
            away = MathF.Max(away, Vector2.Distance(hunter.Position, at));
            if (Vector2.Distance(hunter.Position, player) <= hunter.Radius + world.Player.Radius + 14f) return (true, s * Dt, away, hunter.Position);
        }

        return (false, seconds, away, hunter.Position);
    }

    private static GameWorld Quiet(ContentDatabase content, string id)
    {
        LevelDefinition level = BodyWidthTests.Copy(content.Levels[id]);
        level.Actors.Clear();
        level.Actors.Add(new LevelActor { Id = "far", Definition = "thug", Position = new Vector2(-50, -50), Behavior = AiBehavior.Dormant, WeaponId = LevelBuilder.NoWeapon });
        level.Triggers.Clear();
        return GameWorld.Create(level, content.Definitions, seed: 1);
    }

    // ---- Configuration space of a body (as in the IA-02/E0 study) --------------------------------------------------

    /// <summary>Samples every 4 units where a body of radius R fits (walls, solid props, locked doors), linked to their 8 neighbours.</summary>
    private sealed class BodySpace
    {
        public const float Step = 4f;
        public readonly int W, H;
        public readonly bool[] Free;
        public readonly int[] Component;
        private readonly List<RectF> _rects = new();
        private readonly List<(Vector2 A, Vector2 B, float Half)> _doors = new();
        private readonly float _r;

        public BodySpace(GameWorld world, float r)
        {
            _r = r;
            TileMap map = world.Map;
            for (int y = -1; y <= map.Height; y++)
                for (int x = -1; x <= map.Width; x++)
                    if (!map.InBounds(x, y) || map.Blocks(x, y, Blocking.Movement)) _rects.AddRange(map.Solids(x, y));
            foreach (Prop p in world.Props) if (p.Definition.BlocksMovement) _rects.Add(p.Bounds);
            foreach (Door d in world.Doors) if (d.Locked) _doors.Add((d.Hinge, d.Tip, d.HalfThickness));
            W = (int)(map.Width * map.TileSize / Step);
            H = (int)(map.Height * map.TileSize / Step);
            Free = new bool[W * H];
            for (int s = 0; s < Free.Length; s++) Free[s] = Fits(Point(s));
            Component = new int[W * H];
            Array.Fill(Component, -1);
            int next = 0;
            var queue = new Queue<int>();
            for (int s = 0; s < Free.Length; s++)
            {
                if (!Free[s] || Component[s] >= 0) continue;
                Component[s] = next;
                queue.Enqueue(s);
                while (queue.TryDequeue(out int c))
                    foreach (int n in Neighbours(c))
                        if (Component[n] < 0) { Component[n] = next; queue.Enqueue(n); }
                next++;
            }
        }

        public Vector2 Point(int s) => new((s % W + 0.5f) * Step, (s / W + 0.5f) * Step);

        public bool Fits(Vector2 p)
        {
            foreach (RectF r in _rects)
                if (MathF.Abs(p.X - r.Center.X) < r.Width * 0.5f + _r + 1f && MathF.Abs(p.Y - r.Center.Y) < r.Height * 0.5f + _r + 1f
                    && Geo.DistanceSquaredToRect(p, r) < (_r - 0.001f) * (_r - 0.001f)) return false;
            foreach (var d in _doors)
                if (Vector2.Distance(p, Geo.ClosestPointOnSegment(p, d.A, d.B)) - d.Half < _r - 0.001f) return false;
            return true;
        }

        public IEnumerable<int> Neighbours(int s)
        {
            int i = s % W, j = s / W;
            for (int dj = -1; dj <= 1; dj++)
                for (int di = -1; di <= 1; di++)
                {
                    int ni = i + di, nj = j + dj;
                    if ((di == 0 && dj == 0) || ni < 0 || nj < 0 || ni >= W || nj >= H) continue;
                    int n = nj * W + ni;
                    if (Free[n] && Fits((Point(s) + Point(n)) * 0.5f)) yield return n;
                }
        }
    }

    /// <summary>Exits the Pathfinder gives a start in a blocked tile: toward walkable neighbours, with the body, else with the centre line.</summary>
    private static (int Body, int Centre) StartExits(GameWorld world, Vector2 p, float r)
    {
        (int x, int y) = world.Map.TileAt(p);
        int body = 0, centre = 0;
        for (int dy = -1; dy <= 1; dy++)
            for (int dx = -1; dx <= 1; dx++)
            {
                if ((dx == 0 && dy == 0) || !world.Pathfinder.IsWalkable(x + dx, y + dy)) continue;
                Vector2 c = world.Map.TileCenter(x + dx, y + dy);
                if (world.Physics.CanWalkStraight(p, c, r)) body++;
                if (world.Physics.CanWalkStraight(p, c, 0f)) centre++;
            }
        return (body, centre);
    }

    /// <summary>True clearance of a straight move for the body, against solid props (independent of CanWalkStraight).</summary>
    private static bool ClearOfProps(GameWorld world, Vector2 a, Vector2 b, float r) =>
        world.Props.Where(p => p.Definition.BlocksMovement).All(p => BodyWidthTests.IndependentDistance(a, b, p.Bounds) >= r - 0.5f);

    /// <summary>
    /// Places in blocked tiles that a body reaches (same body space component as the walkable tiles) and from which the
    /// Pathfinder would start with its body exits that are not really clear (reference) or with its centre line only
    /// (IA-02A): the "58 places of demo" (r 9, 10, 14: 22, 14, 22) and "6 places of installation" (r 9) of the study.
    /// For each, an enemy of that radius told where the target is (a tile of its room 2 to 4 tiles away): does it leave
    /// the blocked tile and reach the target? This measures the body, it does not take the centre line for a clear one.
    /// </summary>
    [Fact]
    public void CentreFallbackPlaces()
    {
        if (Out is null) return;
        var o = new StringBuilder();
        foreach (var (profile, id, r) in new[] { ("action", "demo", 9f), ("action", "demo", 10f), ("action", "demo", 14f), ("noct", "installation", 9f) })
        {
            ContentDatabase content = Load(profile);
            GameWorld world = Quiet(content, id);
            var space = new BodySpace(world, r);
            var walkComps = new HashSet<int>();
            for (int y = 0; y < world.Map.Height; y++) for (int x = 0; x < world.Map.Width; x++)
                if (world.Pathfinder.IsWalkable(x, y)) { int s = (int)((y * 32 + 16) / BodySpace.Step) * space.W + (int)((x * 32 + 16) / BodySpace.Step); if (space.Free[s]) walkComps.Add(space.Component[s]); }
            var places = new List<(Vector2 P, string Kind)>();
            for (int s = 0; s < space.Free.Length; s++)
            {
                if (!space.Free[s] || !walkComps.Contains(space.Component[s])) continue;
                Vector2 p = space.Point(s);
                (int tx, int ty) = world.Map.TileAt(p);
                if (!world.Map.InBounds(tx, ty) || world.Pathfinder.IsWalkable(tx, ty)) continue;
                (int body, int centre) = StartExits(world, p, r);
                if (body > 0)
                {
                    // A body exit that is not clear for the body (only possible with the centre line test of the reference).
                    bool clear = false;
                    for (int dy = -1; dy <= 1 && !clear; dy++) for (int dx = -1; dx <= 1 && !clear; dx++)
                    {
                        if ((dx == 0 && dy == 0) || !world.Pathfinder.IsWalkable(tx + dx, ty + dy)) continue;
                        Vector2 c = world.Map.TileCenter(tx + dx, ty + dy);
                        clear = world.Physics.CanWalkStraight(p, c, r) && ClearOfProps(world, p, c, r);
                    }
                    if (!clear) places.Add((p, "body exit not clear"));
                }
                else if (centre > 0) places.Add((p, "centre line only"));
            }

            string enemy = "thug";
            int left = 0, reached = 0;
            var lines = new List<string>();
            foreach (var (p, kind) in places)
            {
                (int tx, int ty) = world.Map.TileAt(p);
                var path = new List<Vector2>();
                Vector2? target = null;
                int best = int.MaxValue;
                for (int dy = -4; dy <= 4; dy++) for (int dx = -4; dx <= 4; dx++)
                {
                    int k = Math.Max(Math.Abs(dx), Math.Abs(dy));
                    if (k < 2 || !world.Pathfinder.IsWalkable(tx + dx, ty + dy)) continue;
                    if (!world.Pathfinder.FindPath(p, world.Map.TileCenter(tx + dx, ty + dy), path, r) || path.Count > k + 2) continue;
                    if (path.Count * 10 + k < best) { best = path.Count * 10 + k; target = world.Map.TileCenter(tx + dx, ty + dy); }
                }
                bool fromHere = world.Pathfinder.FindPath(p, target ?? p, path, r);
                // The best straight exit for the body, measured independently: its clearance to the props (negative: overlap).
                float bestClearance = float.NegativeInfinity;
                for (int dy = -1; dy <= 1; dy++) for (int dx = -1; dx <= 1; dx++)
                {
                    if ((dx == 0 && dy == 0) || !world.Pathfinder.IsWalkable(tx + dx, ty + dy)) continue;
                    Vector2 c = world.Map.TileCenter(tx + dx, ty + dy);
                    if (!world.Physics.CanWalkStraight(p, c, 0f)) continue;
                    float clearance = world.Props.Where(q => q.Definition.BlocksMovement).Min(q => BodyWidthTests.IndependentDistance(p, c, q.Bounds)) - r;
                    bestClearance = MathF.Max(bestClearance, clearance);
                }
                var run = target is { } t ? Chase(Load(profile), id, enemy, p, t, real: false, seconds: 5f, radius: r) : (false, 0f, 0f, p);
                (int ex, int ey) = world.Map.TileAt(run.Item4);
                bool out1 = run.Item1 || world.Pathfinder.IsWalkable(ex, ey);
                if (out1) left++;
                if (run.Item1) reached++;
                lines.Add(I($"   {Tile(p).X:0.00} {Tile(p).Y:0.00} tile ({tx},{ty}) {kind} (best straight exit, body clearance {bestClearance:0.00}): A* path {(fromHere ? "found" : "none")}, {enemy} r={r} toward {(target is { } tt ? $"({Tile(tt).X:0},{Tile(tt).Y:0})" : "-")}: {(run.Item1 ? $"reached in {run.Item2:0.00} s" : out1 ? "left the tile, not reached" : "stuck")}"));
            }
            o.AppendLine(I($"{profile} {id} r={r}: {places.Count} places ({string.Join(", ", places.GroupBy(x => x.Kind).Select(g => $"{g.Key} {g.Count()}"))}); a body there leaves its tile {left}, reaches its room target {reached}"));
            foreach (string l in lines) o.AppendLine(l);
        }
        Save("centre_fallback_places", o.ToString());
    }

    /// <summary>The straight moves of IA-02/E0 (tests/TopDown.Tests/Data/ia02a_e0_blocked_moves.txt), navigation and real modes, offices included.</summary>
    [Fact]
    public void E0Replay()
    {
        if (Out is null) return;
        var o = new StringBuilder();
        foreach (var g in BodyWidthTests.E0Moves().GroupBy(m => (m.Profile, m.Level, m.Radius)))
        {
            string enemy = BodyWidthTests.EnemyFor(g.Key.Profile, g.Key.Radius);
            var nav = g.Select(m => Chase(Load(g.Key.Profile), g.Key.Level, enemy, (m.From + new Vector2(0.5f)) * 32f, (m.To + new Vector2(0.5f)) * 32f, real: false, seconds: 10f)).ToList();
            var real = g.Select(m => Chase(Load(g.Key.Profile), g.Key.Level, enemy, (m.From + new Vector2(0.5f)) * 32f, (m.To + new Vector2(0.5f)) * 32f, real: true, seconds: 10f)).ToList();
            o.AppendLine(I($"{g.Key.Profile} {g.Key.Level} r={g.Key.Radius} ({enemy}): {g.Count()} moves | navigation: {nav.Count(x => x.Reached)} reach (mean {(nav.Any(x => x.Reached) ? nav.Where(x => x.Reached).Average(x => x.Time) : 0):0.00} s), {nav.Count(x => !x.Reached)} never in 10 s | real: {real.Count(x => x.Reached)} reach (mean {(real.Any(x => x.Reached) ? real.Where(x => x.Reached).Average(x => x.Time) : 0):0.00} s), {real.Count(x => !x.Reached)} never"));
            foreach (var (m, x) in g.Zip(real).Where(z => !z.Second.Reached)) o.AppendLine(I($"      never (real): ({m.From.X},{m.From.Y}) -> ({m.To.X},{m.To.Y}) {m.Prop}, stops at ({Tile(x.End).X:0.00}, {Tile(x.End).Y:0.00})"));
        }
        Save("e0_replay", o.ToString());
    }

    /// <summary>
    /// T6. 60 random chases per offered level and radius (the IA-02/E0 benchmark: same seeds, same pairs), navigation mode,
    /// 15 s; plus real mode for the pairs in view within 300 units. One line per chase (tab-separated), for a pair by pair
    /// comparison with <see cref="BenchCompare"/>.
    /// </summary>
    [Fact]
    public void Bench()
    {
        if (Out is null) return;
        var o = new StringBuilder();
        o.AppendLine("profile\tlevel\tradius\tpair\tfrom\tto\tmode\treached\ttime");
        foreach (var (profile, id, radii) in Offered)
            foreach (float r in radii)
            {
                string enemy = BodyWidthTests.EnemyFor(profile, r);
                GameWorld world = Quiet(Load(profile), id);
                var tiles = new List<Vector2>();
                for (int y = 0; y < world.Map.Height; y++) for (int x = 0; x < world.Map.Width; x++) if (world.Pathfinder.IsWalkable(x, y)) tiles.Add(world.Map.TileCenter(x, y));
                var rng = new Random(1000 + (int)r);
                var pairs = new List<(Vector2 A, Vector2 B)>();
                while (pairs.Count < 60)
                {
                    Vector2 a = tiles[rng.Next(tiles.Count)], b = tiles[rng.Next(tiles.Count)];
                    if (Vector2.Distance(a, b) >= 96f) pairs.Add((a, b));
                }
                for (int i = 0; i < pairs.Count; i++)
                {
                    (Vector2 a, Vector2 b) = pairs[i];
                    var nav = Chase(Load(profile), id, enemy, a, b, real: false, seconds: 15f);
                    o.AppendLine(I($"{profile}\t{id}\t{r}\t{i}\t{Tile(a).X:0},{Tile(a).Y:0}\t{Tile(b).X:0},{Tile(b).Y:0}\tnavigation\t{nav.Reached}\t{nav.Time:0.000}"));
                    if (!world.Physics.HasLineOfSight(a, b, Blocking.Vision) || Vector2.Distance(a, b) > 300f) continue;
                    var real = Chase(Load(profile), id, enemy, a, b, real: true, seconds: 15f);
                    o.AppendLine(I($"{profile}\t{id}\t{r}\t{i}\t{Tile(a).X:0},{Tile(a).Y:0}\t{Tile(b).X:0},{Tile(b).Y:0}\treal\t{real.Reached}\t{real.Time:0.000}"));
                }
            }
        Save("bench", o.ToString());
    }

    /// <summary>Pair by pair comparison of two Bench files: PAIN_PROBE_BEFORE and PAIN_PROBE_AFTER (paths).</summary>
    [Fact]
    public void BenchCompare()
    {
        if (Out is null || Environment.GetEnvironmentVariable("PAIN_PROBE_BEFORE") is not { Length: > 0 } beforePath || Environment.GetEnvironmentVariable("PAIN_PROBE_AFTER") is not { Length: > 0 } afterPath) return;
        static Dictionary<string, (bool Reached, float Time)> Read(string path) => File.ReadAllLines(path).Skip(1).Select(l => l.Split('\t'))
            .ToDictionary(f => string.Join(" ", f[0], f[1], f[2], f[3], f[6]), f => (bool.Parse(f[7]), float.Parse(f[8], CultureInfo.InvariantCulture)));
        var before = Read(beforePath);
        var after = Read(afterPath);
        var o = new StringBuilder();
        Assert.Equal(before.Keys.Order(), after.Keys.Order());
        foreach (var g in before.Keys.GroupBy(k => string.Join(" ", k.Split(' ')[0], k.Split(' ')[1], k.Split(' ')[2], k.Split(' ')[4])).OrderBy(g => g.Key))
        {
            int lost = 0, gained = 0, same = 0, faster = 0, slower = 0;
            float sumBefore = 0f, sumAfter = 0f, worst = 0f;
            string worstKey = "";
            foreach (string k in g)
            {
                var (rb, tb) = before[k];
                var (ra, ta) = after[k];
                if (rb && !ra) lost++;
                else if (!rb && ra) gained++;
                else if (rb && ra)
                {
                    sumBefore += tb; sumAfter += ta;
                    if (MathF.Abs(ta - tb) < 0.0005f) same++; else if (ta < tb) faster++; else slower++;
                    if (ta - tb > worst) { worst = ta - tb; worstKey = k; }
                }
            }
            o.AppendLine(I($"{g.Key}: {g.Count()} chases | reached before {g.Count(k => before[k].Reached)}, after {g.Count(k => after[k].Reached)} | lost {lost}, gained {gained} | both reached: same time {same}, faster {faster}, slower {slower}, total {sumBefore:0.00} s -> {sumAfter:0.00} s, worst slowdown {worst:0.00} s {worstKey}"));
        }
        Save("bench_compare", o.ToString());
    }

    /// <summary>
    /// CPU, measured sequentially in one process: per offered level, 2000 random pairs of walkable tile centres; JIT
    /// warm-up first (500 calls of each), then 5 repetitions; median, min and max in µs per call. Indicative only: one
    /// machine, timer resolution, no isolation from the rest of the system.
    /// </summary>
    [Fact]
    public void Cpu()
    {
        if (Out is null) return;
        var o = new StringBuilder();
        o.AppendLine(I($"{Environment.OSVersion}, {Environment.ProcessorCount} logical processors, .NET {Environment.Version}, Stopwatch {Stopwatch.Frequency} Hz"));
        foreach (var (profile, id, _) in Offered)
        {
            GameWorld world = Quiet(Load(profile), id);
            var tiles = new List<Vector2>();
            for (int y = 0; y < world.Map.Height; y++) for (int x = 0; x < world.Map.Width; x++) if (world.Pathfinder.IsWalkable(x, y)) tiles.Add(world.Map.TileCenter(x, y));
            var rng = new Random(11);
            var pairs = Enumerable.Range(0, 2000).Select(_ => (tiles[rng.Next(tiles.Count)], tiles[rng.Next(tiles.Count)])).ToList();
            var path = new List<Vector2>();
            int sink = 0;
            double Measure(Func<Vector2, Vector2, bool> f)
            {
                var sw = Stopwatch.StartNew();
                foreach (var (a, b) in pairs) if (f(a, b)) sink++;
                return sw.Elapsed.TotalMilliseconds * 1000.0 / pairs.Count;
            }
            Func<Vector2, Vector2, bool> findPath = (a, b) => world.Pathfinder.FindPath(a, b, path, 10f);
            Func<Vector2, Vector2, bool> body = (a, b) => world.Physics.CanWalkStraight(a, b, 10f);
            Func<Vector2, Vector2, bool> centre = (a, b) => world.Physics.CanWalkStraight(a, b, 0f);
            foreach (var f in new[] { findPath, body, centre }) for (int w = 0; w < 500; w++) f(pairs[w].Item1, pairs[w].Item2);
            string Stats(Func<Vector2, Vector2, bool> f)
            {
                var runs = Enumerable.Range(0, 5).Select(_ => Measure(f)).Order().ToList();
                return I($"{runs[2],7:0.00} ({runs[0]:0.00}-{runs[4]:0.00})");
            }
            o.AppendLine(I($"{profile,-6} {id,-12} props {world.Props.Count(p => p.Definition.BlocksMovement),2} | FindPath r=10 {Stats(findPath)} | CanWalkStraight r=10 {Stats(body)} | r=0 {Stats(centre)} µs/call"));
            GC.KeepAlive(sink);
        }
        Save("cpu", o.ToString());
    }

    /// <summary>
    /// The places of the two DemoLayoutTests theories where a body has no straight way out for itself, found with the
    /// tests' own code, and at each simulated place (one per half unit, <see cref="DemoLayoutTests.SimulatedPlaces"/>)
    /// the very run the tests assert (<see cref="DemoLayoutTests.LeaveAndCome"/>: a thug of that radius, told where the
    /// player is at every step, 5 s). For information only, not a guarantee of the tests: the species of that radius on
    /// its own (guarding, facing the player, nothing forced). The simulated places go to demolayout_places_&lt;tag&gt;.txt;
    /// with PAIN_PROBE_PLACES set to such a file they are replayed instead of searched (the branch's places on the
    /// reference engine, where the centre line test hid them).
    /// </summary>
    [Fact]
    public void DemoLayoutPositions()
    {
        if (Out is null) return;
        string? replay = Environment.GetEnvironmentVariable("PAIN_PROBE_PLACES") is { Length: > 0 } f ? f : null;
        var o = new StringBuilder();
        var placesFile = new StringBuilder();
        int total = 0, totalLeft = 0, totalCame = 0;
        foreach (string kind in new[] { "exhaustive", "sampled" })
            foreach (string? mod in new[] { null, DemoLayoutTests.Signal })
                foreach (float r in new[] { 9f, 10f, 14f })
                {
                    string name = mod ?? "action";
                    List<Vector2> simulated;
                    string found;
                    if (replay is not null)
                    {
                        simulated = File.ReadAllLines(replay).Select(l => l.Split(' '))
                            .Where(p => p[0] == kind && p[1] == name && float.Parse(p[2], CultureInfo.InvariantCulture) == r)
                            .Select(p => new Vector2(float.Parse(p[3], CultureInfo.InvariantCulture), float.Parse(p[4], CultureInfo.InvariantCulture))).ToList();
                        found = I($"{simulated.Count} places replayed from {Path.GetFileName(replay)}");
                    }
                    else
                    {
                        List<Vector2> raw = kind == "exhaustive" ? ExhaustiveNarrow(mod, r, out int places, out int blocked) : SampledNarrow(mod, r, out places, out blocked);
                        simulated = DemoLayoutTests.SimulatedPlaces(raw).ToList();
                        found = I($"{places} places checked, {blocked} in blocked tiles, {raw.Count} without a straight body exit, {simulated.Count} simulated (one per half unit)");
                    }

                    string species = r switch { 9f => "dog", 10f => "thug", _ => "brute" };
                    bool sameRadius = DemoLayoutTests.Load(mod).Definitions.Actors[species].Radius == r;
                    var runs = simulated.Select(at =>
                    {
                        (Vector2? target, bool left, bool came) = DemoLayoutTests.LeaveAndCome(mod, r, at);
                        bool? alone = target is { } t && sameRadius ? Chase(Load(mod is null ? "action" : "signal"), "demo", species, at, t, real: true, seconds: 5f).Reached : null;
                        return (At: at, Left: left, Came: came, Alone: alone);
                    }).ToList();
                    total += runs.Count;
                    totalLeft += runs.Count(x => x.Left);
                    totalCame += runs.Count(x => x.Came);
                    foreach (Vector2 at in simulated) placesFile.AppendLine(I($"{kind} {name} {r} {at.X:R} {at.Y:R}"));
                    var tiles = runs.GroupBy(x => ((int)MathF.Floor(x.At.X / 32f), (int)MathF.Floor(x.At.Y / 32f))).OrderBy(g => g.Key)
                        .Select(g => I($"{g.Key}: {g.Count()} leave {g.Count(x => x.Left)} reach {g.Count(x => x.Came)} alone {g.Count(x => x.Alone == true)}"));
                    o.AppendLine(I($"{kind} {name} r={r}: {found} | thug told where the player is (the tests): leave {runs.Count(x => x.Left)}/{runs.Count}, reach {runs.Count(x => x.Came)}/{runs.Count} | {species} on its own (information): {(sameRadius ? $"reach {runs.Count(x => x.Alone == true)}/{runs.Count}" : "not this radius")} | {string.Join("; ", tiles)}"));
                }

        o.AppendLine(I($"total: {total} simulated places, leave {totalLeft}, reach {totalCame}"));
        Save("demolayout_positions", o.ToString());
        if (replay is null) Save("demolayout_places", placesFile.ToString());
    }

    /// <summary>The exhaustive check of DemoLayoutTests (1-unit grid around the 15 moved props): places in blocked tiles without a straight body exit.</summary>
    private static List<Vector2> ExhaustiveNarrow(string? mod, float radius, out int places, out int blocked)
    {
        ContentDatabase content = DemoLayoutTests.Load(mod);
        GameWorld world = GameWorld.Create(content.Levels["demo"], content.Definitions, seed: 1);
        List<RectF> solids = DemoLayoutTests.Solids(world.Map);
        var blockers = world.Props.Where(p => (p.Blocking & Blocking.Movement) != 0).Select(p => p.Bounds).ToList();
        places = 0;
        blocked = 0;
        var narrow = new List<Vector2>();
        foreach (int i in DemoLayoutTests.WallProps.Concat(DemoLayoutTests.TableChairs))
        {
            RectF box = world.Props[i].Bounds;
            var area = new RectF(box.Left - 24f - radius, box.Top - 24f - radius, box.Width + 48f + 2f * radius, box.Height + 48f + 2f * radius);
            List<RectF> nearSolids = solids.Where(s => DemoLayoutTests.Gap(s, area) < radius).ToList();
            List<RectF> nearProps = blockers.Where(b => DemoLayoutTests.Gap(b, area) < radius).ToList();
            for (float y = box.Top - 24f; y <= box.Bottom + 24f; y += 1f)
                for (float x = box.Left - 24f; x <= box.Right + 24f; x += 1f)
                {
                    var at = new Vector2(x, y);
                    if (world.Map.Raycast(box.Center, at, Blocking.Movement, out _)) continue;
                    if (nearSolids.Any(s => DemoLayoutTests.Distance(at, s) < radius) || nearProps.Any(b => DemoLayoutTests.Distance(at, b) < radius)) continue;
                    places++;
                    (int tx, int ty) = world.Map.TileAt(at);
                    if (world.Pathfinder.IsWalkable(tx, ty)) continue;
                    blocked++;
                    if (!DemoLayoutTests.HasExit(world, at, radius)) narrow.Add(at);
                }
        }

        return narrow;
    }

    /// <summary>The sampled check of DemoLayoutTests (the body pushed from every walkable tile in 16 directions): ends in blocked tiles without a straight body exit.</summary>
    private static List<Vector2> SampledNarrow(string? mod, float radius, out int places, out int blocked)
    {
        List<Vector2> ends = DemoLayoutTests.SampledEnds(DemoLayoutTests.Load(mod), radius, out GameWorld world);
        places = ends.Count;
        blocked = 0;
        var narrow = new List<Vector2>();
        foreach (Vector2 at in ends)
        {
            (int tx, int ty) = world.Map.TileAt(at);
            if (world.Pathfinder.IsWalkable(tx, ty)) continue;
            blocked++;
            if (!DemoLayoutTests.HasExit(world, at, radius)) narrow.Add(at);
        }

        return narrow;
    }

    /// <summary>The player hidden in the pockets of installation behind the tank and the rubble (radius 10): do the creatures reach them?</summary>
    [Fact]
    public void HiddenPlayer()
    {
        if (Out is null) return;
        var o = new StringBuilder();
        // The pocket centres measured by the study (body space of radius 10): behind the tank (44, 32) and the rubble (18, 32).
        foreach (Vector2 hidden in new[] { new Vector2(44.0625f, 31.8125f), new Vector2(17.9375f, 32.0625f) })
        {
            ContentDatabase content = Load("noct");
            GameWorld world = Quiet(content, "installation");
            Vector2 at = (hidden + new Vector2(0.5f)) * 32f;
            (int px, int py) = world.Map.TileAt(at);
            var starts = new List<Vector2>();
            for (int y = py - 7; y <= py + 7; y++) for (int x = px - 7; x <= px + 7; x++)
            {
                if (!world.Pathfinder.IsWalkable(x, y)) continue;
                Vector2 t = world.Map.TileCenter(x, y);
                float d = Vector2.Distance(t, at);
                if (d >= 96f && d <= 224f && (x + y) % 3 == 0) starts.Add(t);
            }
            starts = starts.Take(8).ToList();
            int total = 0;
            var parts = new List<string>();
            foreach (string enemy in new[] { "leaper", "scavenger", "watcher" })
            {
                var runs = starts.Select(s => Chase(Load("noct"), "installation", enemy, s, at, real: false, seconds: 10f)).ToList();
                total += runs.Count(x => x.Reached);
                parts.Add(I($"{enemy} {runs.Count(x => x.Reached)}/{runs.Count} ({string.Join(" ", runs.Select((x, i) => x.Reached ? $"{x.Time:0.0}" : "no"))})"));
            }
            o.AppendLine(I($"player hidden at ({hidden.X}, {hidden.Y}): reached {total}/{3 * starts.Count} | {string.Join(" | ", parts)} | starts {string.Join(" ", starts.Select(s => $"({Tile(s).X:0},{Tile(s).Y:0})"))}"));
        }
        Save("hidden_player", o.ToString());
    }
}
