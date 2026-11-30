using System.Numerics;
using TopDown.Content;
using TopDown.Core.Definitions;
using TopDown.Core.Geometry;
using TopDown.Core.World;

namespace TopDown.Tests;

/// <summary>
/// warehouse and offices after the thin walls (LEVEL-02). Their only placements meant against walls are four
/// plants in room corners; each is back 6.4 units from both its walls, as it was from the full walls, and the
/// pockets behind them (where an enemy pushed in had no path out) are gone. The rest of the levels plays as
/// before. Same method as <see cref="FirstNightLayoutTests"/>.
/// </summary>
public class CornerPlantLayoutTests
{
    private const float Dt = 1f / 120f;
    private const float Radius = 10f;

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

    private static ContentDatabase Load() => ContentLoader.Load(new ContentLoadOptions
    {
        ContentRoot = Path.Combine(RepositoryRoot, "Content"),
        ModsRoot = Path.Combine(RepositoryRoot, "Mods"),
    });

    /// <summary>Level, approved position (tiles), and the corner: -1 / +1 for the wall on the left / right and above / below.</summary>
    public static TheoryData<string, float, float, int, int> CornerPlants => new()
    {
        { "warehouse", 38.625f, 19.625f, -1, -1 },
        { "warehouse", 46.375f, 19.625f, 1, -1 },
        { "offices", 9.625f, 0.625f, -1, -1 },
        { "offices", 42.375f, 12.375f, 1, 1 },
    };

    private static List<RectF> Solids(TileMap map)
    {
        var solids = new List<RectF>();
        for (int y = 0; y < map.Height; y++)
        for (int x = 0; x < map.Width; x++)
            solids.AddRange(map.Solids(x, y));
        return solids;
    }

    private static float Distance(Vector2 point, RectF rect) => Vector2.Distance(point, Geo.ClosestPointOnRect(point, rect));

    private static Prop Plant(GameWorld world, Vector2 position) =>
        Assert.Single(world.Props, p => p.Definition.Sprite == "prop.plant" && p.Definition.Position == position);

    [Theory]
    [MemberData(nameof(CornerPlants))]
    public void Each_corner_plant_is_as_close_to_its_two_walls_as_it_was_to_the_full_walls(string id, float x, float y, int sideX, int sideY)
    {
        GameWorld world = GameWorld.Create(Load().Levels[id], Load().Definitions, seed: 1);
        RectF plant = Plant(world, new Vector2(x, y)).Bounds;
        List<RectF> solids = Solids(world.Map);

        // Nearest band on the corner's side, horizontally (same rows) and vertically (same columns).
        float horizontal = sideX < 0
            ? solids.Where(s => s.Bottom > plant.Top && s.Top < plant.Bottom && s.Right <= plant.Left).Min(s => plant.Left - s.Right)
            : solids.Where(s => s.Bottom > plant.Top && s.Top < plant.Bottom && s.Left >= plant.Right).Min(s => s.Left - plant.Right);
        float vertical = sideY < 0
            ? solids.Where(s => s.Right > plant.Left && s.Left < plant.Right && s.Bottom <= plant.Top).Min(s => plant.Top - s.Bottom)
            : solids.Where(s => s.Right > plant.Left && s.Left < plant.Right && s.Top >= plant.Bottom).Min(s => s.Top - plant.Bottom);

        // Full walls: their faces were 6.4 units from the plant, as these bands are now.
        Assert.Equal(6.4f, horizontal, 2);
        Assert.Equal(6.4f, vertical, 2);
        // It still blocks the same floor tile for the grid (the corner tile of the room), and only that one.
        (int tx, int ty) = world.Map.TileAt(plant.Center);
        Assert.Equal(((int)MathF.Round(x - 0.375f * sideX), (int)MathF.Round(y - 0.375f * sideY)), (tx, ty));
        Assert.False(world.Pathfinder.IsWalkable(tx, ty));
        Assert.True(world.Pathfinder.IsWalkable(tx - sideX, ty));
        Assert.True(world.Pathfinder.IsWalkable(tx, ty - sideY));
        Assert.True(world.Pathfinder.IsWalkable(tx - sideX, ty - sideY));
    }

