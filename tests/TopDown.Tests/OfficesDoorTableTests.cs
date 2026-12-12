using System.Numerics;
using TopDown.Content;
using TopDown.Core.Definitions;
using TopDown.Core.Geometry;
using TopDown.Core.World;

namespace TopDown.Tests;

/// <summary>
/// LEVEL-04 (mengpo1/pain#21, IA-02/E0 finding A12, decision D3 = A). In <c>offices</c>, the doors of the wall of row 13
/// at columns 14, 24 and 28 open just under tables of row 11. An enemy going north pushes the leaf to its stop at -90°,
/// where it stands up to y = 12.0, 16 units from the table (its lower edge at 11.5): the enemy, past the door, cannot get
/// round the leaf toward the west, and that leaf no longer yields. The six tables of row 11 now stand half a tile higher,
/// at y = 10.5 (x, size, rotation and sprite unchanged): 32 units remain between table and leaf. No engine, AI or door
/// change. These tests check the layout, the passage, overlaps, circulation and objectives, then T5 of the study (one
/// alert, then the AI alone: no enemy held between a leaf and a table), the three doors replayed both ways in each state,
/// and the offices bench. The witnesses put the tables back at y = 11 to show that the same checks see the trap there.
/// </summary>
public class OfficesDoorTableTests
{
    private const float Dt = 1f / 120f;

    /// <summary>The radii of the enemies of the action pack: dog, thug, brute.</summary>
    public static readonly float[] Radii = [9f, 10f, 14f];

    /// <summary>The six tables of row 11 (tiles): their x, their row before (main bdfffd0) and their row now.</summary>
    internal static readonly float[] TableX = [13.5f, 18.5f, 23.5f, 28.5f, 33.5f, 38.5f];
    internal const float RowBefore = 11f;
    internal const float RowAfter = 10.5f;

    /// <summary>The doors of the wall of row 13 under these tables (tile columns).</summary>
    internal static readonly int[] DoorX = [14, 24, 28];
    internal const int WallRow = 13;

    internal static ContentDatabase Load() => BodyWidthTests.Load("action");

    private static Vector2 Tile(Vector2 world) => world / 32f - new Vector2(0.5f);

    /// <summary>The six tables of row 11, wherever they stand (row 11 or 10.5).</summary>
    private static List<LevelProp> RowTables(LevelDefinition level) =>
        level.Props.Where(p => p.Sprite == "prop.table" && TableX.Contains(p.Position.X) && (p.Position.Y == RowBefore || p.Position.Y == RowAfter)).ToList();

    /// <summary>A copy of the level with the six tables of row 11 at <paramref name="row"/>.</summary>
    internal static LevelDefinition TablesAt(LevelDefinition level, float row)
    {
        LevelDefinition copy = BodyWidthTests.Copy(level);
        List<LevelProp> tables = RowTables(copy);
        Assert.Equal(6, tables.Count);
        foreach (LevelProp p in tables) p.Position = new Vector2(p.Position.X, row);
        return copy;
    }

    /// <summary>Witness: the level as on main bdfffd0, the six tables back at y = 11.</summary>
    internal static LevelDefinition TablesBack(LevelDefinition level) => TablesAt(level, RowBefore);

    private static GameWorld Build(LevelDefinition level, ContentDatabase content) => GameWorld.Create(level, content.Definitions, seed: 1);

    /// <summary>The door drawn at tile (x, 13).</summary>
    internal static Door DoorAt(GameWorld world, int x) =>
        Assert.Single(world.Doors, d => world.Map.TileAt(d.Hinge + Geo.FromAngle(d.ClosedAngle) * (d.Length * 0.5f)) == (x, WallRow));

    private static float Distance(Vector2 point, RectF rect) => Vector2.Distance(point, Geo.ClosestPointOnRect(point, rect));

    // ---- Layout ---------------------------------------------------------------------------------------------------

