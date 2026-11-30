using System.Numerics;
using TopDown.Content;
using TopDown.Core.Ai;
using TopDown.Core.Definitions;
using TopDown.Core.Geometry;
using TopDown.Core.World;
using static TopDown.Tests.TestContent;

namespace TopDown.Tests;

/// <summary>
/// Enemy navigation around thin walls (IA-01). A character pressed against a thin wall has its centre in
/// the open part of the wall's tile, a tile the grid marks as blocked and that touches both sides of the
/// band. Paths must leave such a tile, and end next to it, on the character's side: never through the
/// band, a corner, a prop or a locked door.
/// </summary>
public class ThinWallNavigationTests
{
    private const float Band = 8f;
    private const float Margin = (Tile - Band) / 2f; // 12
    private const float Radius = 10f;

    /// <summary>'.' floor, 'T' thin wall, '=' thin glass, 'D' door (positions in tiles).</summary>
    private static GameWorld World(string[] map, Action<LevelDefinition>? edit = null, params LevelActor[] actors)
    {
        DefinitionSet definitions = Definitions();
        definitions.Tiles["glass"].Thickness = Band;
        var level = new LevelDefinition
        {
            Id = "thin-navigation",
            TileSize = Tile,
            Legend = new() { ["."] = "floor", ["T"] = "thin_wall", ["="] = "glass" },
            DoorSymbols = new() { ["D"] = new LevelDoorSymbol { Tile = "floor", Door = "door" } },
            Map = map.ToList(),
            Player = new LevelPlayer { Definition = "player", Position = new Vector2(1, 1), WeaponId = "none" },
            Actors = actors.ToList(),
        };
        edit?.Invoke(level);
        return TestContent.World(level, definitions);
    }

    // Row 3: a wall from the left side to x = 7, open from x = 8 to 10.
    private static readonly string[] WallEnd =
    [
        "TTTTTTTTTTTT",
        "T..........T",
        "T..........T",
        "TTTTTTTT...T",
        "T..........T",
        "T..........T",
        "TTTTTTTTTTTT",
    ];

    private static readonly string[] Rooms =
    [
        "TTTTTTTTTT",
        "T....T...T",
        "T....T...T",
        "T....D...T",
        "T....T...T",
        "TTTTTTTTTT",
    ];

    /// <summary>Centre of a character pressed against the wall of tile row <paramref name="row"/>, from below.</summary>
    private static float BelowWall(int row) => row * Tile + Margin + Band + Radius;

    private static float AboveWall(int row) => row * Tile + Margin - Radius;

    private static List<Vector2> FindPath(GameWorld world, Vector2 from, Vector2 to)
    {
        var path = new List<Vector2>();
        Assert.True(world.Pathfinder.FindPath(from, to, path, Radius), $"no path from {from} to {to}");
        return path;
    }

    /// <summary>Every leg of the path, from the start, is a straight line through open space.</summary>
    private static void AssertLegsClear(GameWorld world, Vector2 from, List<Vector2> path)
    {
        Vector2 previous = from;
        foreach (Vector2 point in path)
        {
            Assert.True(world.Physics.CanWalkStraight(previous, point, 0f), $"leg {previous} -> {point} crosses an obstacle");
            previous = point;
        }
    }

    // ------------------------------------------------------------------ paths

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void A_path_from_against_a_wall_leaves_on_the_characters_side(bool below)
    {
        GameWorld world = World(WallEnd);
        Vector2 start = new(4.5f * Tile, below ? BelowWall(3) : AboveWall(3));
        Vector2 goal = TileCenter(4, below ? 1 : 5);
        Assert.Equal((4, 3), world.Map.TileAt(start));

        List<Vector2> path = FindPath(world, start, goal);

        // Around the wall end (x = 8 to 10), not through the band.
        AssertLegsClear(world, start, path);
        Assert.Contains(path, p => p.X > 8 * Tile);
        Assert.Equal(goal, path[^1]);
    }

