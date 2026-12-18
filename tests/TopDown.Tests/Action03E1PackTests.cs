using System.Numerics;
using System.Text.Json;
using System.Text.Json.Nodes;
using TopDown.Content;
using TopDown.Content.Json;
using TopDown.Core.Definitions;
using TopDown.Core.Ground;
using TopDown.Core.World;

namespace TopDown.Tests;

/// <summary>
/// ACTION-03/E1 (mengpo1/pain#31): the E1 pack (tools/Prototypes/action03e1), loaded over the E0 pack, its trial values,
/// its comparator preset "e0", its scenes, and what it must leave alone.
/// </summary>
public class Action03E1PackTests
{
    private const float Dt = 1f / 120f;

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

    internal static ContentDatabase Pack() => ContentLoader.Load(new ContentLoadOptions
    {
        ContentRoot = Path.Combine(RepositoryRoot, "Content"),
        ModsRoot = Path.Combine(RepositoryRoot, "tools", "Prototypes"),
        EnabledMods = ["action03", "action03e1"],
    });

    internal static readonly string[] Scenes = ["a03e1_lateral", "a03e1_maintien", "a03e1_double", "a03e1_ia", "a03e1_reveil", "a03e1_mur", "a03e1_groupe"];

    private static string Text<T>(T value) => JsonSerializer.Serialize(value, ContentJson.Options);

    [Fact]
    public void The_E1_pack_loads_over_the_E0_pack_without_a_warning()
    {
        ContentDatabase pack = Pack();

        Assert.Empty(pack.Diagnostics.Items.Where(d => d.Severity != Severity.Info).Select(d => d.ToString()));
        Assert.NotNull(pack.Ground);
        Assert.Same(pack.Ground!.Settings, pack.Definitions.Ground);
        foreach (string id in Scenes.Concat(["a03_banc", "a03_duel", "a03_agresseur"]))
        {
            Assert.Contains(id, pack.Levels.Keys);
            Assert.Contains(id, pack.Game.ExtraLevels);
        }

        foreach (string locale in new[] { "fr", "en" })
        {
            foreach (string id in Scenes) Assert.True(pack.Locales[locale].ContainsKey($"level.{id}.name"), $"{locale}: {id}");
            foreach (string key in new[] { "ground.duo.title", "ground.duo.lateralPair", "ground.duo.holdAndStrike", "ground.duo.doubleHold",
                         "ground.counter.kneel", "ground.counter.projection", "ground.counter.leg", "ground.counter.second", "ground.banner.duo", "ground.getUp" })
                Assert.True(pack.Locales[locale].ContainsKey(key), $"{locale}: {key}");
        }
    }

    /// <summary>The E1 trial values of the mandate: 3 presses, 1 after a won struggle, AI at 2/s, net advantages 3/4/5/6, +25 %.</summary>
    [Fact]
    public void The_E1_trial_values_are_those_of_the_mandate()
    {
        GroundSettings e1 = Pack().Ground!.Settings;

        Assert.Equal(3f, e1.GetUp.Presses);
        Assert.Equal(1f, e1.GetUp.PressesAfterEscape);
        Assert.Equal(10f, e1.Presses.MaxPerSecond);
        Assert.Equal(EarlyPress.Held, e1.Presses.Early);
        Assert.Equal(2f, e1.ValuesOf("thug").PressRate);
        // Net advantage at equal strength, cadence and coefficients: start / step presses of the defender on top of the attacker's.
        Assert.Equal(e1.Struggle.AttackerStep, e1.Struggle.DefenderStep);
        float Net(PositionSettings p) => p.Start / (e1.Struggle.DefenderStep * p.Defender);
        Assert.Equal(3f, Net(e1.Position(GroundSettings.Lateral)), 3);
        Assert.Equal(4f, Net(e1.Position(GroundSettings.LateralHold)), 3);
        Assert.Equal(5f, Net(e1.Position(GroundSettings.Mounted)), 3);
        Assert.Equal(6f, e1.Duo.Start / (e1.Struggle.DefenderStep * e1.Duo.Defender), 3);
        foreach (string p in new[] { GroundSettings.Lateral, GroundSettings.LateralHold, GroundSettings.Mounted })
            Assert.Equal(e1.Position(p).Attacker, e1.Position(p).Defender);
        Assert.Equal(0.25f, e1.Duo.CollectiveBonus);
        // Counter-attacks: neutralised 3 s, thrown and knocked out 2 s, the other one dazed 1.5 s; a lasting injury is rarer.
        Assert.True(e1.Counters.Enabled && e1.Duo.Enabled);
        Assert.Equal(3f, e1.Counters.Kneel.Seconds);
        Assert.Equal(2f, e1.Counters.Projection.Seconds);
        Assert.Equal(1.5f, e1.Counters.Second.Seconds);
        Assert.InRange(e1.Counters.Leg.Chance, 0.01f, 0.2f);
        // The fatigue is lighter than E0's.
        GroundSettings e0 = Action03PackTests.Pack().Ground!.Settings;
        Assert.True(e1.Fatigue.PerPress < e0.Fatigue.PerPress && e1.Fatigue.Floor > e0.Fatigue.Floor);
        // Knock-out durations are E0's: door wood 2.6 s, metal 3 s (the doors' own), baton 2.5 s (the weapon's).
        Assert.Equal(Text(e0.Causes), Text(e1.Causes));
    }

