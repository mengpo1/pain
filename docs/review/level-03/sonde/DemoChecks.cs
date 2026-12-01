using System.Numerics;
using TopDown.Content;
using TopDown.Core.Ai;
using TopDown.Core.Definitions;
using TopDown.Core.Geometry;
using TopDown.Core.World;
using Xunit.Abstractions;
using static TopDown.Tests.DemoSweep;

namespace TopDown.Tests;

/// <summary>LEVEL-03 probe: the bathtub path, the IA-01 count, and the body-exit positions outside the pockets.</summary>
public class DemoChecks(ITestOutputHelper output)
{
    [Fact]
    public void Bathtub_path()
    {
        ContentDatabase content = LoadWithRadius(null, 10f);
        GameWorld world = Quiet(content);
        var path = new List<Vector2>();
        Vector2 at = new(674f, 440.7f);
        foreach (var t in new[] { (17, 16), (18, 12), (16, 15) })
        {
            Vector2 goal = world.Map.TileCenter(t.Item1, t.Item2);
            bool ok = world.Pathfinder.FindPath(at, goal, path, 10f);
            output.WriteLine($"from ({at.X}, {at.Y}) to tile {t}: {ok}, {path.Count} waypoints: {string.Join(" ", path.Select(p => world.Map.TileAt(p)))}");
            var trace = new List<Vector2>();
            var run = DemoStudy.Pursue(content, "thug", at, goal, 8f, trace);
            output.WriteLine($"   thug: reached {run.Reached} in {run.Time:0.00} s; trace (every 0.1 s): {string.Join(" ", trace.Take(40).Select(p => $"({p.X:0},{p.Y:0})"))}");
        }
    }

    /// <summary>IA-01's own count: 16 directions from each walkable tile centre, 0.33 s, no exit even for the centre.</summary>
    [Fact]
    public void Ia01_count()
    {
        ContentDatabase content = LoadWithRadius(null, 10f);
        GameWorld world = Quiet(content);
        Actor player = world.Player;
        var none = new List<Vector2>();
        int blocked = 0;
        for (int ty = 0; ty < world.Map.Height; ty++)
        for (int tx = 0; tx < world.Map.Width; tx++)
        {
            if (!world.Pathfinder.IsWalkable(tx, ty)) continue;
            for (int k = 0; k < 16; k++)
            {
                Vector2 dir = Geo.FromAngle(k * MathF.PI / 8f);
                player.Position = player.PreviousPosition = world.Map.TileCenter(tx, ty);
                player.Velocity = Vector2.Zero;
                for (int s = 0; s < 40; s++) world.Step(Dt, new PlayerCommands { Move = dir, AimTarget = player.Position + dir * 50f });
                (int px, int py) = world.Map.TileAt(player.Position);
                if (world.Pathfinder.IsWalkable(px, py)) continue;
                blocked++;
                if (ExitKind(world, player.Position, 10f) == "none") none.Add(player.Position);
            }
        }
        var pockets = DemoStudy.Pockets(content, Sweep(null, 10f), 10f);
        output.WriteLine($"IA-01 method on main: {blocked} end positions in blocked tiles, {none.Count} without any exit (distinct {none.Select(p => (MathF.Round(p.X), MathF.Round(p.Y))).Distinct().Count()})");
        foreach (var g in none.GroupBy(p => pockets.FirstOrDefault(q => q.Spots.Any(s => Vector2.Distance(s.At, p) < 1.5f))?.Id ?? -1))
            output.WriteLine($"   pocket P{g.Key}: {g.Count()}");
    }

    /// <summary>Category c outside the pockets: an enemy on each blocked tile where the body has an exit, sent to the far end of its room.</summary>
    [Theory]
    [InlineData(null)]
    [InlineData("noct_inspired")]
    public void Body_exits_are_followed(string? mod)
    {
        ContentDatabase content = LoadWithRadius(mod, 10f);
        GameWorld world = Quiet(content);
        var spots = Sweep(mod, 10f).Where(s => s.Exit == "body").GroupBy(s => s.Tile).Select(g => g.OrderByDescending(s => s.Hits).First()).ToList();
        var doors = DemoStudy.DoorTiles(world);
        int runs = 0, reached = 0, straight = 0;
        var failures = new List<string>();
        var path = new List<Vector2>();
        foreach (Spot s in spots)
        {
            (int x, int y) = s.Tile;
            var exit = Enumerable.Range(-1, 3).SelectMany(dy => Enumerable.Range(-1, 3).Select(dx => (X: x + dx, Y: y + dy)))
                .First(n => world.Pathfinder.IsWalkable(n.X, n.Y) && world.Physics.CanWalkStraight(s.At, world.Map.TileCenter(n.X, n.Y), 10f));
            if (doors.Contains(exit)) continue;
            var room = DemoStudy.Flood(world, exit);
            // The farthest room tile not in a straight line (else the farthest).
            var target = room.Where(t => !world.Physics.CanWalkStraight(s.At, world.Map.TileCenter(t.X, t.Y), 10f))
                .OrderByDescending(t => Vector2.Distance(world.Map.TileCenter(t.X, t.Y), s.At)).Cast<(int X, int Y)?>().FirstOrDefault();
            if (target is null) { straight++; continue; }
            var run = DemoStudy.Pursue(content, "thug", s.At, world.Map.TileCenter(target.Value.X, target.Value.Y), 8f);
            runs++;
            if (run.Reached) reached++;
            else failures.Add($"   ({s.At.X:0.0}, {s.At.Y:0.0}) tile {s.Tile} -> {target}: moved at most {run.MaxAway:0}, ends ({run.End.X:0}, {run.End.Y:0})");
        }
        output.WriteLine($"{DemoGeometry.Root} {mod ?? "action"}: {spots.Count} blocked tiles with a body exit; {straight} see their whole room in a straight line; {runs} pursuits to the far end of the room: {reached} reach the player within 8 s");
        foreach (string f in failures) output.WriteLine(f);
    }
}
