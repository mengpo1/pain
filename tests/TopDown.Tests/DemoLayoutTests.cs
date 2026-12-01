using System.Numerics;
using TopDown.Content;
using TopDown.Core.Ai;
using TopDown.Core.Definitions;
using TopDown.Core.Geometry;
using TopDown.Core.World;

namespace TopDown.Tests;

/// <summary>
/// demo after LEVEL-03B (mengpo1/pain#14; decisions D1 to D3 on mengpo1/pain#13): 15 props stand against the
/// faces of the full walls. A body no longer fits behind them where the A* found no way out (an enemy there stood
/// still), in Action (thin walls) and in Signal (full walls), which both offer demo. Noct loads demo without
/// offering it. "Exhaustive" checks cover every point of a 1-unit grid around the moved props; "sampled" ones cover
/// the places a body reaches when pushed from every walkable tile in 16 directions, not every place.
/// </summary>
public class DemoLayoutTests
{
    private const float Dt = 1f / 120f;
    internal const string Signal = "noct_inspired";
    private const string Noct = "noct_prototype";

    private static string RepositoryRoot
    {
        get
        {
            string? directory = AppContext.BaseDirectory;
            while (directory is not null && !File.Exists(Path.Combine(directory, "TopDown.slnx")))
                directory = Path.GetDirectoryName(directory);
            return directory ?? throw new InvalidOperationException("Repository root not found.");
        }
    }

    internal static ContentDatabase Load(string? mod) => ContentLoader.Load(new ContentLoadOptions
    {
        ContentRoot = Path.Combine(RepositoryRoot, "Content"),
        ModsRoot = Path.Combine(RepositoryRoot, "Mods"),
        EnabledMods = mod is null ? [] : [mod],
    });

    /// <summary>demo's 38 props: sprite, position and size (tiles), rotation; the 15 moved by LEVEL-03B are marked.</summary>
    private static readonly (string Sprite, float X, float Y, float Width, float Height, float Rotation, bool Moved)[] ExpectedProps =
    [
        ("prop.sofa", 5.5f, 2.6f, 1.8f, 0.8f, 0f, false), // 0
        ("prop.armchair", 9.6f, 3.4f, 0.8f, 0.8f, -90f, false), // 1
        ("prop.tv", 5.5f, 7.9f, 1.1f, 0.4f, 180f, false), // 2
        ("prop.lamp", 1.8f, 1.8f, 0.5f, 0.5f, 0f, false), // 3
        ("prop.plant", 14.1f, 0.9f, 0.8f, 0.8f, 0f, true), // 4, was (13.2, 1.8)
        ("prop.sofa_blue", 12.6f, 6.5f, 1.8f, 0.8f, 90f, false), // 5
        ("prop.counter", 18.5f, 0.9f, 1.9f, 0.8f, 0f, true), // 6, was (18.6, 1.5)
        ("prop.stove", 21.6f, 0.9f, 0.9f, 0.8f, 0f, true), // 7, was (21.6, 1.5)
        ("prop.fridge", 25.1f, 0.9f, 0.8f, 0.8f, 0f, true), // 8, was (24.3, 1.6)
        ("prop.table", 20.5f, 6.2f, 1.9f, 0.9f, 0f, false), // 9
        ("prop.chair", 19.6f, 7.25f, 0.5f, 0.5f, 180f, true), // 10, was (19.6, 7.4)
        ("prop.chair", 21.4f, 7.25f, 0.5f, 0.5f, 180f, true), // 11, was (21.4, 7.4)
        ("prop.chair", 19.6f, 5f, 0.5f, 0.5f, 0f, false), // 12
        ("prop.chair", 21.4f, 5f, 0.5f, 0.5f, 0f, false), // 13
        ("prop.pool_table", 31.5f, 5.2f, 1.8f, 3.3f, 0f, false), // 14
        ("prop.bar", 35f, 0.9f, 3f, 0.8f, 0f, true), // 15, was (35, 1.5)
        ("prop.arcade", 38.1f, 6.4f, 0.8f, 0.8f, -90f, true), // 16, was (37.8, 6.4)
        ("prop.arcade", 38.1f, 7.6f, 0.8f, 0.8f, -90f, true), // 17, was (37.8, 7.6)
        ("prop.plant", 26.9f, 9.1f, 0.8f, 0.8f, 0f, true), // 18, was (27.8, 8.4)
        ("prop.desk", 10.5f, 15.4f, 1.9f, 0.9f, 180f, false), // 19
        ("prop.chair", 10.5f, 16.5f, 0.5f, 0.5f, 180f, false), // 20
        ("prop.plant", 0.9f, 10.9f, 0.8f, 0.8f, 0f, true), // 21, was (1.8, 11.8)
        ("prop.plant", 14.1f, 10.9f, 0.8f, 0.8f, 0f, true), // 22, was (13.2, 11.8)
        ("prop.cabinet", 2f, 16.5f, 0.8f, 0.6f, 90f, false), // 23
        ("prop.bathtub", 20f, 12.5f, 1f, 2f, 0f, true), // 24, was (19.4, 12.6)
        ("prop.toilet", 16.8f, 16.3f, 0.6f, 0.8f, 0f, false), // 25
        ("prop.desk", 25.5f, 12.8f, 1.9f, 0.9f, 0f, false), // 26
        ("prop.desk", 30.5f, 12.8f, 1.9f, 0.9f, 0f, false), // 27
        ("prop.desk", 35.5f, 12.8f, 1.9f, 0.9f, 0f, false), // 28
        ("prop.chair", 25.5f, 11.8f, 0.5f, 0.5f, 0f, false), // 29
        ("prop.chair", 30.5f, 11.8f, 0.5f, 0.5f, 0f, false), // 30
        ("prop.chair", 35.5f, 11.8f, 0.5f, 0.5f, 0f, false), // 31
        ("prop.cabinet", 23f, 16.6f, 0.8f, 0.6f, 0f, false), // 32
        ("prop.cabinet", 24f, 16.6f, 0.8f, 0.6f, 0f, false), // 33
        ("prop.plant", 38.1f, 17.1f, 0.8f, 0.8f, 0f, true), // 34, was (37.8, 16.6)
        ("prop.car", 29.5f, 22.4f, 3.5f, 1.7f, 0f, false), // 35
        ("prop.dumpster", 37.55f, 18.95f, 1.9f, 0.9f, 0f, true), // 36, was (36.6, 19.6)
        ("prop.car", 12f, 22.6f, 3.5f, 1.7f, 180f, false), // 37
    ];

