using System.Numerics;
using TopDown.Content;
using TopDown.Core.Ai;
using TopDown.Core.Definitions;
using TopDown.Core.Geometry;
using TopDown.Core.World;
using Xunit.Abstractions;

namespace TopDown.Tests;

/// <summary>LEVEL-03 probe (temporary, outside the repository): where a body ends up in demo's blocked tiles, and what the grid and the AI make of it.</summary>
public class DemoSweep(ITestOutputHelper output)
{
    internal const float Dt = 1f / 120f;

    internal sealed record Spot(Vector2 At, int Radius, (int X, int Y) Tile, string Exit, string Key, int Hits, Vector2 From, int Dir, int Steps);

    internal static GameWorld Quiet(ContentDatabase content, string id = "demo")
    {
        LevelDefinition level = content.Levels[id];
        level.Actors.Clear();
        level.Actors.Add(new LevelActor { Id = "far", Definition = "thug", Position = new Vector2(-50, -50), Behavior = AiBehavior.Dormant, WeaponId = LevelBuilder.NoWeapon });
        level.Triggers.Clear();
        return GameWorld.Create(level, content.Definitions, seed: 1);
    }

    internal static int Exits(GameWorld world, Vector2 p, float size)
    {
        (int x, int y) = world.Map.TileAt(p);
        int n = 0;
        for (int dy = -1; dy <= 1; dy++) for (int dx = -1; dx <= 1; dx++)
            if ((dx != 0 || dy != 0) && world.Pathfinder.IsWalkable(x + dx, y + dy) && world.Physics.CanWalkStraight(p, world.Map.TileCenter(x + dx, y + dy), size)) n++;
        return n;
    }

    internal static string ExitKind(GameWorld world, Vector2 p, float r) =>
        Exits(world, p, r) > 0 ? "body" : Exits(world, p, r - 0.5f) > 0 ? "r-0.5" : Exits(world, p, 0f) > 0 ? "centre" : "none";

    /// <summary>What the body touches: props (index) and walls (W), within 1.5 units.</summary>
    internal static string Contacts(GameWorld world, List<RectF> solids, Vector2 p, float r)
    {
        var props = world.Props.Select((q, i) => (q, i)).Where(t => Vector2.Distance(p, Geo.ClosestPointOnRect(p, t.q.Bounds)) < r + 1.5f).Select(t => $"#{t.i}");
        bool wall = solids.Any(s => Vector2.Distance(p, Geo.ClosestPointOnRect(p, s)) < r + 1.5f);
        string key = string.Join("+", props);
        if (wall) key = key.Length == 0 ? "W" : key + "+W";
        return key.Length == 0 ? "-" : key;
    }

    internal static ContentDatabase LoadWithRadius(string? mod, float radius)
    {
        ContentDatabase content = DemoGeometry.Load(mod);
        content.Definitions.Actors["player"].Radius = radius;
        return content;
    }

    /// <summary>The player body pushed from each walkable tile (centre and four offsets) in 16 directions, for 0.33 and 0.75 s.</summary>
    internal static List<Spot> Sweep(string? mod, float radius, string id = "demo")
    {
        ContentDatabase content = LoadWithRadius(mod, radius);
        GameWorld world = Quiet(content, id);
        TileMap map = world.Map;
        List<RectF> solids = DemoGeometry.Solids(map);
        Actor player = world.Player;
        var found = new Dictionary<(float, float), Spot>();
        Vector2[] offsets = [Vector2.Zero, new(8, 0), new(-8, 0), new(0, 8), new(0, -8)];
        for (int ty = 0; ty < map.Height; ty++)
        for (int tx = 0; tx < map.Width; tx++)
        {
            if (!world.Pathfinder.IsWalkable(tx, ty)) continue;
            foreach (Vector2 offset in offsets)
            for (int k = 0; k < 16; k++)
            {
                Vector2 dir = Geo.FromAngle(k * MathF.PI / 8f);
                player.Position = player.PreviousPosition = map.TileCenter(tx, ty) + offset;
                player.Velocity = Vector2.Zero;
                for (int s = 1; s <= 90; s++)
                {
                    world.Step(Dt, new PlayerCommands { Move = dir, AimTarget = player.Position + dir * 50f });
                    if (s != 40 && s != 90) continue;
                    Vector2 at = player.Position;
                    (int px, int py) = map.TileAt(at);
                    if (world.Pathfinder.IsWalkable(px, py)) continue;
                    var key = (MathF.Round(at.X * 2f) / 2f, MathF.Round(at.Y * 2f) / 2f);
                    if (found.TryGetValue(key, out Spot? old)) { found[key] = old with { Hits = old.Hits + 1 }; continue; }
                    found[key] = new Spot(at, (int)radius, (px, py), ExitKind(world, at, radius), Contacts(world, solids, at, radius), 1, new Vector2(tx, ty) + offset / 32f, k, s);
                }
            }
        }
        return found.Values.ToList();
    }

    [Theory]
    [InlineData(null, 10f)]
    [InlineData(null, 9f)]
    [InlineData(null, 14f)]
    [InlineData("noct_inspired", 10f)]
    [InlineData("noct_inspired", 9f)]
    [InlineData("noct_inspired", 14f)]
    public void Census(string? mod, float radius)
    {
        List<Spot> spots = Sweep(mod, radius);
        output.WriteLine($"== {mod ?? "action"} r={radius}: distinct end positions in blocked tiles {spots.Count} (raw {spots.Sum(s => s.Hits)})");
        foreach (var g in spots.GroupBy(s => s.Exit).OrderBy(g => g.Key)) output.WriteLine($"   exit {g.Key,-7}: {g.Count()}");
        output.WriteLine("   groups without a body exit, by contact key:");
        foreach (var g in spots.Where(s => s.Exit != "body").GroupBy(s => s.Key).OrderByDescending(g => g.Count()))
        {
            string kinds = string.Join(" ", g.GroupBy(s => s.Exit).Select(k => $"{k.Key}:{k.Count()}"));
            string tiles = string.Join(" ", g.Select(s => s.Tile).Distinct().OrderBy(t => t));
            var xs = g.Select(s => s.At.X); var ys = g.Select(s => s.At.Y);
            output.WriteLine($"   {g.Key,-14} n={g.Count(),4} [{kinds}] tiles {tiles} box x {xs.Min():0.0}..{xs.Max():0.0} y {ys.Min():0.0}..{ys.Max():0.0}");
        }
    }
}
