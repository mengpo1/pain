using System.Numerics;
using TopDown.Content;
using TopDown.Core.Ai;
using TopDown.Core.Definitions;
using TopDown.Core.Geometry;
using TopDown.Core.World;
using Xunit.Abstractions;
using static TopDown.Tests.DemoSweep;

namespace TopDown.Tests;

/// <summary>LEVEL-03 probe: checks on a content variant (LEVEL03_ROOT): overlaps, routes, spawns, pockets.</summary>
public class DemoVariant(ITestOutputHelper output)
{
    [Theory]
    [InlineData(null)]
    [InlineData("noct_inspired")]
    [InlineData("noct_prototype")]
    public void Checks(string? mod)
    {
        ContentDatabase content = DemoGeometry.Load(mod);
        output.WriteLine($"== root {DemoGeometry.Root} profile {mod ?? "action"}: demo offered {content.Game.Campaign.Contains("demo") || content.Game.ExtraLevels.Contains("demo")}");
        LevelDefinition level = content.Levels["demo"];
        GameWorld world = GameWorld.Create(level, content.Definitions, seed: 1);
        List<RectF> solids = DemoGeometry.Solids(world.Map);
        var props = world.Props.ToList();
        for (int i = 0; i < props.Count; i++)
        {
            RectF b = props[i].Bounds;
            float overlap = solids.Select(s => MathF.Max(0f, MathF.Min(b.Right, s.Right) - MathF.Max(b.Left, s.Left)) * MathF.Max(0f, MathF.Min(b.Bottom, s.Bottom) - MathF.Max(b.Top, s.Top))).Sum();
            if (overlap > 0.01f) output.WriteLine($"   prop #{i} {props[i].Definition.Sprite} overlaps walls by {overlap:0.0} square units");
        }
        var path = new List<Vector2>();
        Vector2 start = world.Player.Position;
        int routes = 0, ok = 0;
        foreach (Actor enemy in world.Actors.Where(a => a != world.Player)) { routes++; if (world.Pathfinder.FindPath(start, enemy.Position, path, 10f)) ok++; else output.WriteLine($"   no way to {enemy.Definition.Id} at {enemy.Position}"); }
        foreach (LevelWeapon w in level.Weapons) { routes++; if (world.Pathfinder.FindPath(start, level.ToWorld(w.Position), path, 10f)) ok++; else output.WriteLine($"   no way to {w.Definition}"); }
        foreach (LevelActor a in level.Actors.Where(a => a.Patrol.Count > 1))
            for (int i = 0; i < a.Patrol.Count; i++)
            {
                routes++;
                Vector2 from = level.ToWorld(a.Patrol[i]), to = level.ToWorld(a.Patrol[(i + 1) % a.Patrol.Count]);
                if (world.Pathfinder.FindPath(from, to, path, 10f)) ok++; else output.WriteLine($"   {a.Id}: no way from {from} to {to}");
            }
        output.WriteLine($"   routes {ok}/{routes}");
        foreach (Actor a in world.Actors)
        {
            if (props.Any(p => Vector2.Distance(a.Position, Geo.ClosestPointOnRect(a.Position, p.Bounds)) < a.Radius)) output.WriteLine($"   {a.Definition.Id} starts in a prop");
            if (solids.Any(s => Vector2.Distance(a.Position, Geo.ClosestPointOnRect(a.Position, s)) < a.Radius)) output.WriteLine($"   {a.Definition.Id} starts in a wall");
        }
        int walkable = 0;
        for (int y = 0; y < world.Map.Height; y++) for (int x = 0; x < world.Map.Width; x++) if (world.Pathfinder.IsWalkable(x, y)) walkable++;
        output.WriteLine($"   walkable tiles {walkable}");
        if (mod == "noct_prototype") return;
        foreach (float r in new[] { 9f, 10f, 14f })
        {
            var spots = Sweep(mod, r);
            var pockets = DemoStudy.Pockets(LoadWithRadius(mod, r), spots, r);
            output.WriteLine($"   r={r}: {spots.Count} end positions in blocked tiles, exits {string.Join(" ", spots.GroupBy(s => s.Exit).OrderBy(g => g.Key).Select(g => $"{g.Key}:{g.Count()}"))}; pockets {pockets.Count}: {string.Join("; ", pockets.Select(p => $"P{p.Id} [{string.Join(" ", p.Spots.GroupBy(s => s.Exit).Select(g => $"{g.Key}:{g.Count()}"))}] props {string.Join(" ", p.Props.Select(i => $"#{i}"))} at ({p.Spots[0].At.X:0},{p.Spots[0].At.Y:0})"))}");
        }
    }
}