    /// <summary>The moved props that stand against walls (all but the two chairs under the table).</summary>
    internal static readonly int[] WallProps = [4, 6, 7, 8, 15, 16, 17, 18, 21, 22, 24, 34, 36];

    internal static readonly int[] TableChairs = [10, 11];

    private const int Table = 9;
    private const int Bathtub = 24;
    private const int Dumpster = 36;

    internal static List<RectF> Solids(TileMap map)
    {
        var solids = new List<RectF>();
        for (int y = 0; y < map.Height; y++)
        for (int x = 0; x < map.Width; x++)
            solids.AddRange(map.Solids(x, y));
        return solids;
    }

    internal static float Distance(Vector2 point, RectF rect) => Vector2.Distance(point, Geo.ClosestPointOnRect(point, rect));

    internal static float Gap(RectF a, RectF b)
    {
        float dx = MathF.Max(0f, MathF.Max(b.Left - a.Right, a.Left - b.Right));
        float dy = MathF.Max(0f, MathF.Max(b.Top - a.Bottom, a.Top - b.Bottom));
        return MathF.Sqrt(dx * dx + dy * dy);
    }

    private static float Overlap(RectF a, RectF b) =>
        MathF.Max(0f, MathF.Min(a.Right, b.Right) - MathF.Max(a.Left, b.Left)) * MathF.Max(0f, MathF.Min(a.Bottom, b.Bottom) - MathF.Max(a.Top, b.Top));

    /// <summary>A walkable neighbour tile that a straight move of the given size reaches: the start of an A* path.</summary>
    internal static bool HasExit(GameWorld world, Vector2 at, float size)
    {
        (int x, int y) = world.Map.TileAt(at);
        for (int dy = -1; dy <= 1; dy++)
        for (int dx = -1; dx <= 1; dx++)
        {
            if ((dx != 0 || dy != 0) && world.Pathfinder.IsWalkable(x + dx, y + dy)
                && world.Physics.CanWalkStraight(at, world.Map.TileCenter(x + dx, y + dy), size))
                return true;
        }

        return false;
    }

    private static HashSet<(int X, int Y)> DoorTiles(LevelDefinition level)
    {
        var tiles = new HashSet<(int, int)>();
        for (int y = 0; y < level.Map.Count; y++)
        for (int x = 0; x < level.Map[y].Length; x++)
            if (level.DoorSymbols.ContainsKey(level.Map[y][x].ToString())) tiles.Add((x, y));
        return tiles;
    }