    [Fact]
    public void The_six_tables_of_row_11_stand_half_a_tile_higher_and_are_otherwise_unchanged()
    {
        LevelDefinition level = Load().Levels["offices"];
        List<LevelProp> tables = RowTables(level);

        Assert.Equal(6, tables.Count);
        Assert.Equal(TableX, tables.Select(p => p.Position.X).Order());
        Assert.All(tables, p =>
        {
            Assert.Equal(RowAfter, p.Position.Y);
            Assert.Equal(new Vector2(2f, 1f), p.Size);
            Assert.Equal(0f, p.RotationDegrees);
            Assert.True(p.BlocksMovement);
            Assert.False(p.BlocksProjectiles);
            Assert.False(p.BlocksVision);
        });
        Assert.DoesNotContain(level.Props, p => p.Position.Y == RowBefore && p.Sprite == "prop.table");
        // The other tables of the open office (rows 3 and 7) and of the meeting rooms (row 17) are where they were.
        Assert.Equal(14, level.Props.Count(p => p.Sprite == "prop.table" && p.Position.Y is 3f or 7f or 17f));
        Assert.Equal(22, level.Props.Count);
    }

    public static TheoryData<int> Doors() { var d = new TheoryData<int>(); foreach (int x in DoorX) d.Add(x); return d; }

    /// <summary>
    /// The leaf of each door at its northern stop ends 32 units below its table (16 before). Less the leaf's
    /// half-thickness, the passage (29 units) is wider than the widest enemy of the pack (the brute, 28); before, it
    /// (13 units) was narrower than the smallest (the dog, 18).
    /// </summary>
    [Theory]
    [MemberData(nameof(Doors))]
    public void An_open_leaf_ends_32_units_below_its_table(int x)
    {
        ContentDatabase content = Load();
        foreach ((LevelDefinition level, bool now) in new[] { (content.Levels["offices"], true), (TablesBack(content.Levels["offices"]), false) })
        {
            GameWorld world = Build(level, content);
            Door door = DoorAt(world, x);
            door.Angle = -MathF.PI / 2f;
            Prop table = world.Props.Where(p => p.Definition.Sprite == "prop.table").MinBy(p => Distance(door.Tip, p.Bounds))!;
            float gap = Distance(door.Tip, table.Bounds);

            Assert.True(RowTables(level).Contains(table.Definition), $"door {x}: nearest table {table.Definition.Position}");
            Assert.Equal(now ? 32f : 16f, gap, 3);
            if (now) Assert.True(gap - door.HalfThickness >= 2f * Radii.Max(), $"door {x}: {gap - door.HalfThickness} units for the brute");
            else Assert.True(gap - door.HalfThickness < 2f * Radii.Min(), $"door {x}: {gap - door.HalfThickness} units let the dog by");
            // Leaf open to the south: no table within reach.
            door.Angle = MathF.PI / 2f;
            Assert.All(world.Props, p => Assert.True(Distance(door.Tip, p.Bounds) >= 32f));
        }
    }

    /// <summary>No moved table touches a wall, another prop, the sweep of a door, a starting actor, a pickup or the exit.</summary>
    [Fact]
    public void No_moved_table_overlaps_anything()
    {
        ContentDatabase content = Load();
        LevelDefinition level = content.Levels["offices"];
        GameWorld world = Build(level, content);
        List<Prop> moved = world.Props.Where(p => RowTables(level).Contains(p.Definition)).ToList();
        Assert.Equal(6, moved.Count);
        var solids = new List<RectF>();
        for (int y = 0; y < world.Map.Height; y++) for (int x = 0; x < world.Map.Width; x++) solids.AddRange(world.Map.Solids(x, y));

        foreach (Prop table in moved)
        {
            string at = table.Definition.Position.ToString();
            Assert.All(world.Props.Where(p => p != table), p => Assert.False(p.Bounds.Intersects(table.Bounds), $"{at} overlaps {p.Definition.Sprite} {p.Definition.Position}"));
            Assert.All(solids, s => Assert.False(s.Intersects(table.Bounds), $"{at} overlaps a wall"));
            Assert.All(world.Doors, d => Assert.True(Distance(d.Hinge, table.Bounds) >= d.Length + d.HalfThickness, $"{at} in the sweep of the door at {Tile(d.Hinge)}"));
            Assert.All(world.Actors, a => Assert.True(Distance(a.Position, table.Bounds) >= a.Radius, $"{at} over {a.Definition.Id} at {Tile(a.Position)}"));
            foreach (LevelActor a in level.Actors)
                foreach (Vector2 point in a.Patrol)
                    Assert.True(Distance(level.ToWorld(point), table.Bounds) >= 16f, $"{at} on the patrol of {a.Id}");
            Assert.All(level.Items, i => Assert.True(Distance(level.ToWorld(i.Position), table.Bounds) >= 16f, $"{at} over {i.Id}"));
            Assert.All(level.Weapons, w => Assert.True(Distance(level.ToWorld(w.Position), table.Bounds) >= 16f, $"{at} over {w.Definition}"));
            Assert.All(world.Zones.Values, z => Assert.False(z.Intersects(table.Bounds), $"{at} in a zone"));
        }
    }

