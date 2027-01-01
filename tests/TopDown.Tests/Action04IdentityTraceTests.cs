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
/// ACTION-04/E1 (mengpo1/pain#54), T1: Normal is the identity. Three configurations are compared, at equal machine, seeds,
/// scenes and modifiers: (a) the integrated base fb9ce69, (b) E1 WITHOUT any difficulty.json, (c) E1 WITH Normal, both
/// from the pack action04 (Normal, empty) and from an isolated fixture that lists every configurable key at exactly 1
/// and the duo escapable. A scripted run of every level (30 s, seed 7, fixed commands, natural and sturdy), under no
/// modifier and under each shipped modifier, is reduced to a fingerprint, followed by the number of draws taken from
/// BOTH random generators (the world's and the floor's). The references are written by THIS file run unchanged on fb9ce69
/// (<c>PAIN_A04_WRITE=path</c>, tools/ci/portable_references.py, anomaly #50): it reads nothing of
/// E1 except by reflection. Simulation only.
/// </summary>
public class Action04IdentityTraceTests
{
    private const float Dt = 1f / 60f;
    private const int Seed = 7;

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
    /// One file for every machine (anomaly #50): the base given the portable functions, and nothing else
    /// (tools/ci/portable_references.py). The older action04_identity.json, tied to one maths library, is kept as it was.
    /// </summary>
    private static string SnapshotPath => Path.Combine(Root, "tests", "TopDown.Tests", "Snapshots", "portable_action04_identity.json");

    /// <summary>The same runs to the bit: position, facing, speed and health of every character at every step.</summary>
    private static string ExactPath => Path.Combine(Root, "tests", "TopDown.Tests", "Snapshots", "portable_action04_exact.json");

    /// <summary>The integration chain of main (camera D, floor e4-15, combined pack).</summary>
    internal static readonly string[] Chain = ["action02", "action03", "action03e1", "action03e2", "action03e3", "action03e4", "integration01"];

    internal const string ExplicitFixture = "a04_normal_explicit";

    /// <summary>Configuration name, mods folder, mods, whether every shipped modifier is also played.</summary>
    private static IEnumerable<(string Name, string Mods, string[] Enabled, bool Modifiers)> BaseConfigurations()
    {
        string prototypes = Path.Combine("tools", "Prototypes");
        yield return ("profile_action", "Mods", [], true);
        yield return ("profile_noct", "Mods", ["noct_prototype"], false);
        yield return ("profile_signal", "Mods", ["noct_inspired"], false);
        yield return ("chain", prototypes, Chain, true);
    }

    /// <summary>The E1 configurations with a difficulty.json, and the base configuration whose references they must give.</summary>
    private static IEnumerable<(string Name, string Reference, Func<ContentDatabase> Load)> NormalConfigurations()
    {
        string prototypes = Path.Combine(Root, "tools", "Prototypes");
        yield return ("chain+action04", "chain", () => LoadFrom(prototypes, [.. Chain, "action04"]));
        yield return ("chain+explicit", "chain", () => LoadFrom(FixtureRoot(includeChain: true), [.. Chain, ExplicitFixture]));
        yield return ("profile_action+explicit", "profile_action", () => LoadFrom(FixtureRoot(includeChain: false), [ExplicitFixture]));
    }

    internal static ContentDatabase LoadFrom(string modsRoot, string[] enabled) => ContentLoader.Load(new ContentLoadOptions
    {
        ContentRoot = Path.Combine(Root, "Content"), ModsRoot = modsRoot, EnabledMods = enabled,
    });

    /// <summary>A mods folder with the fixture of Data/Action04 (and, when asked, copies of the integration chain).</summary>
    internal static string FixtureRoot(bool includeChain)
    {
        string root = Path.Combine(Path.GetTempPath(), $"pain-a04-{Environment.ProcessId}-{(includeChain ? "chain" : "alone")}");
        if (Directory.Exists(root)) return root;
        string staging = root + ".tmp" + Guid.NewGuid().ToString("N");
        Copy(Path.Combine(Root, "tests", "TopDown.Tests", "Data", "Action04"), staging);
        if (includeChain)
            foreach (string pack in Chain) Copy(Path.Combine(Root, "tools", "Prototypes", pack), Path.Combine(staging, pack));
        try { Directory.Move(staging, root); } catch (IOException) { Directory.Delete(staging, true); }
        return root;
    }

    private static void Copy(string from, string to)
    {
        Directory.CreateDirectory(to);
        foreach (string file in Directory.GetFiles(from)) File.Copy(file, Path.Combine(to, Path.GetFileName(file)));
        foreach (string directory in Directory.GetDirectories(from)) Copy(directory, Path.Combine(to, Path.GetFileName(directory)));
    }