    /// <summary>
    /// The player pushed toward each corner from the tiles around it, in 16 directions: wherever it ends, it
    /// overlaps no wall nor prop, and it can always leave in a straight line (no pocket behind the plant).
    /// </summary>
    [Theory]
    [MemberData(nameof(CornerPlants))]
    public void No_body_gets_shut_in_behind_a_corner_plant(string id, float x, float y, int sideX, int sideY)
    {
        ContentDatabase content = Load();
        LevelDefinition level = content.Levels[id];
        level.Actors.Clear();
        level.Actors.Add(new LevelActor { Id = "far", Definition = "thug", Position = new Vector2(1, 1), Behavior = AiBehavior.Dormant, WeaponId = LevelBuilder.NoWeapon });
        level.Triggers.Clear();
        GameWorld world = GameWorld.Create(level, content.Definitions, seed: 1);
        TileMap map = world.Map;
        List<RectF> solids = Solids(map);
        Actor player = world.Player;
        // The room's corner tile, where the plant stands (before and after the correction).
        (int cx, int cy) = ((int)MathF.Round(x - 0.375f * sideX), (int)MathF.Round(y - 0.375f * sideY));
        int ends = 0;

        for (int dy = 0; dy <= 3; dy++)
        for (int dx = 0; dx <= 3; dx++)
        {
            int tx = cx - sideX * dx, ty = cy - sideY * dy;
            if (!world.Pathfinder.IsWalkable(tx, ty)) continue;
            for (int k = 0; k < 16; k++)
            {
                Vector2 direction = Geo.FromAngle(k * MathF.PI / 8f);
                player.Position = player.PreviousPosition = map.TileCenter(tx, ty);
                player.Velocity = Vector2.Zero;
                for (int s = 0; s < 60; s++) world.Step(Dt, new PlayerCommands { Move = direction, AimTarget = player.Position + direction * 50f });
                Vector2 at = player.Position;
                ends++;

                Assert.All(world.Props.Where(p => (p.Blocking & Blocking.Movement) != 0), p => Assert.True(Distance(at, p.Bounds) >= Radius - 0.05f, $"overlaps a prop at {at}"));
                Assert.All(solids.Where(r => Distance(at, r) < 40f), r => Assert.True(Distance(at, r) >= Radius - 0.05f, $"overlaps a wall at {at}"));
                (int px, int py) = map.TileAt(at);
                if (world.Pathfinder.IsWalkable(px, py)) continue;
                bool exit = Enumerable.Range(-1, 3).SelectMany(oy => Enumerable.Range(-1, 3).Select(ox => (X: px + ox, Y: py + oy)))
                    .Any(n => world.Pathfinder.IsWalkable(n.X, n.Y) && world.Physics.CanWalkStraight(at, map.TileCenter(n.X, n.Y), Radius));
                Assert.True(exit, $"shut in at {at} (tile {px}, {py})");
            }
        }

        Assert.True(ends > 100);
    }

    /// <summary>The levels still play the same: the routes the campaign needs are all there, for a body.</summary>
    [Theory]
    [InlineData("warehouse", 48, 2)]
    [InlineData("offices", 22, 2)]
    public void Routes_spawns_and_pickups_are_unchanged(string id, int props, int plants)
    {
        ContentDatabase content = Load();
        LevelDefinition level = content.Levels[id];
        GameWorld world = GameWorld.Create(level, content.Definitions, seed: 1);
        var path = new List<Vector2>();
        Vector2 start = world.Player.Position;

        foreach (Actor enemy in world.Actors.Where(a => a != world.Player))
            Assert.True(world.Pathfinder.FindPath(start, enemy.Position, path, Radius), $"no way to {enemy.Definition.Id} at {enemy.Position}");
        foreach (LevelWeapon weapon in level.Weapons)
            Assert.True(world.Pathfinder.FindPath(start, level.ToWorld(weapon.Position), path, Radius), $"no way to the {weapon.Definition}");
        foreach (LevelItem item in level.Items)
            Assert.True(world.Pathfinder.FindPath(start, level.ToWorld(item.Position), path, Radius), $"no way to the item {item.Id}");
        foreach (LevelActor actor in level.Actors.Where(a => a.Patrol.Count > 1))
        {
            for (int i = 0; i < actor.Patrol.Count; i++)
            {
                Vector2 from = level.ToWorld(actor.Patrol[i]), to = level.ToWorld(actor.Patrol[(i + 1) % actor.Patrol.Count]);
                Assert.True(world.Pathfinder.FindPath(from, to, path, Radius), $"{actor.Id}: no way from {from} to {to}");
            }
        }

        LevelZone exit = level.Zones["exit"];
        Vector2 zone = new((exit.X + exit.Width / 2f) * level.TileSize, (exit.Y + exit.Height / 2f) * level.TileSize);
        Assert.True(world.Pathfinder.FindPath(start, zone, path, Radius));

        List<RectF> solids = Solids(world.Map);
        foreach (Actor actor in world.Actors)
        {
            Assert.All(world.Props, p => Assert.True(Distance(actor.Position, p.Bounds) >= actor.Radius, $"{actor.Definition.Id} starts in a prop"));
            Assert.All(solids, s => Assert.True(Distance(actor.Position, s) >= actor.Radius, $"{actor.Definition.Id} starts in a wall"));
        }

        Assert.Equal(props, level.Props.Count);
        Assert.Equal(plants, level.Props.Count(p => p.Sprite == "prop.plant"));
    }
}