    public static TheoryData<float> AllRadii() { var d = new TheoryData<float>(); foreach (float r in Radii) d.Add(r); return d; }

    private static float PathLength(GameWorld world, Vector2 from, Vector2 to, float r)
    {
        var path = new List<Vector2>();
        if (!world.Pathfinder.FindPath(from, to, path, r)) return float.PositiveInfinity;
        float length = 0f;
        Vector2 at = from;
        foreach (Vector2 p in path) { length += Vector2.Distance(at, p); at = p; }
        return length;
    }

    /// <summary>
    /// The grid only loses the 12 tiles of row 10 the tables now cover; from the player's start, every walkable tile,
    /// the briefcase, the exit, each enemy and each patrol point are still reached, by paths at most one tile longer.
    /// </summary>
    [Theory]
    [MemberData(nameof(AllRadii))]
    public void Circulation_and_objectives_are_kept(float r)
    {
        ContentDatabase content = Load();
        LevelDefinition level = content.Levels["offices"];
        GameWorld now = Build(level, content), before = Build(TablesBack(level), content);
        var walkableNow = new HashSet<(int, int)>();
        var walkableBefore = new HashSet<(int, int)>();
        for (int y = 0; y < now.Map.Height; y++)
            for (int x = 0; x < now.Map.Width; x++)
            {
                if (now.Pathfinder.IsWalkable(x, y)) walkableNow.Add((x, y));
                if (before.Pathfinder.IsWalkable(x, y)) walkableBefore.Add((x, y));
            }

        var covered = TableX.SelectMany(x => new[] { ((int)(x - 0.5f), 10), ((int)(x + 0.5f), 10) }).ToHashSet();
        Assert.Equal(12, covered.Count);
        Assert.Equal(walkableBefore.Except(covered).Order(), walkableNow.Order());

        Vector2 start = now.Player.Position;
        Assert.All(walkableNow, t => Assert.True(float.IsFinite(PathLength(now, start, now.Map.TileCenter(t.Item1, t.Item2), r)), $"r={r}: tile {t} unreachable"));

        LevelZone exit = level.Zones["exit"];
        var goals = new List<(string Name, Vector2 At)>
        {
            ("exit", new Vector2((exit.X + exit.Width / 2f) * level.TileSize, (exit.Y + exit.Height / 2f) * level.TileSize)),
        };
        goals.AddRange(level.Items.Select(i => (i.Id ?? "item", level.ToWorld(i.Position))));
        goals.AddRange(level.Actors.Select(a => (a.Id ?? a.Definition, level.ToWorld(a.Position))));
        goals.AddRange(level.Actors.SelectMany(a => a.Patrol.Select((p, k) => ($"{a.Id} patrol {k}", level.ToWorld(p)))));
        foreach ((string name, Vector2 at) in goals)
        {
            float after = PathLength(now, start, at, r), was = PathLength(before, start, at, r);
            Assert.True(float.IsFinite(after), $"r={r}: no way to {name}");
            Assert.True(after <= was + 32f, $"r={r}: the way to {name} grew from {was:0.0} to {after:0.0}");
        }
    }