    [Theory]
    [InlineData(9.5f, 3.5f)]   // past the wall end, on the wall's row
    [InlineData(2.5f, 5.5f)]   // same side, below
    [InlineData(7.5f, -1f)]    // pressed against the same wall (row 3), same side
    [InlineData(4.5f, 1.5f)]   // other side: around the wall end
    public void A_target_against_a_wall_is_reached_on_its_side(float fromX, float fromY)
    {
        GameWorld world = World(WallEnd);
        Vector2 target = new(4.5f * Tile, BelowWall(3));
        Vector2 from = fromY < 0 ? new Vector2(fromX * Tile, BelowWall(3)) : new Vector2(fromX * Tile, fromY * Tile);

        List<Vector2> path = FindPath(world, from, target);

        AssertLegsClear(world, from, path);
        Assert.Equal(target, path[^1]);
    }

    [Fact]
    public void A_room_corner_is_left_through_the_open_diagonal()
    {
        GameWorld world = World(Rooms);
        // Top-right corner of the left room: tile (5, 0), where the inner wall meets the top line.
        Vector2 corner = new(5 * Tile + Margin - Radius, Margin + Band + Radius);

        List<Vector2> path = FindPath(world, corner, TileCenter(7, 2));

        AssertLegsClear(world, corner, path);
        Assert.Equal(TileCenter(4, 1), path[0]);
    }

    [Fact]
    public void Beside_a_door_the_path_goes_through_the_doorway()
    {
        GameWorld world = World(Rooms);
        Vector2 besideDoor = new(5 * Tile + Margin - Radius, 2.5f * Tile);

        List<Vector2> path = FindPath(world, besideDoor, TileCenter(7, 2));

        AssertLegsClear(world, besideDoor, path);
        Assert.Contains(TileCenter(5, 3), path);
    }

    [Fact]
    public void A_locked_door_is_no_way_out()
    {
        GameWorld world = World(Rooms, level => level.DoorSymbols["D"].Locked = true);
        var path = new List<Vector2>();

        // Against the wall beside the door, and in the doorway in front of the door (x = 176).
        Assert.False(world.Pathfinder.FindPath(new Vector2(5 * Tile + Margin - Radius, 2.5f * Tile), TileCenter(7, 2), path, Radius));
        Assert.False(world.Pathfinder.FindPath(new Vector2(5.5f * Tile - Radius, 3.5f * Tile), TileCenter(7, 3), path, Radius));
    }

    [Fact]
    public void A_gap_between_a_desk_and_a_wall_too_narrow_to_pass_is_not_a_way()
    {
        // A desk along the top wall, 12 units below its band (y = 20 to 32): free to the eye, too narrow for a body.
        GameWorld world = World(DeskRoom, level => level.Props.Add(new LevelProp
        {
            Sprite = "desk", Position = new Vector2(4f, 0.875f), Size = new Vector2(4f, 0.75f),
        }));
        Prop desk = Assert.Single(world.Props);
        Assert.Equal(Margin + Band + 12f, desk.Bounds.Top, 3);
        Vector2 from = TileCenter(1, 1), to = TileCenter(8, 1);

        List<Vector2> path = FindPath(world, from, to);

        // Around the desk, below it, with room for the body all along.
        Vector2 previous = from;
        foreach (Vector2 point in path)
        {
            Assert.True(world.Physics.CanWalkStraight(previous, point, Radius), $"leg {previous} -> {point} is too narrow");
            previous = point;
        }

        Assert.Contains(path, p => p.Y > desk.Bounds.Bottom);
    }

    private static readonly string[] DeskRoom =
    [
        "TTTTTTTTTT",
        "T........T",
        "T........T",
        "T........T",
        "TTTTTTTTTT",
    ];

    // ------------------------------------------------------------------ no exit for the body (review R1)