    /// <summary>
    /// The comparator: preset "e0" is the E0 pack's settings, value for value, with pairs and counter-attacks off (only
    /// the pose keys of E1 remain, which show nothing without animations).
    /// </summary>
    [Fact]
    public void The_preset_e0_gives_the_E0_values_back()
    {
        GroundSettings e0 = Action03PackTests.Pack().Ground!.Settings;
        GroundSettings preset = Pack().Ground!.Preset("e0")!;

        Assert.False(preset.Duo.Enabled);
        Assert.False(preset.Counters.Enabled);
        Assert.Equal(0f, preset.GetUp.PressesAfterEscape);
        JsonObject Strip(GroundSettings s)
        {
            var node = (JsonObject)JsonSerializer.SerializeToNode(s, ContentJson.Options)!;
            foreach (string key in new[] { "counters", "duo", "animations" }) node.Remove(key);
            // The scenes of E1 choose their position (struggle.preferByLevel): no E0 scene is named there.
            ((JsonObject)node["struggle"]!).Remove("preferByLevel");
            return node;
        }

        Assert.Equal(Strip(e0).ToJsonString(), Strip(preset).ToJsonString());
    }

    /// <summary>The E0 presets are left to the E0 pack (dropped by null), the E1 ones are full sets.</summary>
    [Fact]
    public void The_E1_presets_replace_those_of_E0()
    {
        GroundCatalog ground = Pack().Ground!;

        Assert.Equal(["e0", "sans-blessure-durable", "sans-contre-attaque", "sans-duo", "duo-sans-bonus", "duo-double", "ia-1", "ia-3", "reveil-rapide", "fatigue-e0"],
            ground.Presets.Select(p => p.Name).Where(n => n != "reveil-rapide").Append("reveil-rapide").Distinct().OrderBy(n => Array.IndexOf(
                ["e0", "sans-blessure-durable", "sans-contre-attaque", "sans-duo", "duo-sans-bonus", "duo-double", "ia-1", "ia-3", "reveil-rapide", "fatigue-e0"], n)));
        Assert.Null(ground.Preset("huit-pressions"));
        Assert.Equal(0f, ground.Preset("sans-blessure-durable")!.Counters.Leg.Chance);
        Assert.False(ground.Preset("sans-duo")!.Duo.Enabled);
        Assert.False(ground.Preset("sans-contre-attaque")!.Counters.Enabled);
        Assert.Equal(0f, ground.Preset("duo-sans-bonus")!.Duo.CollectiveBonus);
        Assert.Equal(1f, ground.Preset("duo-double")!.Duo.CollectiveBonus);
        Assert.Equal(0.8f, ground.Preset("reveil-rapide")!.Causes["door"].Seconds);
        // A preset keeps what it does not name.
        Assert.Equal(Text(ground.Settings.Positions), Text(ground.Preset("sans-duo")!.Positions));
        Assert.Equal(3f, ground.Preset("sans-duo")!.GetUp.Presses);
    }