    /// <summary>
    /// The level as it plays: in 60 s, the thug patrolling along row 9 (between row 7 and the moved tables) reaches both
    /// ends of its patrol, and no enemy overlaps a solid prop at any step.
    /// </summary>
    [Fact]
    public void The_patrol_between_the_tables_still_goes_end_to_end()
    {
        ContentDatabase content = Load();
        LevelDefinition level = BodyWidthTests.Copy(content.Levels["offices"]);
        GameWorld world = Build(level, content);
        Actor thug = world.Actors.Single(a => a.Definition.Id == "thug" && Tile(a.Position) == new Vector2(30, 9));
        Vector2 east = level.ToWorld(new Vector2(41, 9)), west = level.ToWorld(new Vector2(11, 9));
        bool reachedEast = false, reachedWest = false;
        for (int s = 0; s < (int)(60f / Dt); s++)
        {
            world.Step(Dt, new PlayerCommands { AimTarget = world.Player.Position + Vector2.UnitY });
            reachedEast |= Vector2.Distance(thug.Position, east) < 24f;
            reachedWest |= Vector2.Distance(thug.Position, west) < 24f;
            foreach (Actor a in world.Actors.Where(a => a != world.Player && a.IsAlive))
                Assert.All(world.Props.Where(p => p.Definition.BlocksMovement), p => Assert.True(Distance(a.Position, p.Bounds) >= a.Radius - 0.5f, $"{a.Definition.Id} in {p.Definition.Sprite} {p.Definition.Position} at {Tile(a.Position)}"));
        }

        Assert.True(reachedEast && reachedWest, $"patrol: east {reachedEast}, west {reachedWest}");
    }

    /// <summary>
    /// The player too: from the meeting room, it walks north through each door (the leaf swings to its northern stop),
    /// then west under the tables, and gets well past the leaf. With the tables at y = 11 it stopped against the leaf.
    /// </summary>
    [Theory]
    [MemberData(nameof(Doors))]
    public void The_player_crosses_each_door_northward_and_turns_west_under_the_tables(int x)
    {
        ContentDatabase content = Load();
        LevelDefinition level = BodyWidthTests.Copy(content.Levels["offices"]);
        level.Actors.Clear();
        level.Actors.Add(new LevelActor { Id = "far", Definition = "thug", Position = new Vector2(40, 26), Behavior = AiBehavior.Dormant, WeaponId = LevelBuilder.NoWeapon });
        level.Triggers.Clear();
        level.Player.Position = new Vector2(x, 15);
        GameWorld world = Build(level, content);
        Actor player = world.Player;
        Door door = DoorAt(world, x);

        for (int s = 0; s < (int)(1.2f / Dt); s++) world.Step(Dt, new PlayerCommands { Move = -Vector2.UnitY, AimTarget = player.Position - Vector2.UnitY * 50f });
        Assert.True(door.Angle <= -Geo.DegToRad(80f), $"door {x}: leaf at {Geo.RadToDeg(door.Angle):0}°");
        Assert.True(Tile(player.Position).Y < 12f, $"door {x}: still in the doorway at {Tile(player.Position)}");
        for (int s = 0; s < (int)(1.5f / Dt); s++) world.Step(Dt, new PlayerCommands { Move = -Vector2.UnitX, AimTarget = player.Position - Vector2.UnitX * 50f });

        Assert.True(Tile(player.Position).X < Tile(door.Hinge).X - 2f, $"door {x}: the player stopped at {Tile(player.Position)}, the leaf at {Tile(door.Hinge)}");
    }

    // ---- T5: one alert, then the AI alone -------------------------------------------------------------------------

    internal enum Outcome { Reached, Trapped, Other }

    internal sealed record Run(Outcome Outcome, float Time, Vector2 End, string Detail);

