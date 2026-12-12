using System.Globalization;
using System.Numerics;
using System.Text;
using TopDown.Content;
using TopDown.Core.Ai;
using TopDown.Core.Definitions;
using TopDown.Core.Fairness;
using TopDown.Core.Geometry;
using TopDown.Core.World;

namespace TopDown.Tests.Probes;

/// <summary>
/// Measures of the ACTION-02 prototype (mengpo1/pain#26, docs/review/action-02): variants A, B and C compared.
/// Inert in a normal test run: set PAIN_PROBE_OUT to a directory to run them, for instance
/// <c>PAIN_PROBE_OUT=/tmp/probe dotnet test tests/TopDown.Tests -c Release --filter Action02PrototypeProbes</c>.
/// Fixed seeds: two runs give the same files.
/// </summary>
public class Action02PrototypeProbes
{
    private const float Dt = Action02Support.Dt;

    private static string? Out => Environment.GetEnvironmentVariable("PAIN_PROBE_OUT") is { Length: > 0 } o ? o : null;

    private static void Save(string name, string text)
    {
        Directory.CreateDirectory(Out!);
        File.WriteAllText(Path.Combine(Out!, name + ".txt"), text);
    }

    private static string I(FormattableString s) => s.ToString(CultureInfo.InvariantCulture);

    internal static readonly string[] Levels = ["demo", "warehouse", "offices", "a02_hall", "a02_corridors"];

    /// <summary>The height asked on every tile of the levels, as a map: 4, 5 and 6 for 400, 500 and 615.</summary>
    [Fact]
    public void Framing_maps()
    {
        if (Out is null) return;
        ContentDatabase content = Action02Support.LoadPrototype();
        var text = new StringBuilder();
        foreach (string id in Levels)
        {
            GameWorld world = GameWorld.Create(content.Levels[id], content.Definitions, 1);
            FramingMap map = world.Fairness!.Map;
            var counts = new SortedDictionary<float, int>();
            text.AppendLine(I($"{id}  ({map.Width} x {map.Height})  after anticipation | before"));
            for (int y = 0; y < map.Height; y++)
            {
                var row = new StringBuilder();
                var raw = new StringBuilder();
                for (int x = 0; x < map.Width; x++)
                {
                    float asked = map.At(x, y);
                    row.Append(Symbol(asked));
                    raw.Append(Symbol(map.RawAt(x, y)));
                    if (asked > 0f) counts[asked] = counts.GetValueOrDefault(asked) + 1;
                }

                text.AppendLine(I($"  {row}   {raw}"));
            }

            text.AppendLine("  tiles per height: " + string.Join(", ", counts.Select(c => I($"{c.Key:0} = {c.Value}"))));
            text.AppendLine();
        }

        Save("a02_framing_maps", text.ToString());
    }

    private static char Symbol(float asked) => asked <= 0f ? '#' : asked < 450f ? '4' : asked < 560f ? '5' : '6';
}
