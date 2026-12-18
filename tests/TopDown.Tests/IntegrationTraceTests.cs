using System.Numerics;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using TopDown.Content;
using TopDown.Core.Definitions;
using TopDown.Core.World;

namespace TopDown.Tests;

/// <summary>
/// INTEGRATION-01/E1 (mengpo1/pain#48), T1 to T3: the integration of the camera chain (D) and of the floor chain (E4)
/// changes nothing that was not asked. A scripted run of every level (30 s, fixed seed and commands) is reduced to a
/// fingerprint and compared with the one the SOURCE heads give, kept in <c>Snapshots/integration_traces.json</c>:
/// the shipped profiles without any prototype against main (bdfffd0), the camera pack alone against e66f686, the floor
/// packs alone under each preset against 8460f8b under the same preset. The code reads the optional parts (floor
/// rules, presets) by reflection so that the very same file ran unchanged on those heads to write the references
/// (<c>PAIN_TRACE_WRITE=path</c>). Simulation only: drawing and real time are checked elsewhere (T6, T7).
/// </summary>
public class IntegrationTraceTests
{
    private const float Dt = 1f / 60f;

    private static string Root
    {
        get
        {
            var d = new DirectoryInfo(AppContext.BaseDirectory);
            while (d is not null && !File.Exists(Path.Combine(d.FullName, "TopDown.slnx"))) d = d.Parent;
            return d?.FullName ?? throw new InvalidOperationException("Repository root not found.");
        }
    }

    /// <summary>
    /// The versioned references, or those the CI wrote on its own machine from the same heads
    /// (<c>PAIN_TRACE_REFERENCES</c>, tools/ci/trace_references.py): the 30 s floor runs are chaotic enough to give other
    /// fingerprints on another machine for the same code, so the comparison is made at equal machine.
    /// </summary>
    private static string SnapshotPath => Environment.GetEnvironmentVariable("PAIN_TRACE_REFERENCES") is { Length: > 0 } machine
        ? machine
        : Path.Combine(Root, "tests", "TopDown.Tests", "Snapshots", "integration_traces.json");

    private static readonly string[] FloorPacks = ["action03", "action03e1", "action03e2", "action03e3", "action03e4"];

    /// <summary>Configuration name, mods folder, mods, floor preset (null: the pack's default).</summary>
    private static IEnumerable<(string Name, string Mods, string[] Enabled, string? Preset)> Configurations()
    {
        yield return ("profile_action", "Mods", [], null);
        yield return ("profile_noct", "Mods", ["noct_prototype"], null);
        yield return ("profile_signal", "Mods", ["noct_inspired"], null);
        string prototypes = Path.Combine("tools", "Prototypes");
        if (Directory.Exists(Path.Combine(Root, prototypes, "action02"))) yield return ("pack_camera", prototypes, ["action02"], null);
        if (Directory.Exists(Path.Combine(Root, prototypes, "action03e4")))
            foreach (string preset in new[] { "e3", "e4-125", "e4-15" })
                yield return ($"pack_floor_{preset}", prototypes, FloorPacks, preset);
    }

    private static ContentDatabase Load(string mods, string[] enabled, string? preset)
    {
        ContentDatabase content = ContentLoader.Load(new ContentLoadOptions
        {
            ContentRoot = Path.Combine(Root, "Content"), ModsRoot = Path.Combine(Root, mods), EnabledMods = enabled,
        });
        if (preset is null) return content;
        // content.Definitions.Ground = content.Ground.Preset(preset), by reflection (absent on main and on the camera head).
        object catalog = typeof(ContentDatabase).GetProperty("Ground")!.GetValue(content)!;
        object settings = catalog.GetType().GetMethod("Preset")!.Invoke(catalog, [preset])
            ?? throw new InvalidOperationException($"No preset {preset}.");
        typeof(DefinitionSet).GetProperty("Ground")!.SetValue(content.Definitions, settings);
        return content;
    }

    private static readonly FieldInfo? StrugglePressed = typeof(PlayerCommands).GetField("StrugglePressed");