    /// <summary>
    /// One enemy and the idle, unhurtable player, in a copy of <paramref name="level"/>. By default one alert at the start,
    /// then nothing forced (T5); <paramref name="alertEveryStep"/>: told where the player is every step (the navigation
    /// mode of the bench); <paramref name="alertOnce"/> false and no alert at all: the real mode, where it must see the
    /// player. <paramref name="leaf"/> opens the door at tile (X, 13) to that angle beforehand.
    /// </summary>
    internal static Run Hunt(ContentDatabase content, LevelDefinition level, string enemy, Vector2 from, Vector2 to, float seconds,
        bool alertEveryStep = false, bool alertOnce = true, (int X, float Degrees)? leaf = null)
    {
        level = BodyWidthTests.Copy(level);
        level.Actors.Clear();
        level.Actors.Add(new LevelActor
        {
            Id = "hunter", Definition = enemy, Position = from, Behavior = AiBehavior.Guard,
            WeaponId = enemy is "thug" or "guard" or "brute" ? LevelBuilder.NoWeapon : null,
            FacingDegrees = Geo.RadToDeg(Geo.ToAngle(to - from)),
        });
        level.Player.Position = to;
        level.Weapons.Clear();
        level.Items.Clear();
        level.Triggers.Clear();
        content.Definitions.Rules.Execution.EnemiesCanExecute = false;
        GameWorld world = GameWorld.Create(level, content.Definitions, seed: 1, modifier: new ModifierDefinition { Id = "bench", DamageTaken = 0f });
        if (leaf is { } l)
        {
            Door door = DoorAt(world, l.X);
            door.Angle = door.PreviousAngle = Geo.DegToRad(l.Degrees);
        }

        return Hunt(world, world.Actors.First(a => a != world.Player), world.Player.Position, seconds, alertEveryStep, alertOnce);
    }

    /// <summary>
    /// Steps the world until the enemy reaches the player or the time runs out. Trapped: it stayed within 2 units for
    /// 3 s while touching an open leaf (80° or more) and a table.
    /// </summary>
    internal static Run Hunt(GameWorld world, Actor hunter, Vector2 player, float seconds, bool alertEveryStep, bool alertOnce)
    {
        if (alertOnce || alertEveryStep) hunter.Brain!.AlertTo(world.Player);
        Vector2 still = hunter.Position;
        float stillSince = 0f;
        float maxAway = 0f;
        Vector2 start = hunter.Position;
        for (int s = 1; s <= (int)(seconds / Dt); s++)
        {
            if (alertEveryStep) hunter.Brain!.AlertTo(world.Player);
            world.Step(Dt, new PlayerCommands { AimTarget = player + Vector2.UnitX });
            world.Player.Position = world.Player.PreviousPosition = player;
            world.Player.Velocity = Vector2.Zero;
            float t = s * Dt;
            maxAway = MathF.Max(maxAway, Vector2.Distance(hunter.Position, start));
            if (Vector2.Distance(hunter.Position, player) <= hunter.Radius + world.Player.Radius + 14f) return new(Outcome.Reached, t, Tile(hunter.Position), "");

            (Door? door, Prop? table) = Contacts(world, hunter);
            if (door is null || table is null || Vector2.Distance(hunter.Position, still) > 2f)
            {
                still = hunter.Position;
                stillSince = t;
            }
            else if (t - stillSince >= 3f)
                return new(Outcome.Trapped, t, Tile(hunter.Position), $"held from {stillSince:0.00} s by the leaf of {Tile(door.Hinge)} and the table {table.Definition.Position}");
        }

        return new(Outcome.Other, seconds, Tile(hunter.Position), $"max {maxAway / 32f:0.0} tiles from its start");
    }

    /// <summary>The open leaf and the table the body touches (within 1 unit), if any.</summary>
    internal static (Door? Door, Prop? Table) Contacts(GameWorld world, Actor body)
    {
        Vector2 p = body.Position;
        Door? door = world.Doors.FirstOrDefault(d => !d.Locked && MathF.Abs(d.Angle) >= Geo.DegToRad(80f)
            && Vector2.Distance(p, Geo.ClosestPointOnSegment(p, d.Hinge, d.Tip)) <= body.Radius + d.HalfThickness + 1f);
        Prop? table = world.Props.FirstOrDefault(t => t.Definition.Sprite == "prop.table" && Distance(p, t.Bounds) <= body.Radius + 1f);
        return (door, table);
    }

