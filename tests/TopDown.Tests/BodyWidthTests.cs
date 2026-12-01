using System.Numerics;
using TopDown.Content;
using TopDown.Core.Ai;
using TopDown.Core.Definitions;
using TopDown.Core.Geometry;
using TopDown.Core.World;
using static TopDown.Tests.TestContent;

namespace TopDown.Tests;

/// <summary>
/// IA-02A (mengpo1/pain#20): a straight move is tested against the solid props with the walker's body, not only its
/// centre line. Contract of <see cref="Physics.CanWalkStraight"/> at the edges, an invariant checked by an independent
/// computation on every offered level, and scenes where a real enemy used to stay stuck (IA-02/E0, mengpo1/pain#15).
/// </summary>
public class BodyWidthTests
{
    /// <summary>The radii of the characters that play the offered levels (Action 9/10/14, Noct 10/11/13, Signal 10/11/15).</summary>
    public static readonly float[] Radii = [9f, 10f, 11f, 13f, 14f, 15f];

    public static TheoryData<float> AllRadii() { var d = new TheoryData<float>(); foreach (float r in Radii) d.Add(r); return d; }

    // A room with one prop of 2 x 1 tiles at tile (6, 3): its box spans x 176..240, y 96..128.
    private static readonly RectF Box = new(176f, 96f, 64f, 32f);

    private static GameWorld RoomWithProp(bool blocks = true)
    {
        LevelDefinition level = Level(Room(16, 9), new Vector2(1, 1));
        level.Props.Add(new LevelProp { Sprite = "prop.crate", Position = new Vector2(6, 3), Size = new Vector2(2, 1), BlocksMovement = blocks });
        GameWorld world = World(level);
        Assert.Equal(Box, world.Props.Single().Bounds);
        return world;
    }

    // ---- Geometry ----------------------------------------------------------------------------------------------

    [Fact]
    public void The_segment_rectangle_distance_is_zero_when_they_touch_or_cross()
    {
        Assert.Equal(0f, Geo.SegmentRectDistanceSquared(new(100, 112), new(300, 112), Box));      // across
        Assert.Equal(0f, Geo.SegmentRectDistanceSquared(new(100, 96), new(300, 96), Box));        // along the top face
        Assert.Equal(0f, Geo.SegmentRectDistanceSquared(new(200, 110), new(210, 112), Box));      // inside
        Assert.Equal(0f, Geo.SegmentRectDistanceSquared(new(176, 96), new(176, 96), Box));        // a corner, null segment
    }

    [Fact]
    public void The_segment_rectangle_distance_measures_faces_corners_and_null_segments()
    {
        Assert.Equal(100f, Geo.SegmentRectDistanceSquared(new(100, 86), new(300, 86), Box), 3);   // 10 above the top face
        Assert.Equal(25f, Geo.SegmentRectDistanceSquared(new(245, 50), new(245, 300), Box), 3);   // 5 right of the right face
        Assert.Equal(200f, Geo.SegmentRectDistanceSquared(new(166, 86), new(166, 86), Box), 3);   // a point 10, 10 off a corner
        // A diagonal passing 7 units off the top left corner: the corner is the closest point.
        Vector2 n = Vector2.Normalize(new Vector2(-1, -1)), t = Vector2.Normalize(new Vector2(1, -1));
        Vector2 p = new Vector2(176, 96) + n * 7f;
        Assert.Equal(49f, Geo.SegmentRectDistanceSquared(p - t * 60f, p + t * 60f, Box), 2);
    }

    [Fact]
    public void The_segment_rectangle_distance_agrees_with_an_independent_search()
    {
        var rng = new Random(20);
        for (int i = 0; i < 5000; i++)
        {
            Vector2 a = new(rng.NextSingle() * 420f, rng.NextSingle() * 230f);
            Vector2 b = rng.Next(10) == 0 ? a : new Vector2(rng.NextSingle() * 420f, rng.NextSingle() * 230f);
            float exact = MathF.Sqrt(Geo.SegmentRectDistanceSquared(a, b, Box));
            float searched = IndependentDistance(a, b, Box);
            Assert.True(MathF.Abs(exact - searched) < 0.01f, $"{a} -> {b}: {exact} against {searched}");
        }
    }

