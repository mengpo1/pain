using System.Numerics;
using System.Text.Json;
using TopDown.Content;
using TopDown.Core.Geometry;
using TopDown.Core.World;
using Xunit.Abstractions;
using static TopDown.Tests.DemoSweep;

namespace TopDown.Tests;

/// <summary>LEVEL-03 probe: geometry and pockets as JSON, for the drawn map of the report.</summary>
public class DemoDump(ITestOutputHelper output)
{
    [Theory]
    [InlineData(null)]
    [InlineData("noct_inspired")]
    public void Dump(string? mod)
    {
        ContentDatabase content = LoadWithRadius(mod, 10f);
        GameWorld world = Quiet(content);
        var spots = Sweep(mod, 10f);
        var pockets = DemoStudy.Pockets(content, spots, 10f);
        var blocked = new List<int[]>();
        for (int y = 0; y < world.Map.Height; y++) for (int x = 0; x < world.Map.Width; x++) if (!world.Pathfinder.IsWalkable(x, y)) blocked.Add([x, y]);
        var data = new
        {
            width = world.Map.Width, height = world.Map.Height,
            solids = DemoGeometry.Solids(world.Map).Select(r => new[] { r.Left, r.Top, r.Width, r.Height }),
            props = world.Props.Select((p, i) => new { i, sprite = p.Definition.Sprite, box = new[] { p.Bounds.Left, p.Bounds.Top, p.Bounds.Width, p.Bounds.Height } }),
            doors = DemoStudy.DoorTiles(world).Select(t => new[] { t.Item1, t.Item2 }),
            blocked,
            pockets = pockets.Select(p => new { id = p.Id, props = p.Props, spots = p.Spots.Select(s => new { x = s.At.X, y = s.At.Y, exit = s.Exit }) }),
        };
        string file = Path.Combine(Environment.GetEnvironmentVariable("LEVEL03_OUT") ?? "/tmp", $"dump-{mod ?? "action"}.json");
        File.WriteAllText(file, JsonSerializer.Serialize(data));
        output.WriteLine($"wrote {file}");
    }
}