    /// <summary>Every scene runs with the E1 rules, with the e0 preset, and without any rule.</summary>
    [Theory]
    [MemberData(nameof(ScenesThreeWays))]
    public void Its_scenes_play_under_E1_E0_and_the_base_rules(string id, string rules)
    {
        ContentDatabase pack = Pack();
        pack.Definitions.Ground = rules switch { "e1" => pack.Ground!.Settings, "e0" => pack.Ground!.Preset("e0"), _ => null };
        GameWorld world = GameWorld.Create(pack.Levels[id], pack.Definitions, seed: 1);

        Assert.Equal(rules != "base", world.Ground is not null);
        for (int i = 0; i < 360; i++) world.Step(Dt, new PlayerCommands { AimTarget = world.Player.Position + Vector2.UnitX });

        Assert.All(world.Actors, a => Assert.True(float.IsFinite(a.Position.X) && float.IsFinite(a.Position.Y)));
    }

    public static TheoryData<string, string> ScenesThreeWays()
    {
        var data = new TheoryData<string, string>();
        foreach (string id in Scenes)
        {
            data.Add(id, "e1");
            data.Add(id, "e0");
            data.Add(id, "base");
        }

        return data;
    }

    /// <summary>Each of the three scenes of a pair gets its configuration from the pack (duo.preferByLevel).</summary>
    [Theory]
    [InlineData("a03e1_lateral", DuoSettings.LateralPair)]
    [InlineData("a03e1_maintien", DuoSettings.HoldAndStrike)]
    [InlineData("a03e1_double", DuoSettings.DoubleHold)]
    public void Each_pair_scene_shows_its_configuration(string id, string configuration)
    {
        ContentDatabase pack = Pack();
        GameWorld world = GameWorld.Create(pack.Levels[id], pack.Definitions, seed: 1);
        Actor player = world.Player;
        // K: the player falls conscious (a thrown object), the two thugs come.
        world.Combat.ApplyHit(player, new Hit(0f, "thrown", true, 2f, -Vector2.UnitX, 0f, null, HitMethod.Thrown));

        for (int i = 0; i < 120 * 8 && world.Ground!.DuoOf(player) is null && player.IsAlive; i++) world.Step(Dt, new PlayerCommands { AimTarget = player.Position + Vector2.UnitX });

        Duo duo = Assert.IsType<Duo>(world.Ground!.DuoOf(player));
        Assert.Equal(configuration, duo.Configuration);
        Action03E1Support.AssertConsistent(world);
    }

    /// <summary>The scene of an AI attacked by a pair: the two thugs, sent at the rival, finish it off or lose to it, never to the player.</summary>
    [Fact]
    public void In_the_AI_scene_a_pair_of_AI_attacks_the_rival()
    {
        ContentDatabase pack = Pack();
        GameWorld world = GameWorld.Create(pack.Levels["a03e1_ia"], pack.Definitions, seed: 1);
        Actor rival = world.Actors.Single(a => a.Definition.Id == "a03e1_rival");
        foreach (Actor thug in world.Actors.Where(a => a.Definition.Id == "thug")) thug.Brain!.AlertTo(rival);
        world.Combat.ApplyHit(rival, new Hit(0f, "thrown", true, 2f, -Vector2.UnitX, 0f, null, HitMethod.Thrown));

        bool paired = false;
        for (int i = 0; i < 120 * 20 && rival.IsAlive; i++)
        {
            world.Step(Dt, new PlayerCommands { AimTarget = world.Player.Position + Vector2.UnitX });
            paired |= world.Ground!.DuoOf(rival) is not null;
            Action03E1Support.AssertConsistent(world);
        }

        Assert.True(paired);
        Assert.True(world.Player.IsAlive);
    }

