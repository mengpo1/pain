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
/// ACTION-03/E2 (mengpo1/pain#35): the E2 pack (tools/Prototypes/action03e2), loaded over the E0 and E1 packs: what it
/// changes (no double hold, the low blow's cue, the reversal in its scenes), what it must leave alone (every value
/// validated in E1, the shipped game), its comparator preset "e1" and its scenes.
/// </summary>
public class Action03E2PackTests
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
        EnabledMods = ["action03", "action03e1", "action03e2"],
    });

    internal static readonly string[] Scenes =
        ["a03e2_duo", "a03e2_coup_bas", "a03e2_retournement", "a03e2_retournement_ia", "a03e2_coin", "a03e2_armes", "a03e2_tiers"];

    private static readonly string[] ReversalScenes = ["a03e2_retournement", "a03e2_retournement_ia", "a03e2_coin", "a03e2_armes", "a03e2_tiers"];

    private static string Text<T>(T value) => JsonSerializer.Serialize(value, ContentJson.Options);

    private static PlayerCommands Idle(GameWorld world) => new() { AimTarget = world.Player.Position + Vector2.UnitX };

    [Fact]
    public void The_E2_pack_loads_over_the_E1_pack_without_a_warning()
    {
        ContentDatabase pack = Pack();

        Assert.Empty(pack.Diagnostics.Items.Where(d => d.Severity != Severity.Info).Select(d => d.ToString()));
        Assert.Same(pack.Ground!.Settings, pack.Definitions.Ground);
        foreach (string id in Scenes.Concat(Action03E1PackTests.Scenes))
        {
            Assert.Contains(id, pack.Levels.Keys);
            Assert.Contains(id, pack.Game.ExtraLevels);
        }

        foreach (string locale in new[] { "fr", "en" })
        {
            foreach (string id in Scenes) Assert.True(pack.Locales[locale].ContainsKey($"level.{id}.name"), $"{locale}: {id}");
            foreach (string key in new[] { "ground.banner.reversal", "ground.reversal.off", "ground.reversal.contextual", "ground.reversal.explicit",
                         "ground.reversal.ask", "ground.reversal.yes", "ground.reversal.no", "ground.counter.reversal", "ground.duo.lateralPair" })
                Assert.True(pack.Locales[locale].ContainsKey(key), $"{locale}: {key}");
        }
    }

    /// <summary>Every value validated in E1 is the same in E2: only the E2 keys differ.</summary>
    [Fact]
    public void The_E2_pack_changes_no_value_validated_in_E1()
    {
        GroundSettings e1 = Action03E1PackTests.Pack().Ground!.Settings, e2 = Pack().Ground!.Settings;

        Assert.Equal(Strip(e1).ToJsonString(), Strip(e2).ToJsonString());
        // Durations, cadences, getting up, lethality.
        Assert.Equal(3f, e2.Counters.Kneel.Seconds);
        Assert.Equal(e1.Counters.Projection.Seconds, e2.Counters.Projection.Seconds);
        Assert.Equal(e1.Counters.Second.Seconds, e2.Counters.Second.Seconds);
        Assert.Equal(e1.Counters.Leg.Chance, e2.Counters.Leg.Chance);
        Assert.Equal(e1.ValuesOf("thug").PressRate, e2.ValuesOf("thug").PressRate);
        Assert.Equal(e1.ValuesOf("thug").Reaction, e2.ValuesOf("thug").Reaction);
        Assert.Equal(e1.GetUp.Presses, e2.GetUp.Presses);
        Assert.Equal(e1.GetUp.PressesAfterEscape, e2.GetUp.PressesAfterEscape);
        Assert.Equal(Text(e1.Positions), Text(e2.Positions));
    }

    /// <summary>The settings without the E2 keys (and the scene preferences, which only name scenes).</summary>
    private static JsonObject Strip(GroundSettings settings)
    {
        var node = (JsonObject)JsonSerializer.SerializeToNode(settings, ContentJson.Options)!;
        var duo = (JsonObject)node["duo"]!;
        duo.Remove("allowed");
        duo.Remove("configurations");
        var counters = (JsonObject)node["counters"]!;
        counters.Remove("reversal");
        ((JsonObject)counters["kneel"]!).Remove("recoverSeconds");
        node.Remove("feedback");
        ((JsonObject)node["animations"]!).Remove(GroundSystem.RecoverKey);
        ((JsonObject)node["struggle"]!).Remove("preferByLevel");
        ((JsonObject)node["actors"]!).Remove("a03e2_rival");
        return node;
    }

    [Fact]
    public void The_double_hold_is_not_playable_in_E2_and_the_reversal_is_opt_in()
    {
        GroundSettings e2 = Pack().Ground!.Settings;

        Assert.Equal([DuoSettings.LateralPair, DuoSettings.HoldAndStrike], e2.Duo.Allowed);
        Assert.All(e2.Duo.Configurations.Values, list => Assert.DoesNotContain(DuoSettings.DoubleHold, list));
        Assert.Equal(ReversalSettings.Off, e2.Counters.Reversal.Mode);
        Assert.Equal(ReversalScenes.Order(), e2.Counters.Reversal.ModeByLevel.Keys.Order());
        Assert.All(e2.Counters.Reversal.ModeByLevel.Values, mode => Assert.Equal(ReversalSettings.Contextual, mode));
        Assert.Equal([GroundSettings.Mounted], e2.Counters.Reversal.Positions);
        Assert.Equal(2, e2.Counters.Reversal.MaxChain);
        Assert.Equal(0.6f, e2.Counters.Kneel.RecoverSeconds);
    }

    /// <summary>The cue's sounds exist, are files of this pack, are short mono 16-bit WAV, and are documented as original.</summary>
    [Fact]
    public void The_low_blow_cue_names_original_sounds_of_the_pack()
    {
        ContentDatabase pack = Pack();
        FeedbackCueSettings cue = pack.Ground!.Settings.Feedback["counter.kneel"];
        string[] ids = [.. cue.Impact, .. cue.Voice, .. cue.Recover];

        Assert.Equal(3, cue.Impact.Count);
        Assert.Equal(3, cue.Voice.Count);
        Assert.Equal(2, cue.Recover.Count);
        foreach (string id in ids)
        {
            Assert.True(pack.Assets.Sounds.TryGetValue(id, out AssetEntry? entry), id);
            string path = entry!.Path;
            Assert.StartsWith(Path.Combine(RepositoryRoot, "tools", "Prototypes", "action03e2"), Path.GetFullPath(path));
            byte[] wav = File.ReadAllBytes(path);
            Assert.Equal("RIFF", System.Text.Encoding.ASCII.GetString(wav, 0, 4));
            Assert.Equal(1, BitConverter.ToInt16(wav, 22));
            Assert.Equal(22050, BitConverter.ToInt32(wav, 24));
            Assert.Equal(16, BitConverter.ToInt16(wav, 34));
            Assert.InRange((wav.Length - 44) / 2 / 22050f, 0.2f, 1f);
        }

        string license = File.ReadAllText(Path.Combine(RepositoryRoot, "tools", "Prototypes", "action03e2", "assets", "LICENSE.md"));
        Assert.Contains("CC0", license);
        Assert.Contains("make_sounds.py", license);
    }

    /// <summary>The comparator: preset "e1" is the E1 pack's settings, value for value (the E2 scenes' own keys aside).</summary>
    [Fact]
    public void The_preset_e1_gives_the_E1_values_back()
    {
        GroundSettings e1 = Action03E1PackTests.Pack().Ground!.Settings;
        GroundSettings preset = Pack().Ground!.Preset("e1")!;

        Assert.Equal(DuoSettings.Known, preset.Duo.Allowed);
        Assert.Equal(Text(e1.Duo.Configurations), Text(preset.Duo.Configurations));
        Assert.Equal(0f, preset.Counters.Kneel.RecoverSeconds);
        Assert.All(preset.Counters.Reversal.ModeByLevel.Values, mode => Assert.Equal(ReversalSettings.Off, mode));
        Assert.Equal(ReversalSettings.Off, preset.Counters.Reversal.Mode);
        Assert.Empty(preset.Feedback["counter.kneel"].Impact.Concat(preset.Feedback["counter.kneel"].Voice).Concat(preset.Feedback["counter.kneel"].Recover));
        Assert.Equal(Strip(e1).ToJsonString(), Strip(preset).ToJsonString());
    }

    [Fact]
    public void The_E2_presets_compare_each_novelty_alone()
    {
        GroundCatalog ground = Pack().Ground!;

        Assert.All(ground.Preset("sans-retournement")!.Counters.Reversal.ModeByLevel.Values, m => Assert.Equal(ReversalSettings.Off, m));
        Assert.Equal(ReversalSettings.Contextual, ground.Preset("retournement-contextuel")!.Counters.Reversal.Mode);
        GroundSettings explicitMode = ground.Preset("retournement-explicite")!;
        Assert.Equal(ReversalSettings.Explicit, explicitMode.Counters.Reversal.Mode);
        Assert.All(explicitMode.Counters.Reversal.ModeByLevel.Values, m => Assert.Equal(ReversalSettings.Explicit, m));
        Assert.Equal(0, ground.Preset("retournement-sans-limite")!.Counters.Reversal.MaxChain);
        Assert.Empty(ground.Preset("coup-bas-son-e1")!.Feedback["counter.kneel"].Voice);
        // The E1 presets are still there, and keep the E2 changes they do not name.
        GroundSettings sansDuo = ground.Preset("sans-duo")!;
        Assert.False(sansDuo.Duo.Enabled);
        Assert.Equal([DuoSettings.LateralPair, DuoSettings.HoldAndStrike], sansDuo.Duo.Allowed);
        Assert.NotNull(ground.Preset("e0"));
    }

    /// <summary>Every scene runs under E2, the e1 preset, and the base rules.</summary>
    [Theory]
    [MemberData(nameof(ScenesThreeWays))]
    public void Its_scenes_play_under_E2_E1_and_the_base_rules(string id, string rules)
    {
        ContentDatabase pack = Pack();
        pack.Definitions.Ground = rules switch { "e2" => pack.Ground!.Settings, "e1" => pack.Ground!.Preset("e1"), _ => null };
        GameWorld world = GameWorld.Create(pack.Levels[id], pack.Definitions, seed: 1);

        Assert.Equal(rules != "base", world.Ground is not null);
        for (int i = 0; i < 360; i++) world.Step(Dt, Idle(world));

        Assert.All(world.Actors, a => Assert.True(float.IsFinite(a.Position.X) && float.IsFinite(a.Position.Y)));
        if (world.Ground is { } floor)
            Assert.Equal(rules == "e2" && ReversalScenes.Contains(id) ? ReversalSettings.Contextual : ReversalSettings.Off, floor.ReversalMode);
    }

    public static TheoryData<string, string> ScenesThreeWays()
    {
        var data = new TheoryData<string, string>();
        foreach (string id in Scenes)
        {
            data.Add(id, "e2");
            data.Add(id, "e1");
            data.Add(id, "base");
        }

        return data;
    }

    /// <summary>The E1 scene of the double hold, under E2: the pair takes the next allowed configuration.</summary>
    [Fact]
    public void The_E1_double_hold_scene_falls_back_under_E2()
    {
        ContentDatabase pack = Pack();
        GameWorld world = GameWorld.Create(pack.Levels["a03e1_double"], pack.Definitions, seed: 1);
        Actor player = world.Player;
        world.Combat.ApplyHit(player, new Hit(0f, "thrown", true, 2f, -Vector2.UnitX, 0f, null, HitMethod.Thrown));

        for (int i = 0; i < 120 * 8 && world.Ground!.DuoOf(player) is null && player.IsAlive; i++) world.Step(Dt, Idle(world));

        Duo duo = Assert.IsType<Duo>(world.Ground!.DuoOf(player));
        Assert.Equal(DuoSettings.LateralPair, duo.Configuration);
    }

    /// <summary>The player's reversal scene: K, then press fast; the thug astride is rolled over, then finished off or not.</summary>
    [Fact]
    public void In_the_reversal_scene_the_player_rolls_the_thug_over()
    {
        ContentDatabase pack = Pack();
        GameWorld world = GameWorld.Create(pack.Levels["a03e2_retournement"], pack.Definitions, seed: 1);
        Actor player = world.Player;
        world.Combat.ApplyHit(player, new Hit(0f, "thrown", true, 2f, -Vector2.UnitX, 0f, null, HitMethod.Thrown));

        bool reversed = false;
        for (int i = 0; i < 120 * 20 && !reversed && player.IsAlive; i++)
        {
            PlayerCommands commands = Idle(world);
            commands.StrugglePressed = i % 15 == 0;
            world.Step(Dt, commands);
            reversed = world.Events.OfType<Reversed>().Any();
            Action03E1Support.AssertConsistent(world);
        }

        Assert.True(reversed);
        Assert.Equal(ActorState.Executing, player.State);
    }

    /// <summary>The AI scene: the fast rival, sent down with the thug on it, rolls it over by the same rules.</summary>
    [Fact]
    public void In_the_AI_reversal_scene_the_rival_rolls_the_thug_over()
    {
        ContentDatabase pack = Pack();
        GameWorld world = GameWorld.Create(pack.Levels["a03e2_retournement_ia"], pack.Definitions, seed: 1);
        Actor rival = world.Actors.Single(a => a.Definition.Id == "a03e2_rival");
        Actor thug = world.Actors.Single(a => a.Definition.Id == "thug");
        thug.Brain!.AlertTo(rival);
        world.Combat.ApplyHit(rival, new Hit(0f, "thrown", true, 2f, -Vector2.UnitX, 0f, null, HitMethod.Thrown));

        for (int i = 0; i < 120 * 30 && rival.IsAlive && thug.IsAlive; i++)
        {
            world.Step(Dt, Idle(world));
            Action03E1Support.AssertConsistent(world);
        }

        Reversed reversed = Assert.Single(world.Events.OfType<Reversed>());
        Assert.Same(rival, reversed.NewAttacker);
        Assert.True(world.Player.IsAlive);
    }

    /// <summary>The E2 pack changes no shipped definition: it only adds scenes, a test character of another side and sounds.</summary>
    [Fact]
    public void The_E2_pack_changes_no_shipped_definition()
    {
        ContentDatabase shipped = BodyWidthTests.Load("action");
        ContentDatabase pack = Pack();

        foreach ((string id, WeaponDefinition weapon) in shipped.Definitions.Weapons) Assert.Equal(Text(weapon), Text(pack.Definitions.Weapons[id]));
        foreach ((string id, ActorDefinition actor) in shipped.Definitions.Actors) Assert.Equal(Text(actor), Text(pack.Definitions.Actors[id]));
        foreach ((string id, LevelDefinition level) in shipped.Levels) Assert.Equal(Text(level), Text(pack.Levels[id]));
        Assert.Equal(Text(shipped.Definitions.Rules), Text(pack.Definitions.Rules));
        Assert.Equal(["a03e1_rival", "a03e2_rival"], pack.Definitions.Actors.Keys.Except(shipped.Definitions.Actors.Keys).Order());
        foreach ((string id, AssetEntry sound) in shipped.Assets.Sounds) Assert.Equal(sound.Path, pack.Assets.Sounds[id].Path);
        Assert.All(pack.Assets.Sounds.Keys.Except(shipped.Assets.Sounds.Keys), id => Assert.StartsWith("sound.a03e2.", id));
    }

    [Theory]
    [InlineData("""{ "duo": { "allowed": ["trio"] } }""", "duo.allowed")]
    [InlineData("""{ "counters": { "kneel": { "recoverSeconds": 9 } } }""", "counters.kneel.recoverSeconds")]
    [InlineData("""{ "counters": { "reversal": { "mode": "always" } } }""", "counters.reversal.mode")]
    [InlineData("""{ "counters": { "reversal": { "modeByLevel": { "arena": "always" } } } }""", "counters.reversal.modeByLevel.arena")]
    [InlineData("""{ "counters": { "reversal": { "mode": "contextual", "positions": ["assis"] } } }""", "counters.reversal.positions")]
    [InlineData("""{ "counters": { "reversal": { "start": 1 } } }""", "counters.reversal.start")]
    [InlineData("""{ "counters": { "reversal": { "aiChance": 2 } } }""", "counters.reversal.aiChance")]
    [InlineData("""{ "counters": { "reversal": { "maxChain": -1 } } }""", "'counters.reversal'")]
    [InlineData("""{ "counters": { "reversal": { "room": -1 } } }""", "'counters.reversal'")]
    [InlineData("""{ "feedback": { "counter.dance": { "impact": ["sound.punch"] } } }""", "feedback.counter.dance")]
    [InlineData("""{ "feedback": { "counter.kneel": { "volume": 2 } } }""", "feedback.counter.kneel")]
    [InlineData("""{ "feedback": { "counter.kneel": { "impact": [""] } } }""", "empty sound id")]
    public void A_wrong_E2_value_is_reported(string groundJson, string expected)
    {
        Assert.Contains(Load(groundJson).Diagnostics.Items, d => d.Severity == Severity.Error && d.ToString().Contains(expected));
    }

    [Fact]
    public void A_cue_naming_an_unknown_sound_is_reported()
    {
        ContentDatabase content = Load("""{ "feedback": { "counter.kneel": { "voice": ["sound.nowhere"] } } }""");
        Assert.Contains(content.Diagnostics.Items, d => d.Severity == Severity.Warning && d.ToString().Contains("sound.nowhere"));
    }

    internal static ContentDatabase Load(string groundJson)
    {
        string root = Path.Combine(Path.GetTempPath(), "pain-a03e2-" + Guid.NewGuid().ToString("N"));
        string pack = Path.Combine(root, "essai");
        Directory.CreateDirectory(pack);
        try
        {
            File.WriteAllText(Path.Combine(pack, "manifest.json"), """{ "id": "essai", "name": "essai", "version": "0.0.1", "formatVersion": 1, "dependencies": ["base"] }""");
            File.WriteAllText(Path.Combine(pack, "ground.json"), groundJson);
            return ContentLoader.Load(new ContentLoadOptions { ContentRoot = Path.Combine(RepositoryRoot, "Content"), ModsRoot = root, EnabledMods = ["essai"] });
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }
}