    /// <summary>
    /// The 40 trials of a radius: from a tile of the meeting rooms (rows 14 to 20), south of the wall of row 13, to the
    /// player in row 12 north of it, under the tables (columns 10 to 33), at least 3 tiles apart; fixed seed.
    /// </summary>
    internal static List<(Vector2 From, Vector2 To)> Trials(float r)
    {
        ContentDatabase content = Load();
        GameWorld world = Build(content.Levels["offices"], content);
        var starts = new List<Vector2>();
        var targets = new List<Vector2>();
        for (int y = 14; y <= 20; y++) for (int x = 10; x <= 33; x++) if (world.Pathfinder.IsWalkable(x, y)) starts.Add(new(x, y));
        for (int x = 10; x <= 33; x++) if (world.Pathfinder.IsWalkable(x, 12)) targets.Add(new(x, 12));
        var rng = new Random(5000 + (int)r);
        var trials = new List<(Vector2, Vector2)>();
        while (trials.Count < 40)
        {
            Vector2 a = starts[rng.Next(starts.Count)], b = targets[rng.Next(targets.Count)];
            if (Vector2.Distance(a, b) >= 3f) trials.Add((a, b));
        }

        return trials;
    }

    /// <summary>
    /// T5. One alert, then the AI alone, 40 trials per radius from south to north of the wall of row 13: no enemy is held
    /// between a leaf and a table. On main bdfffd0 (tables at y = 11): 13, 5 and 15 of 40 held (radii 9, 10, 14).
    /// </summary>
    [Theory]
    [MemberData(nameof(AllRadii))]
    public void T5_one_alert_then_the_AI_alone_no_enemy_is_held_between_a_leaf_and_a_table(float r)
    {
        ContentDatabase content = Load();
        string enemy = BodyWidthTests.EnemyFor("action", r);
        var runs = Trials(r).Select(t => (t, Run: Hunt(content, content.Levels["offices"], enemy, t.From, t.To, 20f))).ToList();
        var held = runs.Where(x => x.Run.Outcome == Outcome.Trapped).Select(x => $"{x.t.From}->{x.t.To}: {x.Run.Detail}").ToList();

        Assert.Equal(40, runs.Count);
        Assert.True(held.Count == 0,
            $"r={r} ({enemy}): {held.Count}/40 held, {runs.Count(x => x.Run.Outcome == Outcome.Reached)} reached: {string.Join("; ", held.Take(5))}");
    }

    /// <summary>The door replays: start (S, row 15 under the door) or (N, row 12, 3 tiles west, on the side of the hinge).</summary>
    public static TheoryData<int, string, string, float> DoorReplays()
    {
        var d = new TheoryData<int, string, string, float>();
        foreach (int x in DoorX)
            foreach (string way in new[] { "north", "south" })
                foreach (string state in new[] { "closed", "open north", "open south" })
                    foreach (float r in Radii)
                        d.Add(x, way, state, r);
        return d;
    }

    internal static (Vector2 From, Vector2 To, float? Degrees) Replay(int x, string way, string state)
    {
        Vector2 south = new(x, 15), north = new(x - 3, 12);
        float? degrees = state switch { "closed" => null, "open north" => -90f, "open south" => 90f, _ => throw new ArgumentException(state) };
        return way == "north" ? (south, north, degrees) : (north, south, degrees);
    }

