using System.Numerics;
using TopDown.Content;
using TopDown.Core.Definitions;
using TopDown.Core.Geometry;
using TopDown.Core.World;

namespace TopDown.Tests;

/// <summary>
/// first_night's furniture after the thin walls (LEVEL-01). Only the plant in the top-left corner of the carpet
/// room was meant to stand against walls; it is back 6.4 units from both, as it was from the full walls, and
/// the pocket behind it (where a body could get stuck with no way out) is gone. The rest of the level plays
/// as before.
/// </summary>
public class FirstNightLayoutTests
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

    private static GameWorld FirstNight(ContentDatabase content) => GameWorld.Create(content.Levels["first_night"], content.Definitions, seed: 1);

    private static Prop Plant(GameWorld world) => Assert.Single(world.Props, p => p.Definition.Sprite == "prop.plant");

    private static List<RectF> Solids(TileMap map)
    {
        var solids = new List<RectF>();
        for (int y = 0; y < map.Height; y++)
        for (int x = 0; x < map.Width; x++)
            solids.AddRange(map.Solids(x, y));
        return solids;
    }

    private static float Distance(Vector2 point, RectF rect) => Vector2.Distance(point, Geo.ClosestPointOnRect(point, rect));

    [Fact]
    public void The_corner_plant_is_as_close_to_both_walls_as_it_was_to_the_full_walls()
    {
        GameWorld world = FirstNight(Load());
        RectF plant = Plant(world).Bounds;
        List<RectF> solids = Solids(world.Map);

        // Nearest band to the left (same rows) and above (same columns).
        float left = solids.Where(s => s.Bottom > plant.Top && s.Top < plant.Bottom && s.Right <= plant.Left).Min(s => plant.Left - s.Right);
        float above = solids.Where(s => s.Right > plant.Left && s.Left < plant.Right && s.Bottom <= plant.Top).Min(s => plant.Top - s.Bottom);

        // Full walls: their faces were 6.4 units from the plant (tile edge 352 / 32, plant 358.4 / 38.4).
        Assert.Equal(6.4f, left, 2);
        Assert.Equal(6.4f, above, 2);
        Assert.Equal(new Vector2(10.625f, 0.625f), Plant(world).Definition.Position);
        // Still in the carpet room's corner tile, blocking the same floor tile for the grid as before.
        Assert.Equal((11, 1), world.Map.TileAt(plant.Center));
        Assert.False(world.Pathfinder.IsWalkable(11, 1));
        Assert.All(new[] { (12, 1), (11, 2), (12, 2) }, t => Assert.True(world.Pathfinder.IsWalkable(t.Item1, t.Item2)));
    }

    /// <summary>
    /// The player pushed toward the corner from the tiles around it, in 16 directions: wherever it ends, it
    /// overlaps no wall nor the plant, and it can always leave in a straight line (no pocket behind the plant).
    /// </summary>
    [Fact]
    public void No_body_gets_shut_in_behind_the_corner_plant()
    {
        ContentDatabase content = Load();
        LevelDefinition level = content.Levels["first_night"];
        level.Actors.Clear();
        level.Actors.Add(new LevelActor { Id = "far", Definition = "thug", Position = new Vector2(33, 21), Behavior = AiBehavior.Dormant, WeaponId = LevelBuilder.NoWeapon });
        GameWorld world = GameWorld.Create(level, content.Definitions, seed: 1);
        TileMap map = world.Map;
        RectF plant = Plant(world).Bounds;
        List<RectF> solids = Solids(map);
        Actor player = world.Player;
        int ends = 0;

        for (int ty = 1; ty <= 4; ty++)
        for (int tx = 11; tx <= 14; tx++)
        {
            if (!world.Pathfinder.IsWalkable(tx, ty)) continue;
            for (int k = 0; k < 16; k++)
            {
                Vector2 direction = Geo.FromAngle(k * MathF.PI / 8f);
                player.Position = player.PreviousPosition = map.TileCenter(tx, ty);
                player.Velocity = Vector2.Zero;
                for (int s = 0; s < 60; s++) world.Step(Dt, new PlayerCommands { Move = direction, AimTarget = player.Position + direction * 50f });
                Vector2 at = player.Position;
                ends++;

                Assert.True(Distance(at, plant) >= Radius - 0.05f, $"overlaps the plant at {at}");
                Assert.All(solids.Where(r => Distance(at, r) < 40f), r => Assert.True(Distance(at, r) >= Radius - 0.05f, $"overlaps a wall at {at}"));
                (int x, int y) = map.TileAt(at);
                if (world.Pathfinder.IsWalkable(x, y)) continue;
                bool exit = Enumerable.Range(-1, 3).SelectMany(dy => Enumerable.Range(-1, 3).Select(dx => (X: x + dx, Y: y + dy)))
                    .Any(n => world.Pathfinder.IsWalkable(n.X, n.Y) && world.Physics.CanWalkStraight(at, map.TileCenter(n.X, n.Y), Radius));
                Assert.True(exit, $"shut in at {at} (tile {x}, {y})");
            }
        }

        Assert.True(ends > 100);
    }

    /// <summary>The level still plays the same: the routes the campaign needs are all there, for a body.</summary>
    [Fact]
    public void First_night_routes_spawns_and_pickups_are_unchanged()
    {
        ContentDatabase content = Load();
        LevelDefinition level = content.Levels["first_night"];
        GameWorld world = FirstNight(content);
        var path = new List<Vector2>();
        Vector2 start = world.Player.Position;

        // Every enemy and pickup is reachable from the start; every patrol leg exists.
        foreach (Actor enemy in world.Actors.Where(a => a != world.Player))
            Assert.True(world.Pathfinder.FindPath(start, enemy.Position, path, Radius), $"no way to {enemy.Definition.Id} at {enemy.Position}");
        foreach (LevelWeapon weapon in level.Weapons)
            Assert.True(world.Pathfinder.FindPath(start, level.ToWorld(weapon.Position), path, Radius), $"no way to the {weapon.Definition}");
        foreach (LevelActor actor in level.Actors.Where(a => a.Patrol.Count > 1))
        {
            for (int i = 0; i < actor.Patrol.Count; i++)
            {
                Vector2 from = level.ToWorld(actor.Patrol[i]), to = level.ToWorld(actor.Patrol[(i + 1) % actor.Patrol.Count]);
                Assert.True(world.Pathfinder.FindPath(from, to, path, Radius), $"{actor.Id}: no way from {from} to {to}");
            }
        }

        // The car the player must get back to.
        LevelZone exit = level.Zones["exit"];
        Vector2 car = new((exit.X + exit.Width / 2f) * level.TileSize, (exit.Y + exit.Height / 2f) * level.TileSize);
        Assert.True(world.Pathfinder.FindPath(start, car, path, Radius));

        // No one starts inside a wall or a prop.
        List<RectF> solids = Solids(world.Map);
        foreach (Actor actor in world.Actors)
        {
            Assert.All(world.Props, p => Assert.True(Distance(actor.Position, p.Bounds) >= actor.Radius, $"{actor.Definition.Id} starts in a prop"));
            Assert.All(solids, s => Assert.True(Distance(actor.Position, s) >= actor.Radius, $"{actor.Definition.Id} starts in a wall"));
        }

        // Only the plant moved: the other props, the actors, weapons, doors and objectives are as they were.
        Assert.Equal(6, level.Props.Count);
        Assert.Equal(
            [(14.5f, 2f), (10.625f, 0.625f), (27f, 19f), (28f, 19f), (27f, 20f), (29.5f, 4f)],
            level.Props.Select(p => (p.Position.X, p.Position.Y)));
        Assert.Equal(7, level.Actors.Count);
        Assert.Equal(3, level.Weapons.Count);
        Assert.Equal(7, world.Doors.Count);
        Assert.Equal(2, level.Objectives.Count);
    }
}