    /// <summary>
    /// The distance from a moving point to a convex box is convex along the segment: a golden-section search finds its
    /// minimum without the production formula (end points against the box, corners against the segment).
    /// </summary>
    internal static float IndependentDistance(Vector2 a, Vector2 b, RectF box)
    {
        float F(float t)
        {
            Vector2 p = a + (b - a) * t;
            float dx = MathF.Max(MathF.Max(box.Left - p.X, 0f), p.X - box.Right);
            float dy = MathF.Max(MathF.Max(box.Top - p.Y, 0f), p.Y - box.Bottom);
            return MathF.Sqrt(dx * dx + dy * dy);
        }

        float lo = 0f, hi = 1f;
        const float G = 0.618034f;
        for (int i = 0; i < 60; i++)
        {
            float m1 = hi - G * (hi - lo), m2 = lo + G * (hi - lo);
            if (F(m1) <= F(m2)) hi = m2; else lo = m1;
        }

        return MathF.Min(F((lo + hi) * 0.5f), MathF.Min(F(0f), F(1f)));
    }

    // ---- Contract of CanWalkStraight against props -----------------------------------------------------------------

    [Fact]
    public void Radius_zero_keeps_the_centre_line_test()
    {
        GameWorld world = RoomWithProp();
        Assert.True(world.Physics.CanWalkStraight(new(100, 95), new(300, 95), 0f));   // one unit above the top face
        Assert.False(world.Physics.CanWalkStraight(new(100, 96), new(300, 96), 0f));  // touching counts, as before
        Assert.False(world.Physics.CanWalkStraight(new(100, 112), new(300, 112), 0f));
    }

    [Theory]
    [MemberData(nameof(AllRadii))]
    public void A_body_may_pass_a_prop_at_exactly_its_radius_as_the_physics_allows(float r)
    {
        GameWorld world = RoomWithProp();
        // Parallel to the top face.
        Assert.True(world.Physics.CanWalkStraight(new(100, 96 - r), new(300, 96 - r), r));
        Assert.True(world.Physics.CanWalkStraight(new(100, 96 - r - 0.02f), new(300, 96 - r - 0.02f), r));
        Assert.False(world.Physics.CanWalkStraight(new(100, 96 - r + 0.02f), new(300, 96 - r + 0.02f), r));
        // A centre line that misses the prop by less than the radius: the body would hit it.
        Assert.False(world.Physics.CanWalkStraight(new(100, 96 - r * 0.5f), new(300, 96 - r * 0.5f), r));
        Assert.True(world.Physics.CanWalkStraight(new(100, 96 - r * 0.5f), new(300, 96 - r * 0.5f), 0f));
    }

    [Theory]
    [MemberData(nameof(AllRadii))]
    public void Corners_count_with_their_distance_to_the_path(float r)
    {
        GameWorld world = RoomWithProp();
        Vector2 n = Vector2.Normalize(new Vector2(-1, -1)), t = Vector2.Normalize(new Vector2(1, -1));
        foreach (Vector2 corner in new Vector2[] { new(176, 96) })
        {
            Vector2 clear = corner + n * (r + 0.05f), close = corner + n * (r - 0.05f);
            Assert.True(world.Physics.CanWalkStraight(clear - t * 40f, clear + t * 40f, r));
            Assert.False(world.Physics.CanWalkStraight(close - t * 40f, close + t * 40f, r));
        }
    }

    [Theory]
    [MemberData(nameof(AllRadii))]
    public void A_body_against_a_prop_may_leave_it_or_slide_along_it_but_not_push_into_it(float r)
    {
        GameWorld world = RoomWithProp();
        Vector2 touching = new(208, 128 + r);              // resting against the bottom face, as ResolveStatic leaves it
        Assert.True(world.Physics.CanWalkStraight(touching, new(208, 220), r));         // away
        Assert.True(world.Physics.CanWalkStraight(touching, new(320, 128 + r), r));     // along
        Assert.False(world.Physics.CanWalkStraight(touching, new(208, 128 + r - 3), r)); // into it

        Vector2 overlapping = new(208, 128 + r - 0.3f);    // a residual overlap after a crowded step
        Assert.True(world.Physics.CanWalkStraight(overlapping, new(208, 220), r));
        Assert.True(world.Physics.CanWalkStraight(overlapping, new(320, 128 + r - 0.3f), r));
        Assert.False(world.Physics.CanWalkStraight(overlapping, new(208, 128 + r - 2f), r));
    }

    [Theory]
    [MemberData(nameof(AllRadii))]
    public void A_destination_too_close_to_a_prop_for_the_body_is_refused(float r)
    {
        GameWorld world = RoomWithProp();
        Assert.True(world.Physics.CanWalkStraight(new(208, 230), new(208, 128 + r), r));         // ends touching
        Assert.False(world.Physics.CanWalkStraight(new(208, 230), new(208, 128 + r - 0.5f), r)); // ends overlapping
    }