    /// <summary>
    /// No straight exit at all: a body fits in a slot between a wall (row 3) and a long bench under it
    /// (22 units), in the wall's tile. Its walkable neighbours are all behind the band, the bench covers the
    /// others. The grid cannot follow a slot narrower than a tile: no path, rather than one through the band.
    /// </summary>
    [Fact]
    public void A_start_with_no_straight_exit_gets_no_path_rather_than_one_through_a_wall()
    {
        GameWorld world = World(WallEnd, level => level.Props.Add(new LevelProp
        {
            Sprite = "bench", Position = new Vector2(4f, 4.3125f), Size = new Vector2(5f, 1f),
        }), Enemy("thug", 1, 5, facing: 0f));
        Prop bench = Assert.Single(world.Props);
        Assert.Equal(3 * Tile + Margin + Band + 22f, bench.Bounds.Top, 3);
        Vector2 slot = new(4.5f * Tile, 3 * Tile + Margin + Band + 11f);
        Assert.Equal((4, 3), world.Map.TileAt(slot));
        List<(int X, int Y)> walkable = Neighbours(4, 3).Where(n => world.Pathfinder.IsWalkable(n.X, n.Y)).ToList();
        Assert.Equal([(4, 2), (3, 2), (5, 2)], walkable.OrderBy(n => n.Y).ThenBy(n => n.X != 4).ThenBy(n => n.X));
        Assert.All(walkable, n => Assert.False(world.Physics.CanWalkStraight(slot, world.Map.TileCenter(n.X, n.Y), 0f)));

        var path = new List<Vector2>();
        Assert.False(world.Pathfinder.FindPath(slot, TileCenter(4, 1), path, Radius));
        Assert.False(world.Pathfinder.FindPath(slot, TileCenter(9, 5), path, Radius));

        // A thug in the slot hunting the player behind the wall never heads into the band.
        Chase chase = Hunt(world, TileCenter(4, 1), slot, 2f);
        Assert.Equal(0, chase.StepsHeadingThroughObstacles);
    }

    /// <summary>The warehouse jam, rebuilt: a wall (row 3) meeting a wall going down (column 5), a box in the corner.</summary>
    private static readonly string[] JamCorner =
    [
        "TTTTTTTTTT",
        "T........T",
        "T........T",
        "TTTTTTTTTT",
        "T....T...T",
        "T....T...T",
        "T........T",
        "TTTTTTTTTT",
    ];

    /// <summary>
    /// An exit only for the centre: a 19.2-unit box 18.4 units from both walls of a corner (as in
    /// warehouse and offices) leaves gaps narrower than a body, and physics holds a body squeezed in one, in
    /// the wall's tile. No straight move of the whole body reaches a neighbour; the centre's reaches one. The
    /// path leaves that way and the thug does get out, sliding off the box, never heading through anything.
    /// </summary>
    [Fact]
    public void A_squeezed_start_leaves_the_way_its_centre_sees_and_gets_out()
    {
        GameWorld world = World(JamCorner, level => level.Props.Add(new LevelProp
        {
            Sprite = "box", Position = new Vector2(4f, 4f), Size = new Vector2(0.6f, 0.6f),
        }), Enemy("thug", 1, 1, facing: 0f));
        Prop box = Assert.Single(world.Props);
        Assert.Equal(3 * Tile + Margin + Band + 18.4f, box.Bounds.Top, 3);
        Assert.Equal(5 * Tile + Margin - 18.4f, box.Bounds.Right, 3);
        // The position the player took in warehouse, at the same place of its tile.
        Vector2 jam = new(4 * Tile + 24.18f, 3 * Tile + 28.4f);
        world.Player.Position = world.Player.PreviousPosition = jam;
        Run(world, 0.25f, new PlayerCommands { AimTarget = jam + Vector2.UnitX });
        Assert.True(Vector2.Distance(jam, world.Player.Position) < 0.5f, $"physics moved the body to {world.Player.Position}");
        Assert.DoesNotContain(Neighbours(4, 3), n => world.Pathfinder.IsWalkable(n.X, n.Y) && world.Physics.CanWalkStraight(jam, world.Map.TileCenter(n.X, n.Y), Radius));
        Assert.Contains(Neighbours(4, 3), n => world.Pathfinder.IsWalkable(n.X, n.Y) && world.Physics.CanWalkStraight(jam, world.Map.TileCenter(n.X, n.Y), 0f));

        List<Vector2> path = FindPath(world, jam, TileCenter(2, 6));
        AssertLegsClear(world, jam, path);

        AssertReached(Hunt(world, TileCenter(2, 6), jam, 3f), 1f);
    }