    /// <summary>
    /// ACTION-04/E3b R1, R2, R3 (the player takes two punches) and R4 (one press executes): the changes the owner asked in Normal too, switched off here so that everything else is still held to
    /// the base, run by run. What they change, and nothing else: Action04E3bNormalTests. By reflection: absent on the base.
    /// </summary>
    internal static void SetAsideTheAskedChanges(ContentDatabase content)
    {
        object? punches = typeof(DefinitionSet).GetProperty("Punches")?.GetValue(content.Definitions);
        punches?.GetType().GetProperty("SpeedKept")!.SetValue(punches, null);
        ((System.Collections.IDictionary?)punches?.GetType().GetProperty("Actors")!.GetValue(punches))?.Remove("player");
        if (content.Definitions.Ground is { } ground)
        {
            foreach (var actor in ground.Actors.Values) actor.GetType().GetProperty("DiesWhenMounted")?.SetValue(actor, null);
            ((System.Collections.IList?)ground.Struggle.GetType().GetProperty("SinglePress")?.GetValue(ground.Struggle))?.Clear();
        }
    }

    /// <summary>The scenes of tools/Prototypes/action04, listed one by one: any other new scene would make T1 fail.</summary>
    private static readonly string[] AddedScenes = ["a04_assomme", "a04_perception", "a04_portee", "a04_angle", "a04_bruit", "a04_alerte", "a04_poing", "a04_poings_deux", "a04_poings_temoins", "a04_chien", "a04_chien_interrompu"];

    private static readonly FieldInfo? StrugglePressed = typeof(PlayerCommands).GetField("StrugglePressed");