    [Theory]
    [MemberData(nameof(AllRadii))]
    public void A_null_move_never_blocks(float r)
    {
        GameWorld world = RoomWithProp();
        Assert.True(world.Physics.CanWalkStraight(new(208, 128 + r + 5), new(208, 128 + r + 5), r));
        Assert.True(world.Physics.CanWalkStraight(new(208, 128 + r - 1), new(208, 128 + r - 1), r));
    }

    [Theory]
    [MemberData(nameof(AllRadii))]
    public void Props_that_do_not_block_movement_are_ignored(float r)
    {
        GameWorld world = RoomWithProp(blocks: false);
        Assert.True(world.Physics.CanWalkStraight(new(100, 112), new(300, 112), r));
        // The line of sight and of fire is not the straight move test: it is unchanged.
        Assert.True(world.Physics.HasLineOfSight(new(100, 112), new(300, 112), Blocking.Movement));
    }

    // ---- T1: invariant on every offered level, checked independently --------------------------------------------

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

    internal static ContentDatabase Load(string profile) => ContentLoader.Load(new ContentLoadOptions
    {
        ContentRoot = Path.Combine(RepositoryRoot, "Content"),
        ModsRoot = Path.Combine(RepositoryRoot, "Mods"),
        EnabledMods = profile switch { "noct" => ["noct_prototype"], "signal" => ["noct_inspired"], _ => [] },
    });

    /// <summary>The levels each profile offers, with the radii of the characters that play them.</summary>
    public static TheoryData<string, string, float> OfferedLevels()
    {
        var data = new TheoryData<string, string, float>();
        foreach (string id in new[] { "first_night", "warehouse", "offices", "arena", "demo" })
            foreach (float r in new[] { 9f, 10f, 14f }) data.Add("action", id, r);
        foreach (string id in new[] { "installation", "noct_demo" })
            foreach (float r in new[] { 10f, 11f, 13f }) data.Add("noct", id, r);
        foreach (string id in new[] { "outpost", "tunnels" })
            foreach (float r in new[] { 10f, 11f, 15f }) data.Add("signal", id, r);
        return data;
    }

    /// <summary>
    /// T1. Every straight move CanWalkStraight accepts between tile centres (up to 6 tiles apart, the reach of the
    /// smoothing and of a direct chase) leaves the body clear of every solid prop, by an independent measure. On main
    /// 1181a45, 0.2 % to 8.3 % of them overlapped a prop (IA-02/E0); none may now.
    /// </summary>
    [Theory]
    [MemberData(nameof(OfferedLevels))]
    public void No_accepted_straight_move_overlaps_a_solid_prop(string profile, string id, float r)
    {
        ContentDatabase content = Load(profile);
        GameWorld world = GameWorld.Create(content.Levels[id], content.Definitions, seed: 1);
        TileMap map = world.Map;
        var props = world.Props.Where(p => p.Definition.BlocksMovement).Select(p => p.Bounds).ToList();
        var tiles = new List<Vector2>();
        for (int y = 0; y < map.Height; y++) for (int x = 0; x < map.Width; x++) if (world.Pathfinder.IsWalkable(x, y)) tiles.Add(map.TileCenter(x, y));
        int accepted = 0, tangent = 0;
        var overlaps = new List<string>();
        for (int i = 0; i < tiles.Count; i++)
            for (int j = i + 1; j < tiles.Count; j++)
            {
                Vector2 a = tiles[i], b = tiles[j];
                if (Vector2.DistanceSquared(a, b) > 36f * 32f * 32f || !world.Physics.CanWalkStraight(a, b, r)) continue;
                accepted++;
                foreach (RectF box in props)
                {
                    // Cheap rejection, then the independent measure.
                    if (MathF.Max(a.X, b.X) + r < box.Left || MathF.Min(a.X, b.X) - r > box.Right || MathF.Max(a.Y, b.Y) + r < box.Top || MathF.Min(a.Y, b.Y) - r > box.Bottom) continue;
                    float clearance = IndependentDistance(a, b, box) - r;
                    if (clearance < -0.02f) overlaps.Add($"{a / 32f - new Vector2(0.5f)} -> {b / 32f - new Vector2(0.5f)} overlaps {box} by {-clearance:0.00}");
                    else if (clearance < 1f) tangent++;
                }
            }

        Assert.True(accepted > 1000, $"{accepted} straight moves accepted");
        Assert.True(overlaps.Count == 0, $"{profile} {id} r={r}: {overlaps.Count} accepted moves overlap a prop, e.g. {string.Join("; ", overlaps.Take(5))}");
    }

    // ---- T2: synthetic scenes ----------------------------------------------------------------------------------