    private static IEnumerable<(int X, int Y)> Neighbours(int x, int y)
    {
        for (int dy = -1; dy <= 1; dy++)
        for (int dx = -1; dx <= 1; dx++)
        {
            if (dx != 0 || dy != 0) yield return (x + dx, y + dy);
        }
    }

    // ------------------------------------------------------------------ several ends (review R2)

    /// <summary>
    /// The player stands under a small box in a corridor (row 1), in the box's tile. Both corridor tiles beside
    /// it are on its side, but the left one is a dead end on the grid: the box tile is its only link. A hunter
    /// in the room below is closer to the left one as the crow flies; the path must end on the right one,
    /// which it can reach through the opening (10, 2).
    /// </summary>
    [Fact]
    public void A_target_beside_two_open_tiles_is_reached_through_the_one_that_leads_there()
    {
        string[] map =
        [
            "TTTTTTTTTTTT",
            "T..........T",
            "TTTTTTTTTT.T",
            "T..........T",
            "T..........T",
            "T..........T",
            "TTTTTTTTTTTT",
        ];
        GameWorld world = World(map, level => level.Props.Add(new LevelProp
        {
            Sprite = "box", Position = new Vector2(3f, 0.375f), Size = new Vector2(0.5f, 0.5f),
        }), Enemy("thug", 1, 5, facing: 0f));
        Vector2 target = new(3.5f * Tile, 1.75f * Tile);
        Assert.Equal((3, 1), world.Map.TileAt(target));
        Assert.False(world.Pathfinder.IsWalkable(3, 1));
        // The player fits there: physics leaves it in place.
        world.Player.Position = world.Player.PreviousPosition = target;
        Run(world, 0.25f, new PlayerCommands { AimTarget = target + Vector2.UnitX });
        Assert.Equal(target, world.Player.Position);
        // Both corridor tiles are in straight sight; on the grid, only the right one is reachable from below.
        Assert.True(world.Physics.CanWalkStraight(target, TileCenter(2, 1), 0f));
        Assert.True(world.Physics.CanWalkStraight(target, TileCenter(4, 1), 0f));
        var gridOnly = new Pathfinder(world.Map, world.Pathfinder.IsWalkable);
        Assert.False(gridOnly.FindPath(TileCenter(2, 4), TileCenter(2, 1), new List<Vector2>()));
        Assert.True(gridOnly.FindPath(TileCenter(2, 4), TileCenter(4, 1), new List<Vector2>()));

        List<Vector2> path = FindPath(world, TileCenter(2, 4), target);

        AssertLegsClear(world, TileCenter(2, 4), path);
        Assert.Equal(TileCenter(4, 1), path[^2]);
        Assert.Equal(target, path[^1]);
        AssertReached(Hunt(world, target, TileCenter(2, 4), 6f), 4f);
    }

    // ------------------------------------------------------------------ chases

    private sealed record Chase(float? ReachTime, int StepsHeadingThroughObstacles, int Reversals);

    /// <summary>
    /// The enemy at <paramref name="enemy"/> hunts the player standing still at <paramref name="player"/>:
    /// when it first gets within weapon reach, how often it heads for a waypoint through an obstacle, and
    /// how often it turns back (oscillation).
    /// </summary>
    private static Chase Hunt(GameWorld world, Vector2 player, Vector2 enemy, float seconds)
    {
        Actor hunter = world.Actors.First(a => a != world.Player && a.Brain is { State: not AiState.Dormant });
        world.Player.Position = world.Player.PreviousPosition = player;
        hunter.Position = hunter.PreviousPosition = enemy;
        hunter.Facing = Geo.ToAngle(player - enemy);
        hunter.Brain!.AlertTo(world.Player);

        float reach = world.Combat.CurrentWeapon(hunter).Range + world.Player.Radius;
        float? reachTime = null;
        int through = 0, reversals = 0;
        Vector2 heading = Vector2.Zero;
        for (int step = 0; step < (int)(seconds / Dt) && reachTime is null; step++)
        {
            world.Step(Dt, new PlayerCommands { AimTarget = hunter.Position });
            EnemyBrain brain = hunter.Brain;
            if (brain.PathIndex < brain.Path.Count && !world.Physics.CanWalkStraight(hunter.Position, brain.Path[brain.PathIndex], 0f))
                through++;
            if (hunter.MoveIntent != Vector2.Zero)
            {
                Vector2 direction = Vector2.Normalize(hunter.MoveIntent);
                if (heading != Vector2.Zero && Vector2.Dot(direction, heading) < -0.5f) reversals++;
                heading = direction;
            }

            if (Vector2.Distance(hunter.Position, world.Player.Position) <= reach) reachTime = step * Dt;
        }

        return new Chase(reachTime, through, reversals);
    }