    /// <summary>The E1 pack changes no shipped definition either: it only adds scenes and a test character of another side.</summary>
    [Fact]
    public void The_E1_pack_changes_no_shipped_definition()
    {
        ContentDatabase shipped = BodyWidthTests.Load("action");
        ContentDatabase pack = Pack();

        foreach ((string id, WeaponDefinition weapon) in shipped.Definitions.Weapons) Assert.Equal(Text(weapon), Text(pack.Definitions.Weapons[id]));
        foreach ((string id, ActorDefinition actor) in shipped.Definitions.Actors) Assert.Equal(Text(actor), Text(pack.Definitions.Actors[id]));
        foreach ((string id, LevelDefinition level) in shipped.Levels) Assert.Equal(Text(level), Text(pack.Levels[id]));
        Assert.Equal(Text(shipped.Definitions.Rules), Text(pack.Definitions.Rules));
        Assert.Equal(["a03e1_rival"], pack.Definitions.Actors.Keys.Except(shipped.Definitions.Actors.Keys));

        // The rival is the shipped thug on another side, unarmed: same body, same lethality.
        ActorDefinition rival = pack.Definitions.Actors["a03e1_rival"], thug = shipped.Definitions.Actors["thug"];
        Assert.Equal("rival", rival.Faction);
        Assert.Equal(thug.Health, rival.Health);
        Assert.Equal(Text(thug.Sprites), Text(rival.Sprites));
    }

    /// <summary>A preset of an earlier pack set to null is dropped; any other value that is not an object is still an error.</summary>
    [Fact]
    public void Only_null_drops_an_inherited_preset()
    {
        GroundCatalog ground = Pack().Ground!;
        Assert.DoesNotContain(ground.Presets, p => p.Name == "sans-lutte");
        Assert.Contains(Action03PackTests.Pack().Ground!.Presets, p => p.Name == "sans-lutte");
    }

    [Theory]
    [InlineData("""{ "getUp": { "pressesAfterEscape": -1 } }""", "getUp.pressesAfterEscape")]
    [InlineData("""{ "counters": { "byPosition": { "lateral": ["dance"] } } }""", "unknown counter")]
    [InlineData("""{ "counters": { "byPosition": { "assis": ["kneel"] } } }""", "counters.byPosition.assis")]
    [InlineData("""{ "counters": { "leg": { "chance": 2 } } }""", "counters.leg.chance")]
    [InlineData("""{ "counters": { "kneel": { "seconds": -1 } } }""", "'counters': seconds")]
    [InlineData("""{ "duo": { "start": 1 } }""", "duo.start")]
    [InlineData("""{ "duo": { "joinCap": 1 } }""", "duo.joinCap")]
    [InlineData("""{ "duo": { "collectiveBonus": 3 } }""", "duo.collectiveBonus")]
    [InlineData("""{ "duo": { "leash": 0 } }""", "duo.leash")]
    [InlineData("""{ "duo": { "prefer": "trio" } }""", "duo.prefer")]
    [InlineData("""{ "duo": { "configurations": { "lateral": ["trio"] } } }""", "unknown configuration")]
    [InlineData("""{ "duo": { "preferByLevel": { "arena": "trio" } } }""", "duo.preferByLevel.arena")]
    [InlineData("""{ "animations": { "duo.dancer": ["x"] } }""", "animations.duo.dancer")]
    [InlineData("""{ "animations": { "duo.holder": [] } }""", "animations.duo.holder")]
    public void A_wrong_E1_value_is_reported(string groundJson, string expected)
    {
        string root = Path.Combine(Path.GetTempPath(), "pain-a03e1-" + Guid.NewGuid().ToString("N"));
        string pack = Path.Combine(root, "essai");
        Directory.CreateDirectory(pack);
        try
        {
            File.WriteAllText(Path.Combine(pack, "manifest.json"), """{ "id": "essai", "name": "essai", "version": "0.0.1", "formatVersion": 1, "dependencies": ["base"] }""");
            File.WriteAllText(Path.Combine(pack, "ground.json"), groundJson);
            ContentDatabase content = ContentLoader.Load(new ContentLoadOptions { ContentRoot = Path.Combine(RepositoryRoot, "Content"), ModsRoot = root, EnabledMods = ["essai"] });
            Assert.Contains(content.Diagnostics.Items, d => d.Severity == Severity.Error && d.ToString().Contains(expected));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }
}