    /// <summary>
    /// T2. Two props 3 units apart, the gap on the centre line of row 3 (as the containers of installation), or one prop
    /// whose edge lies on that line (as the sofa of demo). The centre line passes, no body does. A real enemy facing the
    /// idle player, nothing forced, must go round. On main 1181a45 it pushed into the gap for ever.
    /// </summary>
    [Theory]
    [InlineData("gap", 9f)]
    [InlineData("gap", 10f)]
    [InlineData("gap", 11f)]
    [InlineData("gap", 13f)]
    [InlineData("gap", 14f)]
    [InlineData("gap", 15f)]
    [InlineData("edge", 10f)]
    [InlineData("edge", 14f)]
    public void A_real_enemy_goes_round_a_gap_its_centre_line_fits_through(string shape, float r)
    {
        LevelDefinition level = Level(Room(14, 7), new Vector2(11, 3));
        const float Half = 3f / 2f / 32f; // half of the 3-unit gap, in tiles
        if (shape == "gap")
        {
            level.Props.Add(new LevelProp { Sprite = "prop.crate", Position = new Vector2(6, 3f - Half - 0.45f), Size = new Vector2(1, 0.9f) });
            level.Props.Add(new LevelProp { Sprite = "prop.crate", Position = new Vector2(6, 3f + Half + 0.45f), Size = new Vector2(1, 0.9f) });
        }
        else level.Props.Add(new LevelProp { Sprite = "prop.sofa", Position = new Vector2(6, 2.6f), Size = new Vector2(1.8f, 0.8f) });
        level.Actors.Add(Enemy("brawler", 2, 3, facing: 0f, behavior: AiBehavior.Guard));
        DefinitionSet definitions = Definitions(rules => rules.Execution.EnemiesCanExecute = false);
        definitions.Actors["brawler"].Radius = r;
        GameWorld world = World(level, definitions, new ModifierDefinition { Id = "bench", DamageTaken = 0f });
        Actor enemy = world.Actors.Single(a => a != world.Player);
        Vector2 start = enemy.Position, player = world.Player.Position;

        float reached = Chase(world, enemy, player, 6f);
        Assert.True(reached > 0f, $"{shape} r={r}: the enemy never reached the player (stopped at {enemy.Position / 32f - new Vector2(0.5f)})");
        Assert.True(world.Physics.CanWalkStraight(start, player, 0f), "the centre line passes");
        Assert.False(world.Physics.CanWalkStraight(start, player, r), "the body does not");
    }

    /// <summary>Steps the world with the player idle at <paramref name="player"/>; time at which the enemy is in contact, or 0.</summary>
    internal static float Chase(GameWorld world, Actor enemy, Vector2 player, float seconds)
    {
        for (int s = 1; s <= (int)(seconds / Dt); s++)
        {
            world.Step(Dt, new PlayerCommands { AimTarget = player + Vector2.UnitX });
            world.Player.Position = world.Player.PreviousPosition = player;
            world.Player.Velocity = Vector2.Zero;
            if (Vector2.Distance(enemy.Position, player) <= enemy.Radius + world.Player.Radius + 14f) return s * Dt;
        }

        return 0f;
    }

    // ---- T3: real enemies of demo and installation ---------------------------------------------------------------

    /// <summary>A real enemy facing the idle, unhurtable player, guarding, nothing forced (no AlertTo): it sees and hunts.</summary>
    internal static (float Time, Vector2 End) RealChase(ContentDatabase content, string id, string enemy, Vector2 from, Vector2 to, float seconds)
    {
        LevelDefinition level = Copy(content.Levels[id]);
        level.Actors.Clear();
        level.Actors.Add(new LevelActor
        {
            Id = "hunter", Definition = enemy, Position = from, Behavior = AiBehavior.Guard,
            WeaponId = enemy is "thug" or "guard" or "brute" ? LevelBuilder.NoWeapon : null,
            FacingDegrees = Geo.RadToDeg(Geo.ToAngle(to - from)),
        });
        level.Player.Position = to;
        level.Weapons.Clear();
        level.Triggers.Clear();
        content.Definitions.Rules.Execution.EnemiesCanExecute = false;
        GameWorld world = GameWorld.Create(level, content.Definitions, seed: 1, modifier: new ModifierDefinition { Id = "bench", DamageTaken = 0f });
        Actor hunter = world.Actors.First(a => a != world.Player);
        float t = Chase(world, hunter, world.Player.Position, seconds);
        return (t, hunter.Position / 32f - new Vector2(0.5f));
    }

    internal static LevelDefinition Copy(LevelDefinition level) =>
        System.Text.Json.JsonSerializer.Deserialize<LevelDefinition>(System.Text.Json.JsonSerializer.Serialize(level, TopDown.Content.Json.ContentJson.Options), TopDown.Content.Json.ContentJson.Options)!;