    private static void AssertReached(Chase chase, float within)
    {
        Assert.True(chase.ReachTime is not null && chase.ReachTime <= within, $"not reached within {within} s: {chase}");
        Assert.Equal(0, chase.StepsHeadingThroughObstacles);
        Assert.True(chase.Reversals <= 1, $"oscillation: {chase}");
    }

    [Theory]
    [InlineData("thug")]
    [InlineData("brawler")]
    public void Two_characters_against_the_same_wall_meet(string enemy)
    {
        GameWorld world = World(WallEnd, actors: Enemy(enemy, 1, 5, facing: 0f));

        Chase chase = Hunt(world, new Vector2(3.5f * Tile, BelowWall(3)), new Vector2(7.5f * Tile, BelowWall(3)), 3f);

        AssertReached(chase, 1f);
    }

    [Fact]
    public void An_enemy_against_a_window_goes_around_it()
    {
        string[] window =
        [
            "TTTTTTTTTTTT",
            "T..........T",
            "T..........T",
            "T=======...T",
            "T..........T",
            "T..........T",
            "TTTTTTTTTTTT",
        ];
        GameWorld world = World(window, actors: Enemy("thug", 1, 5, facing: 0f));

        // Same time as from one tile further from the glass (1.26 s).
        AssertReached(Hunt(world, TileCenter(4, 1), new Vector2(4.5f * Tile, BelowWall(3)), 4f), 1.5f);
    }

    // ------------------------------------------------------------------ shipped level (action pack, thin walls)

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

    private static ContentDatabase Load(string? mod) => ContentLoader.Load(new ContentLoadOptions
    {
        ContentRoot = Path.Combine(RepositoryRoot, "Content"),
        ModsRoot = Path.Combine(RepositoryRoot, "Mods"),
        EnabledMods = mod is null ? [] : [mod],
    });

    /// <summary>first_night with a thug to place and a far sleeper (so that the level is not won at once).</summary>
    private static GameWorld FirstNight()
    {
        ContentDatabase content = Load(null);
        LevelDefinition level = content.Levels["first_night"];
        level.Actors.Clear();
        level.Actors.Add(new LevelActor { Id = "hunter", Definition = "thug", Position = new Vector2(12, 9), FacingDegrees = 0 });
        level.Actors.Add(new LevelActor { Id = "far", Definition = "thug", Position = new Vector2(1, 21), Behavior = AiBehavior.Dormant, WeaponId = LevelBuilder.NoWeapon });
        return GameWorld.Create(level, content.Definitions, seed: 1);
    }

    // The window (20, 10)-(20, 11) between the middle room and the east room; their door is at (20, 14).
    private const float WindowWest = 20 * Tile + Margin - Radius;
    private const float WindowEast = 20 * Tile + Margin + Band + Radius;

    [Fact]
    public void First_night_an_enemy_against_the_window_goes_through_the_door()
    {
        // From one tile further from the glass: 1.48 s.
        AssertReached(Hunt(FirstNight(), TileCenter(24, 10), new Vector2(WindowWest, 10.5f * Tile), 5f), 2f);
    }

