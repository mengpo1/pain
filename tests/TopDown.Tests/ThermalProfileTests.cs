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
    private static readonly (string Level, string Sprite, System.Numerics.Vector2 Before, System.Numerics.Vector2 After)[] MovedActionProps =
    [
        ("first_night", "prop.plant", new System.Numerics.Vector2(11f, 1f), new System.Numerics.Vector2(10.625f, 0.625f)),
        ("warehouse", "prop.plant", new System.Numerics.Vector2(39f, 20f), new System.Numerics.Vector2(38.625f, 19.625f)),
        ("warehouse", "prop.plant", new System.Numerics.Vector2(46f, 20f), new System.Numerics.Vector2(46.375f, 19.625f)),
        ("offices", "prop.plant", new System.Numerics.Vector2(10f, 1f), new System.Numerics.Vector2(9.625f, 0.625f)),
        ("offices", "prop.plant", new System.Numerics.Vector2(42f, 12f), new System.Numerics.Vector2(42.375f, 12.375f)),
    ];

    private static IEnumerable<string> AdjustedActionLevels => MovedActionProps.Select(p => p.Level).Distinct();

    /// <summary>
    /// Hash of <paramref name="level"/> with its moved props at their place before LEVEL-01, once checked that
    /// they stand at their approved place.
    /// </summary>
    private static string HashAsBefore(LevelDefinition level)
    {
        // Each moved prop is found by its sprite at its approved place: one that drifted is missing here.
        var moved = MovedActionProps.Where(p => p.Level == level.Id).Select(p =>
        {
            List<LevelProp> found = level.Props.Where(prop => prop.Sprite == p.Sprite && prop.Position == p.After).ToList();
            Assert.True(found.Count == 1, $"{level.Id}: {found.Count} {p.Sprite} at its approved place {p.After}");
            return (Prop: found[0], p.Before, p.After);
        }).ToList();
        var now = moved.Select(m => m.Prop.Position).ToList();
        foreach (var m in moved) m.Prop.Position = m.Before;
        try
        {
            return Hash(level);
        }
        finally
        {
            for (int i = 0; i < moved.Count; i++) moved[i].Prop.Position = now[i];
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

    [Fact]
    public void The_thermal_profiles_load_exactly_what_they_loaded_before_the_calibration()
    {
        JsonObject snapshot = JsonNode.Parse(File.ReadAllText(SnapshotPath))!.AsObject();
        var differences = new List<string>();
        foreach ((string profile, string mod) in Profiles)
        {
            ContentDatabase content = Load(RepositoryRoot, mod);
            SortedDictionary<string, string> now = Fingerprint(content);
            JsonObject before = snapshot[profile]!.AsObject();
            foreach ((string key, JsonNode? hash) in before)
            {
                string? id = key.StartsWith("level:", StringComparison.Ordinal) ? key[6..] : null;
                if (id is not null && AdjustedActionLevels.Contains(id) && !Offered(content, id) && content.Levels.TryGetValue(id, out LevelDefinition? adjusted))
                {
                    if (HashAsBefore(adjusted) != hash!.GetValue<string>()) differences.Add($"{profile}: {key} changed beyond its moved props");
                    continue;
                }

                if (!now.TryGetValue(key, out string? current)) differences.Add($"{profile}: {key} no longer loaded");
                else if (current != hash!.GetValue<string>()) differences.Add($"{profile}: {key} changed");
            }

            foreach (string key in now.Keys.Where(k => !before.ContainsKey(k))) differences.Add($"{profile}: {key} is new");
        }

        Assert.True(differences.Count == 0, string.Join(Environment.NewLine, differences));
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