    /// <summary>
    /// T5, each door replayed: (14, 13), (24, 13) and (28, 13), crossed northward (then west, along the tables) and
    /// southward (coming from the west under the tables), the leaf closed or at either stop: one alert, then the AI alone,
    /// the enemy reaches the player within 20 s and is never held between leaf and table.
    /// </summary>
    [Theory]
    [MemberData(nameof(DoorReplays))]
    public void T5_each_door_under_a_table_lets_an_enemy_by_both_ways_in_every_state(int x, string way, string state, float r)
    {
        ContentDatabase content = Load();
        (Vector2 from, Vector2 to, float? degrees) = Replay(x, way, state);
        Run run = Hunt(content, content.Levels["offices"], BodyWidthTests.EnemyFor("action", r), from, to, 20f, leaf: degrees is { } d ? (x, d) : null);

        Assert.True(run.Outcome == Outcome.Reached, $"door {x} {way}, {state}, r={r}: {run.Outcome} at {run.End} {run.Detail}");
    }

    /// <summary>Witness: with the tables back at y = 11, the same replay holds the enemy at each of the three doors.</summary>
    [Theory]
    [MemberData(nameof(Doors))]
    public void Witness_with_the_tables_back_the_replay_holds_the_enemy(int x)
    {
        ContentDatabase content = Load();
        (Vector2 from, Vector2 to, _) = Replay(x, "north", "closed");
        Run run = Hunt(content, TablesBack(content.Levels["offices"]), "thug", from, to, 20f);

        Assert.Equal(Outcome.Trapped, run.Outcome);
    }

    // ---- Bench ----------------------------------------------------------------------------------------------------

    /// <summary>
    /// The offices bench: 60 random chases per radius (seed 1000 + r and distance of 96 units or more, as the IA-02A
    /// bench), between tiles walkable with the tables at either row, so that the pairs are the same before and after.
    /// </summary>
    internal static List<(Vector2 A, Vector2 B)> BenchPairs(float r)
    {
        ContentDatabase content = Load();
        GameWorld now = Build(TablesAt(content.Levels["offices"], RowAfter), content), before = Build(TablesBack(content.Levels["offices"]), content);
        var tiles = new List<Vector2>();
        for (int y = 0; y < now.Map.Height; y++)
            for (int x = 0; x < now.Map.Width; x++)
                if (now.Pathfinder.IsWalkable(x, y) && before.Pathfinder.IsWalkable(x, y)) tiles.Add(now.Map.TileCenter(x, y));
        var rng = new Random(1000 + (int)r);
        var pairs = new List<(Vector2, Vector2)>();
        while (pairs.Count < 60)
        {
            Vector2 a = tiles[rng.Next(tiles.Count)], b = tiles[rng.Next(tiles.Count)];
            if (Vector2.Distance(a, b) >= 96f) pairs.Add((a, b));
        }

        return pairs;
    }

    /// <summary>
    /// The offices bench, navigation mode (told where the player is every step), 15 s: no chase is held between a leaf and
    /// a table, and every one arrives. On main bdfffd0: 8, 6 and 4 of 60 held (radii 9, 10, 14), the only ones that did
    /// not arrive.
    /// </summary>
    [Theory]
    [MemberData(nameof(AllRadii))]
    public void The_offices_bench_has_no_chase_held_by_a_leaf_and_a_table(float r)
    {
        ContentDatabase content = Load();
        string enemy = BodyWidthTests.EnemyFor("action", r);
        var runs = BenchPairs(r).Select(p => (p, Run: Hunt(content, content.Levels["offices"], enemy, Tile(p.A), Tile(p.B), 15f, alertEveryStep: true))).ToList();
        var held = runs.Where(x => x.Run.Outcome == Outcome.Trapped).Select(x => $"{Tile(x.p.A)}->{Tile(x.p.B)}: {x.Run.Detail}").ToList();
        var other = runs.Where(x => x.Run.Outcome == Outcome.Other).Select(x => $"{Tile(x.p.A)}->{Tile(x.p.B)}: {x.Run.End} {x.Run.Detail}").ToList();

        Assert.True(held.Count == 0, $"r={r}: {held.Count}/60 held: {string.Join("; ", held.Take(5))}");
        Assert.True(other.Count == 0, $"r={r}: {other.Count}/60 not arrived: {string.Join("; ", other.Take(5))}");
    }
}