    [Fact]
    public void First_night_a_player_against_the_window_is_reached()
    {
        // With the player one tile further from the glass: 1.68 s.
        AssertReached(Hunt(FirstNight(), new Vector2(WindowEast, 10.5f * Tile), TileCenter(15, 10), 5f), 2.2f);
    }

    [Fact]
    public void First_night_an_enemy_in_a_room_corner_gets_out()
    {
        // Top-left corner of the middle room, junction tile (10, 7). From (11, 8): 2.23 s.
        Vector2 corner = new(10 * Tile + Margin + Band + Radius, 7 * Tile + Margin + Band + Radius);

        AssertReached(Hunt(FirstNight(), TileCenter(24, 14), corner, 6f), 2.7f);
    }

    /// <summary>
    /// The manual check scene (tools/CalibrationScenes, mod "navigation"): the thug and the player are pressed
    /// against both faces of a window. Without help, the thug sees the player and comes round the end of the
    /// window. The validator only knows whole tiles: it warns that both start inside a glass tile.
    /// </summary>
    [Fact]
    public void The_window_scene_brings_the_thug_round_to_the_player()
    {
        ContentDatabase content = ContentLoader.Load(new ContentLoadOptions
        {
            ContentRoot = Path.Combine(RepositoryRoot, "Content"),
            ModsRoot = Path.Combine(RepositoryRoot, "tools", "CalibrationScenes"),
            EnabledMods = ["navigation"],
        });
        Assert.All(content.Diagnostics.Items.Where(d => d.Severity != Severity.Info),
            d => Assert.Contains("is inside a solid tile ('glass')", d.ToString()));
        GameWorld world = GameWorld.Create(content.Levels["nav_window"], content.Definitions, seed: 1);
        Actor thug = world.Actors.Single(a => a != world.Player);
        Assert.Equal((5, 4), world.Map.TileAt(thug.Position));
        Assert.Equal((5, 4), world.Map.TileAt(world.Player.Position));
        float reach = world.Combat.CurrentWeapon(thug).Range + world.Player.Radius;

        float? reachTime = null;
        for (int step = 0; step < (int)(5f / Dt) && reachTime is null; step++)
        {
            world.Step(Dt, new PlayerCommands { AimTarget = thug.Position });
            // Round the end of the window (x = 11 to 16), never through it.
            if (Vector2.Distance(thug.Position, world.Player.Position) <= reach && thug.Position.Y > world.Player.Position.Y)
                reachTime = step * Dt;
        }

        Assert.True(reachTime is not null && reachTime < 3f, $"the thug did not come round: {thug.Position}, {thug.Brain!.State}");
    }

    // ------------------------------------------------------------------ every profile

    public static TheoryData<string?, string> ProfileLevels => new()
    {
        { null, "first_night" },
        { null, "demo" },
        { "noct_prototype", "installation" },
        { "noct_prototype", "noct_demo" },
        { "noct_inspired", "outpost" },
        { "noct_inspired", "tunnels" },
    };

    /// <summary>
    /// Every place a character fits in a blocked tile (open part of a thin wall's tile, beside a prop or a
    /// door), sampled: paths from there never begin through an obstacle, paths to there never end on the
    /// other side of one, and they exist whenever the place is reachable.
    /// </summary>
    [Theory]
    [MemberData(nameof(ProfileLevels))]
    public void Paths_from_and_to_blocked_tiles_stay_on_the_open_side(string? mod, string id)
    {
        ContentDatabase content = Load(mod);
        GameWorld world = GameWorld.Create(content.Levels[id], content.Definitions, seed: 1);
        TileMap map = world.Map;
        List<Vector2> anchors = new[] { world.Player.Position }.Concat(world.Actors.Select(a => a.Position))
            .Where(p => world.Pathfinder.IsWalkable(map.TileAt(p).X, map.TileAt(p).Y)).Take(3).ToList();
        var path = new List<Vector2>();
        int places = 0;

        for (int ty = 0; ty < map.Height; ty++)
        for (int tx = 0; tx < map.Width; tx++)
        {
            if (world.Pathfinder.IsWalkable(tx, ty)) continue;
            for (float oy = 2f; oy < Tile; oy += 8f)
            for (float ox = 2f; ox < Tile; ox += 8f)
            {
                Vector2 place = new(tx * Tile + ox, ty * Tile + oy);
                List<(int X, int Y)> open = OpenNeighbours(world, place, tx, ty);
                if (!Fits(world, place) || open.Count == 0) continue;
                places++;
                foreach (Vector2 anchor in anchors)
                {
                    bool reachable = open.Any(n => world.Pathfinder.FindPath(map.TileCenter(n.X, n.Y), anchor, path));
                    Assert.Equal(reachable, world.Pathfinder.FindPath(place, anchor, path, Radius));
                    if (reachable) Assert.True(world.Physics.CanWalkStraight(place, path[0], 0f), $"{place} -> {anchor} starts through {path[0]}");

                    if (!world.Pathfinder.FindPath(anchor, place, path)) continue;
                    Assert.Equal(place, path[^1]);
                    if (path.Count > 1) Assert.True(world.Physics.CanWalkStraight(path[^2], place, 0f), $"{anchor} -> {place} ends behind {path[^2]}");
                }
            }
        }

        Assert.True(mod is "noct_inspired" || places > 0, "no place sampled");
    }