    /// <summary>One scripted run (the script of IntegrationTraceTests), its fingerprint and the draws of both generators.</summary>
    internal static string Trace(ContentDatabase content, LevelDefinition level, ModifierDefinition? modifier, bool sturdy,
        Func<LevelDefinition, DefinitionSet, int, ModifierDefinition?, GameWorld>? create = null, IncrementalHash? exact = null)
    {
        // ACTION-04/E2: the world can come from another factory (the one of the play screen), same seed and script.
        GameWorld world = create is null ? GameWorld.Create(level, content.Definitions, seed: Seed, modifier: modifier) : create(level, content.Definitions, Seed, modifier);
        var text = new StringBuilder();
        if (sturdy) world.Player.Health = 100000f;
        for (int i = 0; i < 60 * 30; i++)
        {
            float t = i * Dt;
            object boxed = new PlayerCommands
            {
                Move = new Vector2((float)Math.Cos(t * 0.7f), (float)Math.Sin(t * 0.5f)),
                AimTarget = world.Player.Position + new Vector2((float)Math.Cos(t), (float)Math.Sin(t)) * 100f,
                AttackPressed = i % 24 == 0, AttackHeld = (i / 60) % 2 == 0,
                InteractPressed = i % 180 == 5, PickupOrThrowPressed = i % 300 == 11, ReloadPressed = i % 400 == 13,
            };
            StrugglePressed?.SetValue(boxed, i % 12 == 3);
            world.Step(Dt, (PlayerCommands)boxed);
            foreach (GameEvent e in world.Events) text.Append(e.GetType().Name).Append(';');
            world.ClearEvents();
            if (exact is not null)
                foreach (Actor a in world.Actors)
                    foreach (float value in (ReadOnlySpan<float>)[a.Position.X, a.Position.Y, a.Facing, a.Velocity.X, a.Velocity.Y, a.Health])
                        exact.AppendData(BitConverter.GetBytes(value));
            if (i % 30 == 29)
            {
                foreach (Actor a in world.Actors)
                    text.Append(FormattableString.Invariant($"|{a.Definition.Id}:{a.Position.X:F2},{a.Position.Y:F2}:{a.Health:F1}:{a.State}:{a.Weapon?.Definition.Id}"));
                text.Append('#').Append(world.Outcome).Append('\n');
            }

            if (world.Outcome != WorldOutcome.Playing) break;
        }

        (long worldDraws, long groundDraws) = Draws(world);
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text.ToString())))[..16]
            + FormattableString.Invariant($" {world.Time:F2}s {world.Outcome} rng {worldDraws}/{groundDraws}");
    }

    /// <summary>
    /// Draws taken so far from the world's generator and from the floor's (-1: no floor rules). Found by matching what each
    /// generator gives next against a fresh one of the same seed: identical counts and next values mean the generators
    /// went through exactly the same draws. Consumes the generators (call at the end of a run).
    /// </summary>
    internal static (long World, long Ground) Draws(GameWorld world)
    {
        long ground = -1;
        if (world.Ground is { } system
            && typeof(TopDown.Core.Ground.GroundSystem).GetField("_random", BindingFlags.NonPublic | BindingFlags.Instance)?.GetValue(system) is Random floor)
            ground = Position(floor, unchecked(Seed * 31 + 0x5A17));
        return (Position(world.Random, Seed), ground);
    }

    private static long Position(Random used, int seed)
    {
        int[] next = [used.Next(), used.Next(), used.Next(), used.Next()];
        var fresh = new Random(seed);
        var window = new int[4];
        for (int k = 0; k < 4; k++) window[k] = fresh.Next();
        for (long draws = 0; draws < 50_000_000; draws++)
        {
            int at = (int)(draws % 4);
            bool same = true;
            for (int k = 0; k < 4 && same; k++) same = window[(at + k) % 4] == next[k];
            if (same) return draws;
            window[at] = fresh.Next();
        }

        throw new InvalidOperationException("Generator position not found.");
    }

    private static IEnumerable<(string Key, ModifierDefinition? Modifier)> Modifiers(ContentDatabase content, bool all)
    {
        yield return ("none", null);
        if (!all) yield break;
        foreach (string id in content.Definitions.Modifiers.Keys.Order(StringComparer.Ordinal))
            yield return (id, content.Definitions.Modifiers[id]);
    }

    /// <summary>Every level of one configuration, natural and sturdy, under each modifier asked.</summary>
    internal static void Play(ContentDatabase content, string name, bool modifiers, IDictionary<string, string> into, Func<string, bool>? levels = null, IDictionary<string, string>? exact = null)
    {
        foreach ((string modifierKey, ModifierDefinition? modifier) in Modifiers(content, modifiers))
        {
            foreach (string level in content.Levels.Keys.Order(StringComparer.Ordinal))
            {
                if (content.InvalidLevels.Contains(level) || levels?.Invoke(level) == false) continue;
                foreach (bool sturdy in new[] { false, true })
                {
                    string key = $"{name}/{modifierKey}/{level}{(sturdy ? "/sturdy" : "")}";
                    using IncrementalHash? bits = exact is null ? null : IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
                    into[key] = Trace(content, content.Levels[level], modifier, sturdy, exact: bits);
                    if (bits is not null) exact![key] = Convert.ToHexString(bits.GetHashAndReset())[..16];
                }
            }
        }
    }

    internal static (SortedDictionary<string, string> Traces, SortedDictionary<string, string> Exact) AllBase()
    {
        var result = new SortedDictionary<string, string>(StringComparer.Ordinal);
        var exact = new SortedDictionary<string, string>(StringComparer.Ordinal);
        foreach ((string name, string mods, string[] enabled, bool modifiers) in BaseConfigurations())
            Play(LoadFrom(Path.Combine(Root, mods), enabled), name, modifiers, result, exact: exact);
        return (result, exact);
    }

    [Fact]
    public void Write_the_references_when_asked()
    {
        if (Environment.GetEnvironmentVariable("PAIN_A04_WRITE") is not { Length: > 0 } path) return;
        var options = new JsonSerializerOptions { WriteIndented = true };
        File.WriteAllText(path, JsonSerializer.Serialize(NoFile.Value.Traces, options));
        File.WriteAllText(path + ".exact", JsonSerializer.Serialize(NoFile.Value.Exact, options));
    }

    private static Dictionary<string, string> References(string? path = null) =>
        JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(File.ReadAllText(path ?? SnapshotPath))!
            .Where(pair => !pair.Key.StartsWith('_'))
            .ToDictionary(pair => pair.Key, pair => pair.Value.GetString()!);

    private static readonly Lazy<(SortedDictionary<string, string> Traces, SortedDictionary<string, string> Exact)> NoFile = new(AllBase);

    /// <summary>
    /// These comparisons only make sense on E1 and later: they FAIL (never pass silently) where the difficulty model is
    /// missing. On the base, the reference script only runs <see cref="Write_the_references_when_asked"/>.
    /// </summary>
    private static void RequireE1() =>
        Assert.True(typeof(DefinitionSet).GetProperty("Difficulty") is not null, "The difficulty model is missing: these comparisons cannot run here.");

    /// <summary>The number of references of the base (4 configurations, every level, natural and sturdy, modifiers).</summary>
    internal const int BaseReferences = 496;

    /// <summary>The same keys in both directions (none missing, none extra), then the same values.</summary>
    internal static void AssertSame(IReadOnlyDictionary<string, string> expected, IReadOnlyDictionary<string, string> now)
    {
        Assert.NotEmpty(expected);
        var missing = expected.Keys.Where(k => !now.ContainsKey(k)).Order(StringComparer.Ordinal).ToList();
        var extra = now.Keys.Where(k => !expected.ContainsKey(k)).Order(StringComparer.Ordinal).ToList();
        Assert.True(missing.Count == 0 && extra.Count == 0,
            $"{missing.Count} missing, {extra.Count} extra:\n" + string.Join("\n", missing.Select(k => "missing " + k).Concat(extra.Select(k => "extra " + k)).Take(40)));
        var differences = expected
            .Where(p => now[p.Key] != p.Value)
            .Select(p => $"{p.Key}: reference {p.Value}, now {now[p.Key]}")
            .ToList();
        Assert.True(differences.Count == 0, $"{differences.Count} of {expected.Count} differ:\n" + string.Join("\n", differences.Take(40)));
    }

    /// <summary>The comparison itself: a missing entry, an extra entry or a different value each make it fail.</summary>
    [Fact]
    public void The_comparison_fails_on_a_missing_an_extra_or_a_different_entry()
    {
        var reference = new Dictionary<string, string> { ["a"] = "1", ["b"] = "2" };
        AssertSame(reference, new Dictionary<string, string> { ["a"] = "1", ["b"] = "2" });
        Assert.ThrowsAny<Xunit.Sdk.XunitException>(() => AssertSame(reference, new Dictionary<string, string> { ["a"] = "1" }));
        Assert.ThrowsAny<Xunit.Sdk.XunitException>(() => AssertSame(reference, new Dictionary<string, string> { ["a"] = "1", ["b"] = "2", ["c"] = "3" }));
        Assert.ThrowsAny<Xunit.Sdk.XunitException>(() => AssertSame(reference, new Dictionary<string, string> { ["a"] = "1", ["b"] = "3" }));
        Assert.ThrowsAny<Xunit.Sdk.XunitException>(() => AssertSame(new Dictionary<string, string>(), new Dictionary<string, string>()));
    }

    /// <summary>The reference file has exactly the entries this file produces on the base, nothing more, nothing less.</summary>
    [Fact]
    public void The_references_cover_exactly_the_base_runs()
    {
        RequireE1();
        Dictionary<string, string> references = References();
        Assert.Equal(BaseReferences, references.Count);
        Assert.Equal(references.Keys.Order(StringComparer.Ordinal), NoFile.Value.Traces.Keys);
    }

    /// <summary>(b) = (a): E1 without any difficulty.json, every configuration and modifier, fingerprints and draws.</summary>
    [Fact]
    public void Without_a_difficulty_file_every_run_is_the_base_one()
    {
        RequireE1();
        Dictionary<string, string> references = References();
        DefinitionSet shipped = LoadFrom(Path.Combine(Root, "Mods"), []).Definitions;
        Assert.Null(typeof(DefinitionSet).GetProperty("Difficulty")!.GetValue(shipped));
        AssertSame(references, NoFile.Value.Traces);
    }

    /// <summary>
    /// Anomaly #50: the same runs give the same bits on every machine. Only the last bit of a function has to change for this
    /// to fail, long before a fingerprint (rounded to two decimals) shows it.
    /// </summary>
    [Fact]
    public void Every_run_is_the_same_to_the_bit_on_every_machine() => AssertSame(References(ExactPath), NoFile.Value.Exact);

    /// <summary>(c) = (a): E1 with Normal (pack action04, explicit fixture), every level and modifier, fingerprints and draws.</summary>
    [Theory]
    [InlineData("chain+action04")]
    [InlineData("chain+explicit")]
    [InlineData("profile_action+explicit")]
    public void With_normal_every_run_is_the_base_one(string configuration)
    {
        RequireE1();
        (string name, string reference, Func<ContentDatabase> load) = NormalConfigurations().Single(c => c.Name == configuration);
        ContentDatabase content = load();
        Assert.Empty(content.Diagnostics.Errors);
        SetAsideTheAskedChanges(content);
        object? level = content.Definitions.GetType().GetProperty("Difficulty")!.GetValue(content.Definitions);
        Assert.NotNull(level);
        Assert.Equal("normal", level!.GetType().GetProperty("Name")!.GetValue(level));
        var now = new SortedDictionary<string, string>(StringComparer.Ordinal);
        // The scenes the pack action04 brings since E3a do not exist on the base: Action04E3Tests compares them on their own.
        Play(content, reference, modifiers: true, now, level => !AddedScenes.Contains(level));
        Dictionary<string, string> expected = References().Where(p => p.Key.StartsWith(reference + "/", StringComparison.Ordinal)).ToDictionary();
        Assert.Equal(reference == "chain" ? 408 : 60, expected.Count);
        AssertSame(expected, now);
    }
}
