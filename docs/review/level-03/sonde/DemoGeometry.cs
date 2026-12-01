using System.Numerics;
using TopDown.Content;
using TopDown.Core.Definitions;
using TopDown.Core.Geometry;
using TopDown.Core.World;
using Xunit.Abstractions;

namespace TopDown.Tests;

/// <summary>LEVEL-03 probe (temporary, outside the repository): demo's props, their boxes and the tiles they block.</summary>
public class DemoGeometry(ITestOutputHelper output)
{
    internal static string Root
    {
        get
        {
            if (Environment.GetEnvironmentVariable("LEVEL03_ROOT") is { Length: > 0 } root) return root;
            string? d = AppContext.BaseDirectory;
            while (d is not null && !File.Exists(Path.Combine(d, "TopDown.slnx"))) d = Path.GetDirectoryName(d);
            return d!;
        }
    }

    internal static ContentDatabase Load(string? mod = null) => ContentLoader.Load(new ContentLoadOptions
    {
        ContentRoot = Path.Combine(Root, "Content"), ModsRoot = Path.Combine(Root, "Mods"),
        EnabledMods = mod is null ? [] : [mod],
    });

    internal static List<RectF> Solids(TileMap map)
    {
        var s = new List<RectF>();
        for (int y = 0; y < map.Height; y++) for (int x = 0; x < map.Width; x++) s.AddRange(map.Solids(x, y));
        return s;
    }

    internal static float Gap(RectF a, RectF b)
    {
        float dx = MathF.Max(0f, MathF.Max(b.Left - a.Right, a.Left - b.Right));
        float dy = MathF.Max(0f, MathF.Max(b.Top - a.Bottom, a.Top - b.Bottom));
        return MathF.Sqrt(dx * dx + dy * dy);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("noct_inspired")]
    public void Props(string? mod)
    {
        ContentDatabase content = Load(mod);
        output.WriteLine($"profile {mod ?? "action"}: campaign [{string.Join(",", content.Game.Campaign)}] extra [{string.Join(",", content.Game.ExtraLevels)}]");
        GameWorld world = GameWorld.Create(content.Levels["demo"], content.Definitions, seed: 1);
        TileMap map = world.Map;
        List<RectF> solids = Solids(map);
        var props = world.Props.ToList();
        for (int i = 0; i < props.Count; i++)
        {
            Prop p = props[i];
            RectF b = p.Bounds;
            var tiles = new List<(int, int)>();
            for (int y = 0; y < map.Height; y++) for (int x = 0; x < map.Width; x++) if (b.Intersects(map.TileRect(x, y))) tiles.Add((x, y));
            float band = solids.Min(s => Gap(b, s));
            float other = props.Where((q, j) => j != i).Select(q => Gap(b, q.Bounds)).DefaultIfEmpty(float.NaN).Min();
            int otherIndex = props.Select((q, j) => (q, j)).Where(t => t.j != i).OrderBy(t => Gap(b, t.q.Bounds)).First().j;
            output.WriteLine($"#{i,2} {p.Definition.Sprite,-16} pos ({p.Definition.Position.X},{p.Definition.Position.Y}) size ({p.Definition.Size.X}x{p.Definition.Size.Y}) box [{b.Left:0.0},{b.Top:0.0} - {b.Right:0.0},{b.Bottom:0.0}] {b.Width:0.0}x{b.Height:0.0} tiles {tiles.Count}: {string.Join(" ", tiles)} | to wall band {band:0.0} | to prop #{otherIndex} {other:0.0}");
        }
    }
}