    /// <summary>
    /// Between walkable tiles, paths are the same as before the change: the straight-line test only
    /// applies to a start or a goal in a blocked tile.
    /// </summary>
    [Theory]
    [MemberData(nameof(ProfileLevels))]
    public void Paths_between_walkable_tiles_are_unchanged(string? mod, string id)
    {
        ContentDatabase content = Load(mod);
        GameWorld world = GameWorld.Create(content.Levels[id], content.Definitions, seed: 1);
        TileMap map = world.Map;
        var gridOnly = new Pathfinder(map, world.Pathfinder.IsWalkable);
        List<Vector2> points = Enumerable.Range(0, map.Width * map.Height)
            .Select(i => (X: i % map.Width, Y: i / map.Width))
            .Where(t => world.Pathfinder.IsWalkable(t.X, t.Y) && (t.X * 7 + t.Y * 13) % 23 == 0)
            .Select(t => map.TileCenter(t.X, t.Y) + new Vector2(5f, -3f)).ToList();
        var expected = new List<Vector2>();
        var actual = new List<Vector2>();

        foreach (Vector2 from in points)
        foreach (Vector2 to in points)
        {
            Assert.Equal(gridOnly.FindPath(from, to, expected), world.Pathfinder.FindPath(from, to, actual, Radius));
            Assert.Equal(expected, actual);
        }
    }

    private static bool Fits(GameWorld world, Vector2 place)
    {
        TileMap map = world.Map;
        (int cx, int cy) = map.TileAt(place);
        for (int y = cy - 1; y <= cy + 1; y++)
        for (int x = cx - 1; x <= cx + 1; x++)
        {
            if (!map.InBounds(x, y)) continue;
            foreach (RectF solid in map.Solids(x, y))
                if (Distance(place, solid) < Radius) return false;
        }

        return world.Props.All(prop => (prop.Blocking & Blocking.Movement) == 0 || Distance(place, prop.Bounds) >= Radius)
            && world.Doors.All(door => Vector2.Distance(place, Geo.ClosestPointOnSegment(place, door.Hinge, door.Tip)) >= Radius);
    }

    private static float Distance(Vector2 p, RectF r) => Vector2.Distance(p, Geo.ClosestPointOnRect(p, r));

    /// <summary>Walkable neighbours whose centre a straight line from <paramref name="place"/> reaches.</summary>
    private static List<(int X, int Y)> OpenNeighbours(GameWorld world, Vector2 place, int tx, int ty)
    {
        var open = new List<(int X, int Y)>();
        for (int dy = -1; dy <= 1; dy++)
        for (int dx = -1; dx <= 1; dx++)
        {
            if (world.Pathfinder.IsWalkable(tx + dx, ty + dy) && world.Physics.CanWalkStraight(place, world.Map.TileCenter(tx + dx, ty + dy), 0f))
                open.Add((tx + dx, ty + dy));
        }

        return open;
    }
}