    /// <summary>
    /// T3. Real enemies where IA-02/E0 saw them stay for ever: in demo, the sofa (its edge on the centre line of row 3),
    /// a desk and its chair, a chair and the kitchen table; in installation, the two containers 3.2 units apart.
    /// </summary>
    [Theory]
    [InlineData("action", "demo", "thug", 4, 3, 7, 3)]
    [InlineData("action", "demo", "dog", 2, 3, 8, 3)]
    [InlineData("action", "demo", "brute", 3, 3, 8, 3)]
    [InlineData("action", "demo", "thug", 12, 16, 6, 16)]
    [InlineData("action", "demo", "dog", 19, 6, 24, 3)]
    [InlineData("noct", "installation", "leaper", 2, 11, 5, 11)]
    [InlineData("noct", "installation", "scavenger", 6, 11, 2, 11)]
    [InlineData("noct", "installation", "watcher", 1, 11, 5, 11)]
    public void Real_enemies_reach_the_player_past_the_props_they_used_to_stick_to(string profile, string id, string enemy, int ax, int ay, int bx, int by)
    {
        (float time, Vector2 end) = RealChase(Load(profile), id, enemy, new Vector2(ax, ay), new Vector2(bx, by), 6f);
        Assert.True(time > 0f, $"{id}: {enemy} from ({ax},{ay}) never reached the player at ({bx},{by}), stopped at {end}");
    }

    // ---- The IA-02/E0 series, replayed with their exact denominators -------------------------------------------

    public static TheoryData<string, string, float> E0Series()
    {
        var d = new TheoryData<string, string, float>();
        foreach (var g in E0Moves().GroupBy(m => (m.Profile, m.Level, m.Radius))) if (g.Key.Level != "offices") d.Add(g.Key.Profile, g.Key.Level, g.Key.Radius);
        return d;
    }

    internal static List<(string Profile, string Level, float Radius, Vector2 From, Vector2 To, string Prop)> E0Moves() =>
        File.ReadAllLines(Path.Combine(RepositoryRoot, "tests", "TopDown.Tests", "Data", "ia02a_e0_blocked_moves.txt"))
            .Where(l => l.Length > 0 && l[0] != '#').Select(l => l.Split(' '))
            .Select(f => (f[0], f[1], float.Parse(f[2], System.Globalization.CultureInfo.InvariantCulture),
                new Vector2(int.Parse(f[3]), int.Parse(f[4])), new Vector2(int.Parse(f[5]), int.Parse(f[6])), f[7])).ToList();

    public static string EnemyFor(string profile, float r) => (profile, r) switch
    {
        (_, 9f) => "dog", ("noct", 10f) => "leaper", (_, 10f) => "thug", ("noct", 11f) => "scavenger", (_, 11f) => "husk",
        ("noct", 13f) => "watcher", (_, 14f) => "brute", (_, 15f) => "stalker", _ => throw new ArgumentException($"{profile} {r}"),
    };

    /// <summary>
    /// The straight moves of IA-02/E0 where a body stopped (demo 60/60/60, installation 56/62/108, noct_demo 6/6/6),
    /// replayed with a real enemy of that radius, nothing forced, the player in view. On main 1181a45: demo 52, 48 and 41,
    /// installation 44, 44 and 34 never reached the player in 10 s. offices (1 move) is apart: an open door against a
    /// table holds that enemy (LEVEL-04), not this test.
    /// </summary>
    [Theory]
    [MemberData(nameof(E0Series))]
    public void Every_E0_blocked_move_is_now_completed_by_a_real_enemy(string profile, string id, float r)
    {
        var moves = E0Moves().Where(m => m.Profile == profile && m.Level == id && m.Radius == r).ToList();
        int expected = (id, r) switch { ("demo", _) => 60, ("installation", 10f) => 56, ("installation", 11f) => 62, ("installation", 13f) => 108, ("noct_demo", _) => 6, _ => -1 };
        Assert.Equal(expected, moves.Count);
        string enemy = EnemyFor(profile, r);
        var never = moves.Select(m => (m, RealChase(Load(profile), id, enemy, m.From, m.To, 10f))).Where(x => x.Item2.Time <= 0f).Select(x => $"{x.m.From}->{x.m.To} ({x.m.Prop}) stops at {x.Item2.End}").ToList();
        Assert.True(never.Count == 0, $"{id} r={r} ({enemy}): {never.Count}/{moves.Count} never reached: {string.Join("; ", never.Take(5))}");
    }
}