    /// <summary>
    /// One scripted run. <paramref name="sturdy"/>: the player starts with a huge health, so that the run lasts its 30 s
    /// (unless the level ends) and the AI, the floor rules and the framing keep working the whole time.
    /// </summary>
    internal static string Trace(ContentDatabase content, LevelDefinition level, bool sturdy, int seconds = 30)
    {
        GameWorld world = GameWorld.Create(level, content.Definitions, seed: 7);
        var text = new StringBuilder();
        if (sturdy) world.Player.Health = 100000f;
        for (int i = 0; i < 60 * seconds; i++)
        {
            float t = i * Dt;
            object boxed = new PlayerCommands
            {
                Move = new Vector2(MathF.Cos(t * 0.7f), MathF.Sin(t * 0.5f)),
                AimTarget = world.Player.Position + new Vector2(MathF.Cos(t), MathF.Sin(t)) * 100f,
                AttackPressed = i % 24 == 0, AttackHeld = (i / 60) % 2 == 0,
                InteractPressed = i % 180 == 5, PickupOrThrowPressed = i % 300 == 11, ReloadPressed = i % 400 == 13,
            };
            StrugglePressed?.SetValue(boxed, i % 12 == 3);
            world.Step(Dt, (PlayerCommands)boxed);
            foreach (GameEvent e in world.Events) text.Append(e.GetType().Name).Append(';');
            world.ClearEvents();
            if (i % 30 == 29)
            {
                foreach (Actor a in world.Actors)
                    text.Append(FormattableString.Invariant($"|{a.Definition.Id}:{a.Position.X:F2},{a.Position.Y:F2}:{a.Health:F1}:{a.State}:{a.Weapon?.Definition.Id}"));
                text.Append('#').Append(world.Outcome).Append('\n');
            }

            if (world.Outcome != WorldOutcome.Playing) break;
        }

        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text.ToString())))[..16]
            + FormattableString.Invariant($" {world.Time:F2}s {world.Outcome}");
    }

    /// <summary>Every configuration, every valid level, natural and sturdy runs.</summary>
    internal static SortedDictionary<string, string> All()
    {
        var result = new SortedDictionary<string, string>(StringComparer.Ordinal);
        foreach ((string name, string mods, string[] enabled, string? preset) in Configurations())
        {
            ContentDatabase content = Load(mods, enabled, preset);
            foreach (string level in content.Levels.Keys.Order(StringComparer.Ordinal))
            {
                if (content.InvalidLevels.Contains(level)) continue;
                result[$"{name}/{level}"] = Trace(content, content.Levels[level], sturdy: false);
                result[$"{name}/{level}/sturdy"] = Trace(content, content.Levels[level], sturdy: true);
            }
        }

        // Targeted scenarios (R2 of the review of #46): the player alone walks up through the doors of row 13 of offices
        // into the tables of row 11. LEVEL-04 (#25) moves those tables: these two entries are EXPECTED to change then.
        ContentDatabase shipped = Load("Mods", [], null);
        foreach ((string id, Vector2 start, float seconds) in new[] { ("offices_door_14", new Vector2(14.5f, 15f), 4f), ("offices_under_table_13", new Vector2(13.5f, 12.5f), 2f) })
            result[$"scenario/{id}"] = Walk(shipped, "offices", start, new Vector2(0f, -1f), seconds);
        return result;
    }

    /// <summary>The player alone (enemies removed), from <paramref name="start"/> (tiles), walking along <paramref name="move"/>.</summary>
    internal static string Walk(ContentDatabase content, string levelId, Vector2 start, Vector2 move, float seconds)
    {
        LevelDefinition level = BodyWidthTests.Copy(content.Levels[levelId]);
        level.Actors.Clear();
        level.Player.Position = start;
        GameWorld world = GameWorld.Create(level, content.Definitions, seed: 7);
        var text = new StringBuilder();
        for (int i = 0; i < (int)(seconds * 60); i++)
        {
            world.Step(Dt, new PlayerCommands { Move = move, AimTarget = world.Player.Position + move * 50f });
            world.ClearEvents();
            if (i % 15 == 14) text.Append(FormattableString.Invariant($"{world.Player.Position.X:F2},{world.Player.Position.Y:F2};"));
        }

        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text.ToString())))[..16]
            + FormattableString.Invariant($" end {world.Player.Position.X / 32f:F2},{world.Player.Position.Y / 32f:F2} tiles");
    }

    [Fact]
    public void Write_the_references_when_asked()
    {
        if (Environment.GetEnvironmentVariable("PAIN_TRACE_WRITE") is not { Length: > 0 } path) return;
        File.WriteAllText(path, JsonSerializer.Serialize(All(), new JsonSerializerOptions { WriteIndented = true }));
    }

    private static readonly Lazy<SortedDictionary<string, string>> Current = new(All);

    private static Dictionary<string, string> References() =>
        JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(File.ReadAllText(SnapshotPath))!
            .Where(pair => !pair.Key.StartsWith('_'))
            .ToDictionary(pair => pair.Key, pair => pair.Value.GetString()!);

    private static void AssertSame(string prefix, Dictionary<string, string>? expectedChanges = null)
    {
        Dictionary<string, string> references = References().Where(p => p.Key.StartsWith(prefix, StringComparison.Ordinal)).ToDictionary();
        foreach ((string key, string value) in expectedChanges ?? []) references[key] = value;
        Assert.NotEmpty(references);
        var differences = references
            .Where(p => !Current.Value.TryGetValue(p.Key, out string? now) || now != p.Value)
            .Select(p => $"{p.Key}: reference {p.Value}, now {(Current.Value.TryGetValue(p.Key, out string? now) ? now : "missing")}")
            .ToList();
        Assert.True(differences.Count == 0, string.Join("\n", differences));
    }

    /// <summary>T1: the shipped profiles, without any prototype, play exactly as on main (and the targeted offices walks).</summary>
    [Fact]
    public void The_shipped_profiles_play_as_on_main() { AssertSame("profile_"); AssertSame("scenario/", WithLevel04()); }

    /// <summary>
    /// LEVEL-04 (#25, not integrated here) moves the tables of offices: once merged in, its own tests are in this assembly
    /// and the targeted walks must give the changes it expects (entry <c>_level04</c> of the snapshot), and only those.
    /// </summary>
    private static Dictionary<string, string>? WithLevel04()
    {
        if (typeof(IntegrationTraceTests).Assembly.GetType("TopDown.Tests.OfficesDoorTableTests") is null) return null;
        JsonElement expected = JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(File.ReadAllText(SnapshotPath))!["_level04"];
        return expected.EnumerateObject().ToDictionary(p => p.Name, p => p.Value.GetString()!);
    }

    /// <summary>T2: the camera pack alone (D by default) plays exactly as on its head e66f686.</summary>
    [Fact]
    public void The_camera_pack_alone_plays_as_on_its_head() => AssertSame("pack_camera/");

    /// <summary>T3: the floor packs alone, under each preset, play exactly as on their head 8460f8b under the same preset.</summary>
    [Fact]
    public void The_floor_packs_alone_play_as_on_their_head_under_each_preset() => AssertSame("pack_floor_");

    /// <summary>
    /// INTEGRATION-01/E1: e4-15 is the floor pack's default on this branch. Without a preset, the pack plays exactly as
    /// 8460f8b under its e4-15 preset, and no longer as 8460f8b's own default (e4-125).
    /// </summary>
    [Fact]
    public void Without_a_preset_the_floor_packs_play_e4_15()
    {
        ContentDatabase content = Load(Path.Combine("tools", "Prototypes"), FloorPacks, null);
        Dictionary<string, string> references = References();
        int checkedLevels = 0, differFrom125 = 0;
        foreach (string level in content.Levels.Keys.Order(StringComparer.Ordinal))
        {
            if (content.InvalidLevels.Contains(level)) continue;
            string now = Trace(content, content.Levels[level], sturdy: true);
            Assert.Equal(references[$"pack_floor_e4-15/{level}/sturdy"], now);
            if (references[$"pack_floor_e4-125/{level}/sturdy"] != now) differFrom125++;
            checkedLevels++;
        }

        Assert.True(checkedLevels >= 26);
        Assert.True(differFrom125 > 0, "the default must no longer be e4-125");
    }
}