    /// <summary>The walkable tiles of the room around <paramref name="from"/> (stopping at doors).</summary>
    private static HashSet<(int X, int Y)> Room(GameWorld world, (int X, int Y) from)
    {
        HashSet<(int, int)> doors = DoorTiles(world.Level);
        var room = new HashSet<(int X, int Y)> { from };
        var queue = new Queue<(int X, int Y)>([from]);
        while (queue.Count > 0)
        {
            (int x, int y) = queue.Dequeue();
            foreach ((int dx, int dy) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
            {
                var next = (x + dx, y + dy);
                if (world.Pathfinder.IsWalkable(next.Item1, next.Item2) && !doors.Contains(next) && room.Add(next)) queue.Enqueue(next);
            }
        }

        return room;
    }

    [Theory]
    [InlineData(null)]
    [InlineData(Signal)]
    [InlineData(Noct)]
    public void The_props_are_those_decided_for_every_profile(string? mod)
    {
        List<LevelProp> props = Load(mod).Levels["demo"].Props;

        Assert.Equal(ExpectedProps.Length, props.Count);
        for (int i = 0; i < props.Count; i++)
        {
            var e = ExpectedProps[i];
            Assert.Equal(e.Sprite, props[i].Sprite);
            Assert.Equal(new Vector2(e.X, e.Y), props[i].Position);
            Assert.Equal(new Vector2(e.Width, e.Height), props[i].Size);
            Assert.Equal(e.Rotation, props[i].RotationDegrees);
        }

        Assert.Equal(15, ExpectedProps.Count(p => p.Moved));
        Assert.Equal(WallProps.Concat(TableChairs).Order(), ExpectedProps.Select((p, i) => (p, i)).Where(t => t.p.Moved).Select(t => t.i));
    }

    /// <summary>
    /// No prop overlaps a wall in either kind of wall. The wall props touch the faces of the full walls (Signal) and
    /// so stand 12 units from the bands of the thin walls (Action), less than a body (20); the chairs under the table
    /// stay in row 7, 11.2 units from it.
    /// </summary>
    [Theory]
    [InlineData(null, 12f)]
    [InlineData(Signal, 0f)]
    public void The_moved_props_touch_the_full_wall_faces_and_no_prop_overlaps_a_wall(string? mod, float gapToWalls)
    {
        ContentDatabase content = Load(mod);
        GameWorld world = GameWorld.Create(content.Levels["demo"], content.Definitions, seed: 1);
        List<RectF> solids = Solids(world.Map);
        var props = world.Props.ToList();

        Assert.All(props, p => Assert.All(solids, s => Assert.True(Overlap(p.Bounds, s) < 0.01f, $"{p.Definition.Sprite} at {p.Definition.Position} overlaps a wall")));
        Assert.All(WallProps, i => Assert.Equal(gapToWalls, solids.Min(s => Gap(props[i].Bounds, s)), 2));
        Assert.All(TableChairs, i =>
        {
            Assert.InRange(props[i].Bounds.Top, 7 * 32f, 8 * 32f);
            Assert.InRange(props[i].Bounds.Bottom, 7 * 32f, 8 * 32f);
            Assert.Equal(11.2f, Gap(props[i].Bounds, props[Table].Bounds), 2);
        });
    }

    /// <summary>
    /// Exhaustive on a 1-unit grid around the 15 moved props (24 units beyond each box, same side of the walls): wherever
    /// a body fits in a tile blocked for the grid, the A* has a way out (a straight centre line to a walkable neighbour),
    /// and the body itself leaves in a straight line toward a walkable neighbour. Radii 9 (dog), 10 (player, thug,
    /// guard), 14 (brute). Since IA-02A (mengpo1/pain#20) the body's line is tested with the whole body against the
    /// props: the brute's places under the table between the two moved chairs (tiles (20, 7) and (21, 7)) have no such
    /// line, the gaps around them being narrower than the brute. There, a brute placed at each of these places, told
    /// where the player is, leaves the tile and reaches its room (<see cref="AssertTheyLeaveAndCome"/>). On main
    /// 1181a45 the same places passed only because props were tested on the centre line; the brutes behaved the same.
    /// </summary>
    [Theory]
    [InlineData(null, 9f)]
    [InlineData(null, 10f)]
    [InlineData(null, 14f)]
    [InlineData(Signal, 9f)]
    [InlineData(Signal, 10f)]
    [InlineData(Signal, 14f)]
    public void Around_the_moved_props_every_place_a_body_fits_has_a_way_out(string? mod, float radius)
    {
        ContentDatabase content = Load(mod);
        GameWorld world = GameWorld.Create(content.Levels["demo"], content.Definitions, seed: 1);
        List<RectF> solids = Solids(world.Map);
        var blockers = world.Props.Where(p => (p.Blocking & Blocking.Movement) != 0).Select(p => p.Bounds).ToList();
        int places = 0, inBlockedTiles = 0;
        var narrow = new List<Vector2>();
        foreach (int i in WallProps.Concat(TableChairs))
        {
            RectF box = world.Props[i].Bounds;
            var area = new RectF(box.Left - 24f - radius, box.Top - 24f - radius, box.Width + 48f + 2f * radius, box.Height + 48f + 2f * radius);
            List<RectF> nearSolids = solids.Where(s => Gap(s, area) < radius).ToList();
            List<RectF> nearProps = blockers.Where(b => Gap(b, area) < radius).ToList();
            for (float y = box.Top - 24f; y <= box.Bottom + 24f; y += 1f)
            for (float x = box.Left - 24f; x <= box.Right + 24f; x += 1f)
            {
                var at = new Vector2(x, y);
                // Same side of the walls as the prop, and room for the body.
                if (world.Map.Raycast(box.Center, at, Blocking.Movement, out _)) continue;
                if (nearSolids.Any(s => Distance(at, s) < radius) || nearProps.Any(b => Distance(at, b) < radius)) continue;
                places++;
                (int tx, int ty) = world.Map.TileAt(at);
                if (world.Pathfinder.IsWalkable(tx, ty)) continue;
                inBlockedTiles++;
                Assert.True(HasExit(world, at, 0f), $"{mod ?? "action"}, radius {radius}: a body at {at}, beside {world.Props[i].Definition.Sprite} n° {i}, is shut in for the A*");
                if (HasExit(world, at, radius)) continue;
                Assert.True(radius >= 14f && UnderTheTable.Contains((tx, ty)), $"{mod ?? "action"}, radius {radius}: a body at {at}, beside {world.Props[i].Definition.Sprite} n° {i}, has no straight way out");
                narrow.Add(at);
            }
        }

        Assert.True(places > 5000 && inBlockedTiles > 500, $"{places} places, {inBlockedTiles} in blocked tiles");
        AssertTheyLeaveAndCome(mod, radius, narrow);
    }

    /// <summary>Under the table, between the two moved chairs: the only tiles of the exhaustive check where a body (the brute) may lack a straight way out.</summary>
    private static readonly (int X, int Y)[] UnderTheTable = [(20, 7), (21, 7)];

    /// <summary>
    /// Tiles of the sampled check where a pushed body may end without a straight way out for itself (IA-02A): gaps
    /// narrower than the body, between props or between a prop and a wall. Beside cabinet n° 23 (2, 17), the desk chair
    /// n° 20 (10, 17) (11, 17), the toilet n° 25 (17, 17), the table and its top chairs n° 12-13 (20, 5) (21, 5) or its
    /// bottom chairs n° 10-11 (20, 7) (21, 7), the cabinets n° 32-33 (23, 17) (24, 17) and the wall below them (24, 18).
    /// </summary>
    private static readonly (int X, int Y)[] NarrowGapTiles = [(2, 17), (10, 17), (11, 17), (17, 17), (20, 5), (21, 5), (20, 7), (21, 7), (23, 17), (24, 17), (24, 18)];

    /// <summary>
    /// Places without a straight way out for the body. The A* leaves them through its centre line; this checks what a
    /// body really does there, it does not take that line for a clear one. What it covers, and only that (review R2 of
    /// mengpo1/pain#24): one place per half unit (<see cref="SimulatedPlaces"/>), and at each the run of
    /// <see cref="LeaveAndCome"/>: a thug of that radius, told where the player is at every step, must leave the blocked
    /// tile and reach the player within 5 s. It is not a test of every species on its own: the real-mode tests of
    /// <see cref="BodyWidthTests"/> (T3 and the IA-02/E0 series: nothing forced, the player in view) are.
    /// </summary>
    private static void AssertTheyLeaveAndCome(string? mod, float radius, List<Vector2> places)
    {
        foreach (Vector2 at in SimulatedPlaces(places))
        {
            (Vector2? target, bool left, bool came) = LeaveAndCome(mod, radius, at);
            (int tx, int ty) = ((int)MathF.Floor(at.X / 32f), (int)MathF.Floor(at.Y / 32f));
            Assert.True(target is not null, $"{mod ?? "action"}, radius {radius}: no short A* path out of {at}");
            Assert.True(left && came, $"{mod ?? "action"}, radius {radius}: a thug at {at} (tile ({tx}, {ty})) {(left ? "left its tile but" : "never left its tile and")} did not reach the player at {target}");
        }
    }

    /// <summary>The places that are simulated: one per half unit, the first found.</summary>
    internal static IEnumerable<Vector2> SimulatedPlaces(IEnumerable<Vector2> places) =>
        places.DistinctBy(p => (MathF.Round(p.X * 2f), MathF.Round(p.Y * 2f)));

    /// <summary>
    /// A thug whose radius is set to <paramref name="radius"/>, unarmed, guarding, placed at <paramref name="at"/>; the
    /// unhurtable player stands on a walkable tile of the same room 2 to 4 tiles away, reached by a short A* path (none:
    /// no target). Every step the thug is told where the player is (AlertTo: navigation, not its own perception), for
    /// 5 s at most. Does it leave the blocked tile, and reach the player?
    /// </summary>
    internal static (Vector2? Target, bool Left, bool Came) LeaveAndCome(string? mod, float radius, Vector2 at)
    {
        ContentDatabase content = Load(mod);
        content.Definitions.Rules.Execution.EnemiesCanExecute = false;
        content.Definitions.Actors["thug"].Radius = radius;
        LevelDefinition level = content.Levels["demo"];
        GameWorld probe = GameWorld.Create(level, content.Definitions, seed: 1);
        (int tx, int ty) = probe.Map.TileAt(at);
        var path = new List<Vector2>();
        Vector2? target = null;
        int best = int.MaxValue;
        for (int dy = -4; dy <= 4; dy++)
        for (int dx = -4; dx <= 4; dx++)
        {
            int k = Math.Max(Math.Abs(dx), Math.Abs(dy));
            if (k < 2 || !probe.Pathfinder.IsWalkable(tx + dx, ty + dy)) continue;
            if (!probe.Pathfinder.FindPath(at, probe.Map.TileCenter(tx + dx, ty + dy), path, radius) || path.Count > k + 2) continue;
            if (path.Count * 10 + k < best) { best = path.Count * 10 + k; target = probe.Map.TileCenter(tx + dx, ty + dy); }
        }

        if (target is null) return (null, false, false);
        level.Actors.Clear();
        level.Actors.Add(new LevelActor { Id = "thug", Definition = "thug", Position = at / probe.Map.TileSize - new Vector2(0.5f), WeaponId = LevelBuilder.NoWeapon, Behavior = AiBehavior.Guard });
        level.Player.Position = target.Value / probe.Map.TileSize - new Vector2(0.5f);
        level.Weapons.Clear();
        level.Triggers.Clear();
        GameWorld world = GameWorld.Create(level, content.Definitions, seed: 1, modifier: new ModifierDefinition { Id = "test", DamageTaken = 0f });
        Actor thug = world.Actors.Single(a => a != world.Player);
        thug.Position = thug.PreviousPosition = at;
        bool left = false, came = false;
        for (int s = 1; s <= 5 * 120 && !came; s++)
        {
            thug.Brain!.AlertTo(world.Player);
            world.Step(Dt, new PlayerCommands { AimTarget = target.Value + Vector2.UnitX });
            world.Player.Position = world.Player.PreviousPosition = target.Value;
            (int x, int y) = world.Map.TileAt(thug.Position);
            left |= world.Pathfinder.IsWalkable(x, y);
            came = Vector2.Distance(thug.Position, target.Value) <= thug.Radius + world.Player.Radius + 14f;
        }

        return (target, left, came);
    }

    /// <summary>The player body pushed from every walkable tile centre in 16 directions; where it is after 0.33 s and 0.75 s.</summary>
    internal static List<Vector2> SampledEnds(ContentDatabase content, float radius, out GameWorld world)
    {
        content.Definitions.Actors["player"].Radius = radius;
        LevelDefinition level = content.Levels["demo"];
        level.Actors.Clear();
        level.Actors.Add(new LevelActor { Id = "far", Definition = "thug", Position = new Vector2(-50f, -50f), Behavior = AiBehavior.Dormant, WeaponId = LevelBuilder.NoWeapon });
        world = GameWorld.Create(level, content.Definitions, seed: 1);
        TileMap map = world.Map;
        Actor player = world.Player;
        var ends = new List<Vector2>();
        for (int ty = 0; ty < map.Height; ty++)
        for (int tx = 0; tx < map.Width; tx++)
        {
            if (!world.Pathfinder.IsWalkable(tx, ty)) continue;
            for (int k = 0; k < 16; k++)
            {
                Vector2 direction = Geo.FromAngle(k * MathF.PI / 8f);
                player.Position = player.PreviousPosition = map.TileCenter(tx, ty);
                player.Velocity = Vector2.Zero;
                for (int s = 1; s <= 90; s++)
                {
                    world.Step(Dt, new PlayerCommands { Move = direction, AimTarget = player.Position + direction * 50f });
                    if (s == 40 || s == 90) ends.Add(player.Position);
                }
            }
        }

        return ends;
    }

    /// <summary>
    /// Sampled over the whole level: wherever a pushed body ends in a tile blocked for the grid, it is not shut in.
    /// Everywhere, in Action and in Signal, the A* has a way out (a straight centre line to a walkable neighbour). The
    /// body has a straight way out for itself everywhere but in the gaps narrower than itself listed in
    /// <see cref="NarrowGapTiles"/> (props tested with the whole body since IA-02A, mengpo1/pain#20; on main 1181a45
    /// these places passed because props were tested on the centre line, and only the cabinets n° 32-33 were named, for
    /// Signal). There, a thug placed at each place leaves the tile and reaches its room (<see cref="AssertTheyLeaveAndCome"/>).
    /// </summary>
    [Theory]
    [InlineData(null, 9f)]
    [InlineData(null, 10f)]
    [InlineData(null, 14f)]
    [InlineData(Signal, 9f)]
    [InlineData(Signal, 10f)]
    [InlineData(Signal, 14f)]
    public void No_body_is_shut_in_at_the_sampled_places(string? mod, float radius)
    {
        List<Vector2> ends = SampledEnds(Load(mod), radius, out GameWorld world);
        List<RectF> solids = Solids(world.Map);
        var blockers = world.Props.Where(p => (p.Blocking & Blocking.Movement) != 0).ToList();
        int inBlockedTiles = 0;
        var narrow = new List<Vector2>();
        List<RectF> moved = WallProps.Concat(TableChairs).Select(i => world.Props[i].Bounds).ToList();
        List<RectF> doorways = DoorTiles(world.Level).Select(t => world.Map.TileRect(t.X, t.Y)).ToList();
        foreach (Vector2 at in ends)
        {
            // Beside the moved props, a body overlaps no prop, nor any wall except at a doorway. Elsewhere, as on main,
            // a body pushed into a gap narrower than itself (between a desk and its chair, the table and a top chair, in
            // a doorway against the jambs) may overlap a little: that is the physics of every level, not these props.
            if (moved.Any(m => Distance(at, m) < radius + 24f))
            {
                Assert.True(blockers.All(p => Distance(at, p.Bounds) >= radius - 0.05f), $"overlaps a prop at {at}");
                if (!doorways.Any(d => Distance(at, d) < radius))
                    Assert.True(solids.Where(s => Distance(at, s) < radius + 2f).All(s => Distance(at, s) >= radius - 0.05f), $"overlaps a wall at {at}");
            }

            (int tx, int ty) = world.Map.TileAt(at);
            if (world.Pathfinder.IsWalkable(tx, ty)) continue;
            inBlockedTiles++;
            Assert.True(HasExit(world, at, 0f), $"{mod ?? "action"}, radius {radius}: a body at {at} is shut in for the A*");
            if (HasExit(world, at, radius)) continue;
            Assert.True(NarrowGapTiles.Contains((tx, ty)), $"{mod ?? "action"}, radius {radius}: a body at {at} (tile ({tx}, {ty})) has no straight way out, outside the known narrow gaps");
            narrow.Add(at);
        }

        Assert.True(inBlockedTiles > 1000, $"{inBlockedTiles} sampled places in blocked tiles");
        AssertTheyLeaveAndCome(mod, radius, narrow);
    }

    /// <summary>
    /// A real thug with a bat (behaviour "guard", turned toward the player) and the player standing still: how long
    /// until the thug is within reach of the player. Nothing is scripted: it sees the player and chases. The player
    /// takes no damage and cannot be executed, so the measure is about getting there.
    /// </summary>
    private static (bool Reached, float Time, float Moved) Chase(string? mod, Vector2 thugTile, Vector2 playerTile, float seconds)
    {
        ContentDatabase content = Load(mod);
        content.Definitions.Rules.Execution.EnemiesCanExecute = false;
        LevelDefinition level = content.Levels["demo"];
        Vector2 at = level.ToWorld(thugTile), target = level.ToWorld(playerTile);
        level.Actors.Clear();
        level.Actors.Add(new LevelActor { Id = "thug", Definition = "thug", Position = thugTile, WeaponId = "bat", Behavior = AiBehavior.Guard, FacingDegrees = Geo.ToAngle(target - at) * 180f / MathF.PI });
        level.Player.Position = playerTile;
        level.Weapons.Clear();
        GameWorld world = GameWorld.Create(level, content.Definitions, seed: 1, modifier: new ModifierDefinition { Id = "test", DamageTaken = 0f });
        Actor thug = world.Actors.Single(a => a != world.Player);
        // A place where a body stands on main as now: clear of every prop and wall.
        Assert.All(world.Props, p => Assert.True(Distance(at, p.Bounds) >= thug.Radius - 0.01f, $"the thug starts in {p.Definition.Sprite}"));
        Assert.All(Solids(world.Map), s => Assert.True(Distance(at, s) >= thug.Radius, "the thug starts in a wall"));
        float reach = content.Definitions.Weapons["bat"].Range + world.Player.Radius;
        float moved = 0f;
        for (int s = 1; s <= seconds * 120f; s++)
        {
            world.Step(Dt, new PlayerCommands { AimTarget = world.Player.Position + Vector2.UnitX });
            moved = MathF.Max(moved, Vector2.Distance(thug.Position, at));
            if (Vector2.Distance(thug.Position, world.Player.Position) <= reach) return (true, s * Dt, moved);
        }

        return (false, seconds, moved);
    }

    /// <summary>
    /// The thug seated at the kitchen table, between the two chairs (study pocket P5). On main 37ac6ce it never moved,
    /// from any of the 48 kitchen tiles tried. Now it gets up and comes. Toward 6 tiles of the room, see
    /// <see cref="A_thug_seated_at_the_kitchen_table_no_longer_sticks_to_a_chair"/>.
    /// </summary>
    [Theory]
    [InlineData(null, 16, 3)]
    [InlineData(null, 20, 4)]
    [InlineData(null, 23, 2)]
    [InlineData(null, 24, 9)]
    [InlineData(Signal, 16, 3)]
    [InlineData(Signal, 20, 4)]
    [InlineData(Signal, 23, 2)]
    [InlineData(Signal, 24, 9)]
    public void A_thug_seated_at_the_kitchen_table_gets_up_and_comes(string? mod, int playerX, int playerY)
    {
        (bool reached, float time, float moved) = Chase(mod, new Vector2(20.5f, 7.15625f), new Vector2(playerX, playerY), 4f);

        Assert.True(reached && time < 2f, $"{mod ?? "action"}: the thug moved at most {moved:0.0} units in {time:0.00} s");
    }

    /// <summary>
    /// The limit LEVEL-03B left to mengpo1/pain#15, fixed by IA-02A (mengpo1/pain#20): from the seat, toward these 6 tiles
    /// of the room, the straight-line test saw through the 11.2-unit gap between the table and a chair, too narrow for
    /// the body, and the thug stayed against the chair (on main 1181a45 as on 37ac6ce). The test now sees the body.
    /// </summary>
    [Theory]
    [InlineData(null, 16, 5)]
    [InlineData(null, 16, 6)]
    [InlineData(null, 17, 6)]
    [InlineData(null, 24, 6)]
    [InlineData(null, 25, 5)]
    [InlineData(null, 25, 6)]
    [InlineData(Signal, 16, 5)]
    [InlineData(Signal, 16, 6)]
    [InlineData(Signal, 17, 6)]
    [InlineData(Signal, 24, 6)]
    [InlineData(Signal, 25, 5)]
    [InlineData(Signal, 25, 6)]
    public void A_thug_seated_at_the_kitchen_table_no_longer_sticks_to_a_chair(string? mod, int playerX, int playerY)
    {
        (bool reached, float time, float moved) = Chase(mod, new Vector2(20.5f, 7.15625f), new Vector2(playerX, playerY), 4f);

        Assert.True(reached && time < 2.5f, $"{mod ?? "action"}: the thug moved at most {moved:0.0} units in {time:0.00} s");
    }

    /// <summary>
    /// The thug in the niche between the counter and the stove (study pocket P2). On main 37ac6ce it stood still
    /// whenever the player was not in a straight line (25 of 54 kitchen tiles). Now the niche opens on walkable tiles.
    /// </summary>
    [Theory]
    [InlineData(null, 16, 3)]
    [InlineData(null, 17, 5)]
    [InlineData(null, 24, 5)]
    [InlineData(null, 25, 3)]
    [InlineData(Signal, 16, 3)]
    [InlineData(Signal, 17, 5)]
    [InlineData(Signal, 24, 5)]
    [InlineData(Signal, 25, 3)]
    public void A_thug_in_the_niche_between_the_counter_and_the_stove_comes(string? mod, int playerX, int playerY)
    {
        (bool reached, float time, float moved) = Chase(mod, new Vector2(20.28125f, 0.90625f), new Vector2(playerX, playerY), 4f);

        Assert.True(reached && time < 2f, $"{mod ?? "action"}: the thug moved at most {moved:0.0} units in {time:0.00} s");
    }

    /// <summary>
    /// Beside the chairs under the table (study, category c): on main 37ac6ce the way out the grid gave went through
    /// the 16-unit gap between the table and a chair; the thug slid into the niche and stayed there. Now it walks round.
    /// </summary>
    [Theory]
    [InlineData(null, 20.8375f, 7.415625f)]
    [InlineData(null, 20.2125f, 7.4625f)]
    [InlineData(Signal, 20.8375f, 7.415625f)]
    [InlineData(Signal, 20.2125f, 7.4625f)]
    public void A_thug_beside_the_table_chairs_walks_round_to_the_far_corner(string? mod, float x, float y)
    {
        (bool reached, float time, float moved) = Chase(mod, new Vector2(x, y), new Vector2(16, 1), 4f);

        Assert.True(reached && time < 2.5f, $"{mod ?? "action"}: the thug moved at most {moved:0.0} units in {time:0.00} s");
    }

    /// <summary>
    /// The corner of the hall behind plant n° 22, where the study filmed a thug that never moved: no body fits there
    /// anymore. A body pushed into that corner from the hall, in 16 directions, always ends in the room, clear of the
    /// plant and the walls, with a way out.
    /// </summary>
    [Theory]
    [InlineData(null)]
    [InlineData(Signal)]
    public void No_body_fits_behind_the_hall_plant_anymore(string? mod)
    {
        ContentDatabase content = Load(mod);
        LevelDefinition level = content.Levels["demo"];
        level.Actors.Clear();
        level.Actors.Add(new LevelActor { Id = "far", Definition = "thug", Position = new Vector2(-50f, -50f), Behavior = AiBehavior.Dormant, WeaponId = LevelBuilder.NoWeapon });
        GameWorld world = GameWorld.Create(level, content.Definitions, seed: 1);
        RectF plant = world.Props[22].Bounds;
        Actor player = world.Player;
        foreach ((int tx, int ty) in new[] { (12, 11), (13, 12), (12, 12), (13, 13), (11, 11), (14, 13) })
        for (int k = 0; k < 16; k++)
        {
            Vector2 direction = Geo.FromAngle(k * MathF.PI / 8f);
            player.Position = player.PreviousPosition = world.Map.TileCenter(tx, ty);
            player.Velocity = Vector2.Zero;
            for (int s = 0; s < 90; s++) world.Step(Dt, new PlayerCommands { Move = direction, AimTarget = player.Position + direction * 50f });
            Vector2 at = player.Position;
            // Behind the plant: between it and the right wall, or between it and the top wall. The study's thug stood at (482, 350).
            bool behind = (at.X > plant.Right && at.Y < plant.Bottom) || (at.Y < plant.Top && at.X > plant.Left);
            Assert.False(behind, $"{mod ?? "action"}: a body got behind the plant, at {at}");
            Assert.True(Distance(at, plant) >= player.Radius - 0.05f, $"overlaps the plant at {at}");
            (int x, int y) = world.Map.TileAt(at);
            Assert.True(world.Pathfinder.IsWalkable(x, y) || HasExit(world, at, player.Radius), $"shut in at {at}");
        }
    }

    /// <summary>
    /// The bathtub (study, category c) leaves no room behind it, and no longer reaches into row 14: the tile in front of
    /// the door to the offices is walkable, paths inside the bathroom stay in it (no detour through the door and three
    /// rooms), and the player walks through that door and back.
    /// </summary>
    [Theory]
    [InlineData(null)]
    [InlineData(Signal)]
    public void The_bathroom_is_crossed_inside_it_and_its_door_still_works(string? mod)
    {
        ContentDatabase content = Load(mod);
        GameWorld world = GameWorld.Create(content.Levels["demo"], content.Definitions, seed: 1);
        RectF bathtub = world.Props[Bathtub].Bounds;
        Assert.True(bathtub.Bottom <= 14 * 32f, "the bathtub reaches into row 14");
        Assert.True(world.Pathfinder.IsWalkable(20, 14));

        HashSet<(int X, int Y)> bathroom = Room(world, (17, 15));
        Assert.Contains((20, 14), bathroom);
        var path = new List<Vector2>();
        foreach ((int ax, int ay) in bathroom)
        foreach ((int bx, int by) in bathroom)
        {
            Assert.True(world.Pathfinder.FindPath(world.Map.TileCenter(ax, ay), world.Map.TileCenter(bx, by), path, 10f), $"no way from ({ax}, {ay}) to ({bx}, {by})");
            Assert.All(path, p => Assert.Contains(world.Map.TileAt(p), bathroom));
        }

        // Through the door (21, 14) to the offices, and back.
        Actor player = world.Player;
        player.Position = player.PreviousPosition = world.Map.TileCenter(18, 14);
        Assert.True(Walk(world, [world.Map.TileCenter(20, 14), world.Map.TileCenter(21, 14), world.Map.TileCenter(23, 14)], 3f), $"stuck at {player.Position} on the way out");
        Assert.True(Walk(world, [world.Map.TileCenter(21, 14), world.Map.TileCenter(20, 14), world.Map.TileCenter(18, 15)], 3f), $"stuck at {player.Position} on the way back");
    }

    /// <summary>
    /// Every door of demo is crossed by a short path, from two tiles before it to two tiles after it (4.8 tiles).
    /// On main 37ac6ce the bathroom door (21, 14) was not: the bathtub reached 3.2 units into the tile in front of it,
    /// and the path from the bathroom to the offices went round through three rooms (39.9 tiles). Enemies now take
    /// that door, as the player always could.
    /// </summary>
    [Theory]
    [InlineData(null)]
    [InlineData(Signal)]
    public void Every_door_is_crossed_by_a_short_path(string? mod)
    {
        ContentDatabase content = Load(mod);
        LevelDefinition level = content.Levels["demo"];
        GameWorld world = GameWorld.Create(level, content.Definitions, seed: 1);
        var path = new List<Vector2>();
        HashSet<(int X, int Y)> doors = DoorTiles(level);
        Assert.Equal(7, doors.Count);
        foreach ((int x, int y) in doors)
        {
            // A door in a vertical wall (wall above it) is crossed left to right, else top to bottom.
            bool vertical = world.Map.Blocks(x, y - 1, Blocking.Movement);
            (int X, int Y) a = vertical ? (x - 2, y + 1) : (x + 1, y - 2), b = vertical ? (x + 2, y - 1) : (x - 1, y + 2);
            Vector2 from = world.Map.TileCenter(a.X, a.Y);
            Assert.True(world.Pathfinder.FindPath(from, world.Map.TileCenter(b.X, b.Y), path, 10f), $"no way across the door ({x}, {y})");
            float length = 0f;
            Vector2 previous = from;
            foreach (Vector2 point in path)
            {
                length += Vector2.Distance(previous, point);
                previous = point;
            }

            Assert.True(length <= 5f * 32f, $"the door ({x}, {y}) is crossed by a path of {length / 32f:0.0} tiles");
            Assert.Contains(path, p => world.Map.TileAt(p) == (x, y));
        }
    }

    /// <summary>The player walks the waypoints in turn; true once at the last one within the time.</summary>
    private static bool Walk(GameWorld world, Vector2[] waypoints, float seconds)
    {
        Actor player = world.Player;
        int next = 0;
        for (int s = 0; s < seconds * 120f && next < waypoints.Length; s++)
        {
            if (Vector2.Distance(player.Position, waypoints[next]) < 6f)
            {
                next++;
                continue;
            }

            Vector2 move = Geo.NormalizeOrZero(waypoints[next] - player.Position);
            world.Step(Dt, new PlayerCommands { Move = move, AimTarget = player.Position + move * 50f });
        }

        return next == waypoints.Length;
    }

    /// <summary>
    /// The dumpster leaves no room behind it (12 units from the thin bands, touching the full walls), and the street
    /// stays open: every street tile is reachable from the start, and the player walks into the corner under it.
    /// </summary>
    [Theory]
    [InlineData(null)]
    [InlineData(Signal)]
    public void The_dumpster_leaves_the_street_open(string? mod)
    {
        ContentDatabase content = Load(mod);
        LevelDefinition level = content.Levels["demo"];
        GameWorld world = GameWorld.Create(level, content.Definitions, seed: 1);
        Vector2 start = world.Player.Position;
        HashSet<(int X, int Y)> street = Room(world, world.Map.TileAt(start));
        var path = new List<Vector2>();
        Assert.All(street, t => Assert.True(world.Pathfinder.FindPath(start, world.Map.TileCenter(t.X, t.Y), path, 10f), $"no way to {t}"));
        Assert.Contains((38, 20), street);
        Assert.Contains((36, 19), street);

        Actor player = world.Player;
        player.Position = player.PreviousPosition = world.Map.TileCenter(34, 21);
        Assert.True(Walk(world, [world.Map.TileCenter(36, 20), world.Map.TileCenter(38, 20)], 3f), $"stuck at {player.Position}");
    }

    /// <summary>The level plays as before in every profile: enemies, weapons and patrol legs reachable for a body, starts clear, same objective.</summary>
    [Theory]
    [InlineData(null)]
    [InlineData(Signal)]
    [InlineData(Noct)]
    public void Routes_spawns_and_the_objective_are_unchanged(string? mod)
    {
        ContentDatabase content = Load(mod);
        LevelDefinition level = content.Levels["demo"];
        GameWorld world = GameWorld.Create(level, content.Definitions, seed: 1);
        var path = new List<Vector2>();
        Vector2 start = world.Player.Position;
        int routes = 0;

        foreach (Actor enemy in world.Actors.Where(a => a != world.Player))
        {
            routes++;
            Assert.True(world.Pathfinder.FindPath(start, enemy.Position, path, 10f), $"no way to {enemy.Definition.Id} at {enemy.Position}");
        }

        foreach (LevelWeapon weapon in level.Weapons)
        {
            routes++;
            Assert.True(world.Pathfinder.FindPath(start, level.ToWorld(weapon.Position), path, 10f), $"no way to the {weapon.Definition}");
        }

        foreach (LevelActor actor in level.Actors.Where(a => a.Patrol.Count > 1))
        {
            for (int i = 0; i < actor.Patrol.Count; i++)
            {
                routes++;
                Vector2 from = level.ToWorld(actor.Patrol[i]), to = level.ToWorld(actor.Patrol[(i + 1) % actor.Patrol.Count]);
                Assert.True(world.Pathfinder.FindPath(from, to, path, 10f), $"{actor.Id}: no way from {from} to {to}");
            }
        }

        Assert.Equal(23, routes);
        List<RectF> solids = Solids(world.Map);
        foreach (Actor actor in world.Actors)
        {
            Assert.All(world.Props, p => Assert.True(Distance(actor.Position, p.Bounds) >= actor.Radius, $"{actor.Definition.Id} starts in a prop"));
            Assert.All(solids, s => Assert.True(Distance(actor.Position, s) >= actor.Radius, $"{actor.Definition.Id} starts in a wall"));
        }

        Assert.Equal(8, level.Actors.Count);
        Assert.Equal(2, level.Weapons.Count);
        Assert.Equal(7, world.Doors.Count);
        ObjectiveDefinition objective = Assert.Single(level.Objectives);
        Assert.Equal(ObjectiveType.EliminateAll, objective.Type);
    }
}
