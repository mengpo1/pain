using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using TopDown.Content;
using TopDown.Content.Json;
using TopDown.Core.Definitions;

namespace TopDown.Tests;

/// <summary>
/// The thermal profiles (noct, signal) load their definitions on top of the base pack, field by field.
/// Retuning the action pack must not reach them: every value they actually load (definitions, rules,
/// camera, feel, theme, animations, levels) is compared with a snapshot taken from the content as it
/// was before the action pack was calibrated (commit 2285c08).
/// </summary>
public class ThermalProfileTests
{
    private static readonly (string Profile, string Mod)[] Profiles = [("noct", "noct_prototype"), ("signal", "noct_inspired")];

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

    private static string SnapshotPath => Path.Combine(RepositoryRoot, "tests", "TopDown.Tests", "Snapshots", "thermal_profiles.json");

    private static ContentDatabase Load(string root, string mod) => ContentLoader.Load(new ContentLoadOptions
    {
        ContentRoot = Path.Combine(root, "Content"),
        ModsRoot = Path.Combine(root, "Mods"),
        EnabledMods = [mod],
    });

    private static readonly JsonSerializerOptions FingerprintOptions = new(ContentJson.Options) { WriteIndented = false };

    private static string Hash(object? value)
    {
        string json = JsonSerializer.Serialize(value, value?.GetType() ?? typeof(object), FingerprintOptions);
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(json)))[..16];
    }

    /// <summary>One entry per loaded value ("weapon:rifle", "game", "animation:actor.player.getup"…) and a hash of its JSON.</summary>
    internal static SortedDictionary<string, string> Fingerprint(ContentDatabase content)
    {
        JsonSerializerOptions options = FingerprintOptions;
        var result = new SortedDictionary<string, string>(StringComparer.Ordinal);
        void Add(string key, object? value) => result[key] = Hash(value);

        DefinitionSet definitions = content.Definitions;
        foreach ((string id, WeaponDefinition weapon) in definitions.Weapons) Add($"weapon:{id}", weapon);
        foreach ((string id, ActorDefinition actor) in definitions.Actors) Add($"actor:{id}", actor);
        foreach ((string id, TileDefinition tile) in definitions.Tiles) Add($"tile:{id}", tile);
        foreach ((string id, DoorDefinition door) in definitions.Doors) Add($"door:{id}", door);
        foreach ((string id, ModifierDefinition modifier) in definitions.Modifiers) Add($"modifier:{id}", modifier);
        foreach ((string id, LevelDefinition level) in content.Levels) Add($"level:{id}", level);
        foreach ((string id, AnimationDefinition animation) in content.Assets.Animations) Add($"animation:{id}", animation);
        Add("rules", WithoutInertInheritance(definitions.Rules, definitions.Rules, options));
        Add("game", WithoutInertInheritance(content.Game, definitions.Rules, options, "rules"));
        Add("theme", content.Theme);
        return result;
    }

    /// <summary>
    /// Rules the thermal profiles inherit from the action pack but cannot use: knockdown points (SCORE-01,
    /// 100 in the action pack) only count when the score is on, and it is off in both profiles. Left out of the
    /// fingerprint while that holds; <see cref="The_thermal_profiles_inherit_the_knockdown_points_with_the_score_off"/>
    /// checks that it does, and <c>ScoreFeedbackTests</c> that nothing scores in their levels.
    /// </summary>
    private static readonly string[][] InertWhenScoreIsOff = [["score", "points", "knockdown"]];

    /// <summary>
    /// <paramref name="value"/> as JSON, without the inert inherited rules when the score is off.
    /// <paramref name="rulesPath"/> leads to the rules inside it (game.json holds them under "rules").
    /// </summary>
    private static JsonNode? WithoutInertInheritance(object value, GameRules rules, JsonSerializerOptions options, params string[] rulesPath)
    {
        JsonNode? node = JsonSerializer.SerializeToNode(value, value.GetType(), options);
        if (rules.Score.Enabled || node is null) return node;
        foreach (string[] path in InertWhenScoreIsOff)
        {
            string[] full = [.. rulesPath.Select(Name), .. path.Select(Name)];
            JsonNode? parent = node;
            foreach (string part in full[..^1]) parent = parent?[part];
            (parent as JsonObject)?.Remove(full[^1]);
        }

        return node;

        string Name(string name) => options.PropertyNamingPolicy?.ConvertName(name) ?? name;
    }

    [Theory]
    [InlineData("noct_prototype")]
    [InlineData("noct_inspired")]
    public void The_thermal_profiles_inherit_the_knockdown_points_with_the_score_off(string mod)
    {
        GameRules rules = Load(RepositoryRoot, mod).Definitions.Rules;

        Assert.False(rules.Score.Enabled);
        Assert.Equal(100, rules.Score.Points["knockdown"]);
    }

    /// <summary>
    /// Props of action pack levels moved for the action pack's thin walls (LEVEL-01, LEVEL-02): their place
    /// before and the approved place after. The thermal profiles load these levels but do not offer them (neither in their
    /// campaign nor among their extra levels, see <see cref="The_thermal_profiles_do_not_offer_the_adjusted_action_levels"/>);
    /// they can still be started from the command line (<c>--level</c>), a development use where the moved prop
    /// may overlap their full walls. While they are not offered, the level is compared with these props back at
    /// their place before, after checking that they stand exactly at their approved place: everything else must
    /// be as before, and the props cannot drift unnoticed.
    /// </summary>
    private static readonly MovedProp[] MovedActionProps =
    [
        new("first_night", "prop.plant", new(11f, 1f), new(10.625f, 0.625f)),
        new("warehouse", "prop.plant", new(39f, 20f), new(38.625f, 19.625f)),
        new("warehouse", "prop.plant", new(46f, 20f), new(46.375f, 19.625f)),
        new("offices", "prop.plant", new(10f, 1f), new(9.625f, 0.625f)),
        new("offices", "prop.plant", new(42f, 12f), new(42.375f, 12.375f)),
    ];

    private static IEnumerable<string> AdjustedActionLevels => MovedActionProps.Select(p => p.Level).Distinct();

    /// <summary>
    /// The 15 props of <c>demo</c> put against the faces of the full walls (LEVEL-03B, mengpo1/pain#14): their place
    /// before and the approved place after. Since SIGNAL-01, neither thermal profile offers <c>demo</c>: the moves go
    /// through the same rule as <see cref="MovedActionProps"/>, and only while the profile does not offer it.
    /// </summary>
    private static readonly MovedProp[] MovedDemoProps =
    [
        new("demo", "prop.plant", new(13.2f, 1.8f), new(14.1f, 0.9f)),
        new("demo", "prop.counter", new(18.6f, 1.5f), new(18.5f, 0.9f)),
        new("demo", "prop.stove", new(21.6f, 1.5f), new(21.6f, 0.9f)),
        new("demo", "prop.fridge", new(24.3f, 1.6f), new(25.1f, 0.9f)),
        new("demo", "prop.chair", new(19.6f, 7.4f), new(19.6f, 7.25f)),
        new("demo", "prop.chair", new(21.4f, 7.4f), new(21.4f, 7.25f)),
        new("demo", "prop.bar", new(35f, 1.5f), new(35f, 0.9f)),
        new("demo", "prop.arcade", new(37.8f, 6.4f), new(38.1f, 6.4f)),
        new("demo", "prop.arcade", new(37.8f, 7.6f), new(38.1f, 7.6f)),
        new("demo", "prop.plant", new(27.8f, 8.4f), new(26.9f, 9.1f)),
        new("demo", "prop.plant", new(1.8f, 11.8f), new(0.9f, 10.9f)),
        new("demo", "prop.plant", new(13.2f, 11.8f), new(14.1f, 10.9f)),
        new("demo", "prop.bathtub", new(19.4f, 12.6f), new(20f, 12.5f)),
        new("demo", "prop.plant", new(37.8f, 16.6f), new(38.1f, 17.1f)),
        new("demo", "prop.dumpster", new(36.6f, 19.6f), new(37.55f, 18.95f)),
    ];

    /// <summary>
    /// The six tables of row 11 of <c>offices</c> moved half a tile higher, out of reach of the open leaves of the doors
    /// below them (LEVEL-04, mengpo1/pain#21, IA-02/E0 decision D3): their place before and the approved place after.
    /// Neither thermal profile offers <c>offices</c>: the moves go through the same rule as <see cref="MovedActionProps"/>.
    /// </summary>
    private static readonly MovedProp[] MovedOfficesTables =
    [
        new("offices", "prop.table", new(13.5f, 11f), new(13.5f, 10.5f)),
        new("offices", "prop.table", new(18.5f, 11f), new(18.5f, 10.5f)),
        new("offices", "prop.table", new(23.5f, 11f), new(23.5f, 10.5f)),
        new("offices", "prop.table", new(28.5f, 11f), new(28.5f, 10.5f)),
        new("offices", "prop.table", new(33.5f, 11f), new(33.5f, 10.5f)),
        new("offices", "prop.table", new(38.5f, 11f), new(38.5f, 10.5f)),
    ];

    private static IEnumerable<MovedProp> AllMoves => MovedActionProps.Concat(MovedDemoProps).Concat(MovedOfficesTables);

    /// <summary>
    /// The only change allowed in a profile's "game" entry (SIGNAL-01B, mengpo1/pain#18): Signal offers only its own
    /// levels. Its game.json declares "extraLevels": [], where in the reference (2285c08) it inherited the action
    /// pack's ["arena", "demo"]. The value must be exactly the approved one; with the reference value put back (and
    /// restored afterwards), the rest of "game" must match the reference. Noct has no such entry: its "game" is
    /// compared as it is.
    /// </summary>
    private static readonly (string Profile, string[] Before, string[] After)[] DeclaredExtraLevels = [("signal", ["arena", "demo"], [])];

    private sealed record MovedProp(string Level, string Sprite, System.Numerics.Vector2 Before, System.Numerics.Vector2 After);

    /// <summary>
    /// The moves by which a profile's level may differ from the reference, or null when it must match it exactly:
    /// only the declared moves of a level the profile does not offer. A level it offers has no derogation.
    /// </summary>
    private static MovedProp[]? DeclaredMoves(string profile, ContentDatabase content, string level)
    {
        MovedProp[] moves = AllMoves.Where(p => p.Level == level).ToArray();
        if (moves.Length == 0) return null;
        return Offered(content, level) ? null : moves;
    }

    /// <summary>
    /// Hash of <paramref name="level"/> with its moved props back at their place before, once checked that each
    /// stands exactly at its approved place; null, with the <paramref name="problem"/>, when one does not.
    /// </summary>
    private static string? HashAsBefore(LevelDefinition level, IReadOnlyList<MovedProp> moves, out string? problem)
    {
        problem = null;
        // Each moved prop is found by its sprite at its approved place: one that drifted is missing here.
        var moved = new List<(LevelProp Prop, MovedProp Move)>();
        foreach (MovedProp move in moves)
        {
            List<LevelProp> found = level.Props.Where(prop => prop.Sprite == move.Sprite && prop.Position == move.After).ToList();
            if (found.Count != 1)
            {
                problem = $"{found.Count} {move.Sprite} at its approved place {move.After}";
                return null;
            }

            moved.Add((found[0], move));
        }

        foreach (var m in moved) m.Prop.Position = m.Move.Before;
        try
        {
            return Hash(level);
        }
        finally
        {
            foreach (var m in moved) m.Prop.Position = m.Move.After;
        }
    }

    /// <summary>Offered to the player: in the campaign or among the extra levels of the menu (not --level).</summary>
    private static bool Offered(ContentDatabase content, string level) =>
        content.Game.Campaign.Contains(level) || content.Game.ExtraLevels.Contains(level);

    [Theory]
    [InlineData("noct_prototype")]
    [InlineData("noct_inspired")]
    public void The_thermal_profiles_do_not_offer_the_adjusted_action_levels(string mod)
    {
        ContentDatabase content = Load(RepositoryRoot, mod);

        Assert.All(AdjustedActionLevels, level => Assert.False(Offered(content, level), $"{mod} offers {level}"));
    }

    /// <summary>
    /// Each thermal profile offers only its own levels; the levels with declared moves are offered by neither and
    /// stay loaded (technical launches with --level). Hence the moves of demo go through the rule of the levels a
    /// profile does not offer, in Signal as in Noct.
    /// </summary>
    [Fact]
    public void The_thermal_profiles_offer_only_their_own_levels()
    {
        ContentDatabase signal = Load(RepositoryRoot, "noct_inspired");
        ContentDatabase noct = Load(RepositoryRoot, "noct_prototype");
        Assert.Equal(["outpost", "tunnels"], signal.Game.Campaign);
        Assert.Empty(signal.Game.ExtraLevels);
        Assert.Equal(["installation"], noct.Game.Campaign);
        Assert.Equal(["noct_demo"], noct.Game.ExtraLevels);
        Assert.All(AllMoves.Select(p => p.Level).Distinct(), level =>
        {
            Assert.False(Offered(signal, level), $"signal offers {level}");
            Assert.False(Offered(noct, level), $"noct offers {level}");
            Assert.True(signal.Levels.ContainsKey(level) && noct.Levels.ContainsKey(level), $"{level} is no longer loaded");
        });
    }

    private static JsonObject Snapshot() => JsonNode.Parse(File.ReadAllText(SnapshotPath))!.AsObject();

    /// <summary>
    /// Every way the content a profile loads differs from the reference, after the declared moves only.
    /// <paramref name="normalised"/> receives the entries that went through declared moves.
    /// </summary>
    private static List<string> Differences(string profile, ContentDatabase content, JsonObject before, List<string>? normalised = null)
    {
        var differences = new List<string>();
        SortedDictionary<string, string> now = Fingerprint(content);
        foreach ((string key, JsonNode? hash) in before)
        {
            if (key == "game" && DeclaredExtraLevels.Where(d => d.Profile == profile).ToArray() is [var declared])
            {
                normalised?.Add(key);
                if (!content.Game.ExtraLevels.SequenceEqual(declared.After))
                {
                    differences.Add($"{profile}: game: extraLevels [{string.Join(", ", content.Game.ExtraLevels)}] instead of the approved [{string.Join(", ", declared.After)}]");
                    continue;
                }

                List<string> now0 = content.Game.ExtraLevels;
                content.Game.ExtraLevels = [.. declared.Before];
                try
                {
                    if (Hash(WithoutInertInheritance(content.Game, content.Definitions.Rules, FingerprintOptions, "rules")) != hash!.GetValue<string>())
                        differences.Add($"{profile}: game changed beyond its declared extraLevels");
                }
                finally
                {
                    content.Game.ExtraLevels = now0;
                }

                continue;
            }

            string? id = key.StartsWith("level:", StringComparison.Ordinal) ? key[6..] : null;
            if (id is not null && DeclaredMoves(profile, content, id) is { } moves && content.Levels.TryGetValue(id, out LevelDefinition? adjusted))
            {
                normalised?.Add(key);
                string? asBefore = HashAsBefore(adjusted, moves, out string? problem);
                if (problem is not null) differences.Add($"{profile}: {key}: {problem}");
                else if (asBefore != hash!.GetValue<string>()) differences.Add($"{profile}: {key} changed beyond its moved props");
                continue;
            }

            if (!now.TryGetValue(key, out string? current)) differences.Add($"{profile}: {key} no longer loaded");
            else if (current != hash!.GetValue<string>()) differences.Add($"{profile}: {key} changed");
        }

        foreach (string key in now.Keys.Where(k => !before.ContainsKey(k))) differences.Add($"{profile}: {key} is new");
        return differences;
    }

    [Fact]
    public void The_thermal_profiles_load_exactly_what_they_loaded_before_the_calibration()
    {
        JsonObject snapshot = Snapshot();
        var differences = new List<string>();
        var normalised = new Dictionary<string, List<string>>();
        foreach ((string profile, string mod) in Profiles)
        {
            normalised[profile] = [];
            ContentDatabase content = Load(RepositoryRoot, mod);
            SortedDictionary<string, string> loaded = Fingerprint(content);
            differences.AddRange(Differences(profile, content, snapshot[profile]!.AsObject(), normalised[profile]));
            // The comparison puts back every value it changed for a moment (props, extraLevels).
            Assert.Equal(loaded, Fingerprint(content));
        }

        Assert.True(differences.Count == 0, string.Join(Environment.NewLine, differences));
        // Only the declared entries go through a declared change; every other entry is compared as it is.
        Assert.Equal(["game", "level:demo", "level:first_night", "level:offices", "level:warehouse"], normalised["signal"].Order());
        Assert.Equal(["level:demo", "level:first_night", "level:offices", "level:warehouse"], normalised["noct"].Order());
    }

    /// <summary>
    /// The guard catches every change outside the declared ones (mengpo1/pain#18): demo or arena offered again in
    /// Signal, its campaign, theme, rules or another game field changed, a prop moved or added, an action level
    /// offered in Noct. Each case names every entry that must report it.
    /// </summary>
    [Theory]
    [InlineData("signal", "a moved prop drifts", "level:demo")]
    [InlineData("signal", "a prop is added", "level:demo")]
    [InlineData("signal", "a size changes", "level:demo")]
    [InlineData("signal", "another prop moves", "level:demo")]
    [InlineData("signal", "a prop of another loaded level moves", "level:arena")]
    [InlineData("signal", "a prop of its campaign moves", "level:outpost")]
    [InlineData("signal", "a prop of an adjusted level moves", "level:first_night")]
    [InlineData("signal", "demo becomes offered again", "game", "level:demo")]
    [InlineData("signal", "arena becomes offered again", "game")]
    [InlineData("signal", "demo and arena become offered again", "game", "level:demo")]
    [InlineData("signal", "the campaign changes", "game")]
    [InlineData("signal", "an action level joins the campaign", "game", "level:first_night")]
    [InlineData("signal", "the theme changes", "game", "theme")]
    [InlineData("signal", "a rule changes", "game", "rules")]
    [InlineData("signal", "the menu music changes", "game")]
    [InlineData("signal", "the camera changes", "game")]
    [InlineData("signal", "another offices table moves", "level:offices")]
    [InlineData("signal", "a moved offices table is resized", "level:offices")]
    [InlineData("signal", "a table is added at a moved table's place", "level:offices")]
    [InlineData("noct", "a moved prop drifts", "level:demo")]
    [InlineData("noct", "a size changes", "level:demo")]
    [InlineData("noct", "a prop of another loaded level moves", "level:arena")]
    [InlineData("noct", "demo becomes offered", "game", "level:demo")]
    [InlineData("noct", "arena becomes offered", "game")]
    [InlineData("noct", "an action level joins the campaign", "game", "level:first_night")]
    [InlineData("noct", "extraLevels emptied like Signal's", "game")]
    [InlineData("noct", "another offices table moves", "level:offices")]
    [InlineData("noct", "a moved offices table is resized", "level:offices")]
    [InlineData("noct", "a table is added at a moved table's place", "level:offices")]
    public void The_guard_catches_any_other_change(string profile, string change, params string[] entries)
    {
        ContentDatabase content = Load(RepositoryRoot, Profiles.Single(p => p.Profile == profile).Mod);
        LevelDefinition demo = content.Levels["demo"];
        LevelDefinition offices = content.Levels["offices"];
        switch (change)
        {
            case "a moved prop drifts": demo.Props.Single(p => p.Sprite == "prop.dumpster").Position += new System.Numerics.Vector2(0.05f, 0f); break;
            case "a prop is added": demo.Props.Add(new LevelProp { Sprite = "prop.plant", Position = new(5f, 5f), Size = new(0.8f, 0.8f) }); break;
            case "a size changes": demo.Props.Single(p => p.Sprite == "prop.bathtub").Size = new(1f, 2.1f); break;
            case "another prop moves": demo.Props.Single(p => p.Sprite == "prop.pool_table").Position += new System.Numerics.Vector2(0f, 0.1f); break;
            case "a prop of another loaded level moves": content.Levels["arena"].Props[0].Position += new System.Numerics.Vector2(0.1f, 0f); break;
            case "a prop of its campaign moves": content.Levels["outpost"].Props[0].Position += new System.Numerics.Vector2(0.1f, 0f); break;
            case "a prop of an adjusted level moves": content.Levels["first_night"].Props[0].Position += new System.Numerics.Vector2(0.1f, 0f); break;
            case "demo becomes offered": content.Game.ExtraLevels.Add("demo"); break;
            case "demo becomes offered again": content.Game.ExtraLevels.Add("demo"); break;
            case "arena becomes offered":
            case "arena becomes offered again": content.Game.ExtraLevels.Add("arena"); break;
            case "demo and arena become offered again": content.Game.ExtraLevels.AddRange(["arena", "demo"]); break;
            case "extraLevels emptied like Signal's": content.Game.ExtraLevels.Clear(); break;
            case "the campaign changes": content.Game.Campaign.Reverse(); break;
            case "an action level joins the campaign": content.Game.Campaign.Add("first_night"); break;
            case "the theme changes": content.Game.Theme = "neon"; break;
            case "a rule changes": content.Definitions.Rules.EnemiesHaveInfiniteAmmo = !content.Definitions.Rules.EnemiesHaveInfiniteAmmo; break;
            case "the menu music changes": content.Game.MenuMusic = "music.action"; break;
            case "the camera changes": content.Game.Camera.ViewHeight += 10f; break;
            case "another offices table moves": offices.Props.Single(p => p.Sprite == "prop.table" && p.Position == new System.Numerics.Vector2(23.5f, 7f)).Position += new System.Numerics.Vector2(0f, 0.05f); break;
            case "a moved offices table is resized": offices.Props.Single(p => p.Sprite == "prop.table" && p.Position == new System.Numerics.Vector2(23.5f, 10.5f)).Size = new(2f, 0.9f); break;
            case "a table is added at a moved table's place": offices.Props.Add(new LevelProp { Sprite = "prop.table", Position = new(23.5f, 10.5f), Size = new(2f, 1f) }); break;
            default: throw new ArgumentException(change);
        }

        List<string> differences = Differences(profile, content, Snapshot()[profile]!.AsObject());

        Assert.All(entries, entry => Assert.Contains(differences, d => d.StartsWith($"{profile}: {entry} ", StringComparison.Ordinal)
            || d.StartsWith($"{profile}: {entry}:", StringComparison.Ordinal)));
    }

    public static TheoryData<string, int> EachDemoMove()
    {
        var data = new TheoryData<string, int>();
        foreach ((string profile, _) in Profiles)
            for (int i = 0; i < MovedDemoProps.Length; i++) data.Add(profile, i);
        return data;
    }

    /// <summary>Each of the 15 demo props is checked at its approved place, in both profiles: shifting any one is caught.</summary>
    [Theory]
    [MemberData(nameof(EachDemoMove))]
    public void The_guard_catches_any_of_the_15_demo_props_shifted(string profile, int index)
    {
        Assert.Equal(15, MovedDemoProps.Length);
        MovedProp move = MovedDemoProps[index];
        ContentDatabase content = Load(RepositoryRoot, Profiles.Single(p => p.Profile == profile).Mod);
        content.Levels["demo"].Props.Single(p => p.Sprite == move.Sprite && p.Position == move.After).Position += new System.Numerics.Vector2(0f, 0.05f);

        List<string> differences = Differences(profile, content, Snapshot()[profile]!.AsObject());

        Assert.Equal([$"{profile}: level:demo: 0 {move.Sprite} at its approved place {move.After}"], differences);
    }

    public static TheoryData<string, int> EachOfficesTable()
    {
        var data = new TheoryData<string, int>();
        foreach ((string profile, _) in Profiles)
            for (int i = 0; i < MovedOfficesTables.Length; i++) data.Add(profile, i);
        return data;
    }

    /// <summary>Each of the 6 moved offices tables is checked at its approved place, in both profiles: shifting any one is caught.</summary>
    [Theory]
    [MemberData(nameof(EachOfficesTable))]
    public void The_guard_catches_any_of_the_6_offices_tables_shifted(string profile, int index)
    {
        Assert.Equal(6, MovedOfficesTables.Length);
        MovedProp move = MovedOfficesTables[index];
        ContentDatabase content = Load(RepositoryRoot, Profiles.Single(p => p.Profile == profile).Mod);
        content.Levels["offices"].Props.Single(p => p.Sprite == move.Sprite && p.Position == move.After).Position += new System.Numerics.Vector2(0f, 0.05f);

        List<string> differences = Differences(profile, content, Snapshot()[profile]!.AsObject());

        Assert.Equal([$"{profile}: level:offices: 0 {move.Sprite} at its approved place {move.After}"], differences);
    }

    /// <summary>
    /// Writes the snapshot from another copy of the repository, when asked:
    /// THERMAL_SNAPSHOT_FROM=/path/to/a/checkout/of/2285c08 dotnet test --filter Write_the_snapshot
    /// </summary>
    [Fact]
    public void Write_the_snapshot_when_asked()
    {
        string? from = Environment.GetEnvironmentVariable("THERMAL_SNAPSHOT_FROM");
        if (string.IsNullOrEmpty(from)) return;

        var snapshot = new JsonObject { ["source"] = "Content and Mods of commit 2285c08, before the action pack was calibrated" };
        foreach ((string profile, string mod) in Profiles)
        {
            var entries = new JsonObject();
            foreach ((string key, string hash) in Fingerprint(Load(from, mod))) entries[key] = hash;
            snapshot[profile] = entries;
        }

        File.WriteAllText(SnapshotPath, snapshot.ToJsonString(new JsonSerializerOptions { WriteIndented = true }) + "\n");
    }

    [Theory]
    [InlineData("noct_prototype")]
    [InlineData("noct_inspired")]
    [InlineData(null)]
    public void Every_human_stands_up_before_it_can_act_again(string? mod)
    {
        ContentDatabase content = mod is null
            ? ContentLoader.Load(new ContentLoadOptions { ContentRoot = Path.Combine(RepositoryRoot, "Content"), ModsRoot = Path.Combine(RepositoryRoot, "Mods") })
            : Load(RepositoryRoot, mod);

        foreach ((string id, ActorDefinition actor) in content.Definitions.Actors)
        {
            string? set = actor.Sprites.AnimationSet;
            if (set is null || !content.Assets.Animations.TryGetValue($"{set}.getup", out AnimationDefinition? getUp)) continue;
            // The last frame holds the standing pose; it must be reached when the state ends.
            float standing = getUp.Durations.Take(getUp.Durations.Count - 1).Sum();
            Assert.True(standing <= actor.GetUpDuration + 0.001f,
                $"{mod ?? "base"}: {id} stands after {standing:0.###} s but acts again after {actor.GetUpDuration} s");
        }
    }
}
