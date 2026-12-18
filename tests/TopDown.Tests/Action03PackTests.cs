using System.Numerics;
using System.Text.Json;
using TopDown.Content;
using TopDown.Content.Json;
using TopDown.Core.Definitions;
using TopDown.Core.Ground;
using TopDown.Core.World;

namespace TopDown.Tests;

/// <summary>
/// ACTION-03 (mengpo1/pain#27): the prototype pack (tools/Prototypes/action03) and what it must leave alone.
/// The floor rules only exist where a pack brings a <c>ground.json</c>; no shipped profile has one.
/// </summary>
public class Action03PackTests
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
        EnabledMods = ["action03"],
    });

    private static readonly string[] Scenes = ["a03_banc", "a03_porte", "a03_duel", "a03_agresseur", "a03_groupe", "a03_chien"];

    [Fact]
    public void The_prototype_pack_loads_without_a_warning()
    {
        ContentDatabase pack = Pack();

        Assert.Empty(pack.Diagnostics.Items.Where(d => d.Severity != Severity.Info).Select(d => d.ToString()));
        Assert.NotNull(pack.Ground);
        Assert.Same(pack.Ground!.Settings, pack.Definitions.Ground);
        Assert.True(pack.Definitions.Ground!.Enabled);
        foreach (string id in Scenes) Assert.Contains(id, pack.Levels.Keys);
        foreach (string id in Scenes) Assert.Contains(id, pack.Game.ExtraLevels);
        // Its texts exist in both languages (banner, prompts, scene and weapon names).
        foreach (string locale in new[] { "fr", "en" })
        {
            foreach (string key in new[] { "ground.getUp", "ground.knockedOut", "ground.struggle.defend", "ground.struggle.attack", "ground.gauge.free", "weapon.a03_baton.name" })
                Assert.True(pack.Locales[locale].ContainsKey(key), $"{locale}: {key}");
            foreach (string id in Scenes) Assert.True(pack.Locales[locale].ContainsKey($"level.{id}.name"), $"{locale}: {id}");
        }
    }

    /// <summary>Every scene runs with the rules, and without them (the same scenes under the base rules).</summary>
    [Theory]
    [MemberData(nameof(ScenesBothWays))]
    public void Its_scenes_play_with_and_without_the_rules(string id, bool rules)
    {
        ContentDatabase pack = Pack();
        if (!rules) pack.Definitions.Ground = null;
        GameWorld world = GameWorld.Create(pack.Levels[id], pack.Definitions, seed: 1);

        Assert.Equal(rules, world.Ground is not null);
        for (int i = 0; i < 360; i++) world.Step(Dt, new PlayerCommands { AimTarget = world.Player.Position + Vector2.UnitX });

        Assert.All(world.Actors, a => Assert.True(float.IsFinite(a.Position.X) && float.IsFinite(a.Position.Y)));
    }

    public static TheoryData<string, bool> ScenesBothWays()
    {
        var data = new TheoryData<string, bool>();
        foreach (string id in Scenes)
        {
            data.Add(id, true);
            data.Add(id, false);
        }

        return data;
    }

    /// <summary>No shipped profile has floor rules: nothing to switch off, the code path is never taken.</summary>
    [Theory]
    [InlineData("action", "demo")]
    [InlineData("action", "arena")]
    [InlineData("noct", "noct_demo")]
    [InlineData("signal", "outpost")]
    public void No_shipped_profile_has_floor_rules(string profile, string level)
    {
        ContentDatabase content = BodyWidthTests.Load(profile);

        Assert.Null(content.Ground);
        Assert.Null(content.Definitions.Ground);
        GameWorld world = GameWorld.Create(content.Levels[level], content.Definitions, seed: 1);
        Assert.Null(world.Ground);
        for (int i = 0; i < 240; i++) world.Step(Dt, new PlayerCommands { AimTarget = world.Player.Position + Vector2.UnitX });
        Assert.All(world.Actors, a => Assert.Null(a.Ground));
    }

    /// <summary>
    /// The pack adds a weapon, scenes and the floor rules; it changes no shipped weapon, character, door,
    /// tile, modifier, level or rule (no silent change of lethality: bat and pipe still kill in one blow).
    /// </summary>
    [Fact]
    public void The_pack_changes_no_shipped_definition()
    {
        ContentDatabase shipped = BodyWidthTests.Load("action");
        ContentDatabase pack = Pack();

        static string Text<T>(T value) => JsonSerializer.Serialize(value, ContentJson.Options);
        foreach ((string id, WeaponDefinition weapon) in shipped.Definitions.Weapons) Assert.Equal(Text(weapon), Text(pack.Definitions.Weapons[id]));
        foreach ((string id, ActorDefinition actor) in shipped.Definitions.Actors) Assert.Equal(Text(actor), Text(pack.Definitions.Actors[id]));
        foreach ((string id, DoorDefinition door) in shipped.Definitions.Doors) Assert.Equal(Text(door), Text(pack.Definitions.Doors[id]));
        foreach ((string id, TileDefinition tile) in shipped.Definitions.Tiles) Assert.Equal(Text(tile), Text(pack.Definitions.Tiles[id]));
        foreach ((string id, ModifierDefinition modifier) in shipped.Definitions.Modifiers) Assert.Equal(Text(modifier), Text(pack.Definitions.Modifiers[id]));
        foreach ((string id, LevelDefinition level) in shipped.Levels) Assert.Equal(Text(level), Text(pack.Levels[id]));
        Assert.Equal(Text(shipped.Definitions.Rules), Text(pack.Definitions.Rules));

        Assert.Equal(["a03_baton"], pack.Definitions.Weapons.Keys.Except(shipped.Definitions.Weapons.Keys));
        Assert.Empty(pack.Definitions.Actors.Keys.Except(shipped.Definitions.Actors.Keys));
        Assert.Equal(Scenes.Order(), pack.Levels.Keys.Except(shipped.Levels.Keys).Order());

        // The test baton is the only direct blunt blow that floors without killing; the shipped ones kill.
        WeaponDefinition baton = pack.Definitions.Weapons["a03_baton"];
        Assert.True(baton is { Damage: 0f, Knockdown: true, DamageType: "blunt" });
        foreach (string id in new[] { "bat", "pipe" })
            Assert.True(pack.Definitions.Weapons[id] is { Damage: >= 100f, Knockdown: false, DamageType: "blunt" }, id);
    }

    /// <summary>Each preset is a full set of values: the trial values with its own changes, nothing else.</summary>
    [Fact]
    public void Each_preset_is_the_trial_values_with_its_own_changes()
    {
        GroundCatalog ground = Pack().Ground!;
        static string Text(GroundSettings value) => JsonSerializer.Serialize(value, ContentJson.Options);

        string[] names = ground.Presets.Select(p => p.Name).ToArray();
        Assert.Equal(names.Length, names.Distinct(StringComparer.OrdinalIgnoreCase).Count());
        Assert.All(ground.Presets, p => Assert.NotEqual(Text(ground.Settings), Text(p.Settings)));
        Assert.All(ground.Presets, p => Assert.True(p.Settings.Enabled));

        Assert.Equal(5f, ground.Settings.GetUp.Presses);
        Assert.Equal(10f, ground.Settings.Presses.MaxPerSecond);
        Assert.Equal(3f, ground.Preset("trois-pressions")!.GetUp.Presses);
        Assert.Equal(8f, ground.Preset("huit-pressions")!.GetUp.Presses);
        Assert.Equal(6f, ground.Preset("plafond-6")!.Presses.MaxPerSecond);
        Assert.Equal(0f, ground.Preset("sans-plafond")!.Presses.MaxPerSecond);
        Assert.Equal(EarlyPress.Held, ground.Settings.Presses.Early);
        Assert.Equal(EarlyPress.Lost, ground.Preset("pressions-perdues")!.Presses.Early);
        Assert.Equal(0f, ground.Preset("sans-fatigue")!.Fatigue.PerPress);
        Assert.False(ground.Preset("sans-lutte")!.Struggle.Enabled);
        Assert.Equal(LetGoInput.Move, ground.Preset("lacher-en-bougeant")!.Struggle.LetGo);
        Assert.Equal(0f, ground.Preset("poing-assomme")!.Causes["melee:unarmed"].MinForceRatio);
        Assert.True(ground.Preset("ia-rapide")!.ValuesOf("thug").PressRate > ground.Settings.ValuesOf("thug").PressRate);
        Assert.True(ground.Preset("ia-lente")!.ValuesOf("thug").PressRate < ground.Settings.ValuesOf("thug").PressRate);
        PositionSettings lateral = ground.Preset("positions-egales")!.Position(GroundSettings.Lateral);
        PositionSettings mounted = ground.Preset("positions-egales")!.Position(GroundSettings.Mounted);
        Assert.Equal((lateral.Start, lateral.Attacker, lateral.Defender), (mounted.Start, mounted.Attacker, mounted.Defender));
        // A preset keeps what it does not name: the causes, the other positions, the weapons.
        GroundSettings three = ground.Preset("trois-pressions")!;
        Assert.Equal(ground.Settings.Causes.Keys.Order(), three.Causes.Keys.Order());
        Assert.Equal(ground.Settings.Positions.Keys.Order(), three.Positions.Keys.Order());
        Assert.Equal(ground.Settings.ForceOf("bat"), three.ForceOf("bat"));
        Assert.Null(ground.Preset("absent"));

        // The trial values: side attacks are easier to escape than a hold astride (the validated contract).
        PositionSettings side = ground.Settings.Position(GroundSettings.Lateral), hold = ground.Settings.Position(GroundSettings.LateralHold), astride = ground.Settings.Position(GroundSettings.Mounted);
        Assert.True(side.Defender / side.Attacker > hold.Defender / hold.Attacker);
        Assert.True(hold.Defender / hold.Attacker > astride.Defender / astride.Attacker);
        Assert.True(side.Start <= hold.Start && hold.Start <= astride.Start);
    }

    /// <summary>The trial classification of the causes that exist (E0 audit), as the pack ships it.</summary>
    [Theory]
    [InlineData(HitMethod.Door, "door", true)]
    [InlineData(HitMethod.Melee, "blunt", true)]
    [InlineData(HitMethod.Thrown, "thrown", false)]
    [InlineData(HitMethod.Melee, "sharp", false)]
    public void The_pack_classifies_the_existing_causes(HitMethod method, string damageType, bool knockedOut)
    {
        ContentDatabase pack = Pack();
        GameWorld world = GameWorld.Create(pack.Levels["a03_agresseur"], pack.Definitions, seed: 1);
        Actor thug = world.Actors.First(a => a != world.Player);

        world.Combat.ApplyHit(thug, new Hit(0f, damageType, true, 2f, Vector2.UnitX, 0f, world.Player, method));

        Assert.Equal(ActorState.KnockedDown, thug.State);
        Assert.Equal(!knockedOut, thug.Ground!.Conscious);
        Assert.True(thug.Ground.ByEffort);
    }

    /// <summary>A punch: conscious between equals, knocked out when the puncher is much stronger (threshold 1.5).</summary>
    [Theory]
    [InlineData("thug", false)]
    [InlineData("brute", true)]
    public void A_punch_knocks_out_only_above_the_force_threshold(string puncher, bool knockedOut)
    {
        ContentDatabase pack = Pack();
        LevelDefinition level = BodyWidthTests.Copy(pack.Levels["a03_agresseur"]);
        level.Actors[0].Definition = puncher;
        GameWorld world = GameWorld.Create(level, pack.Definitions, seed: 1);
        Actor source = world.Actors.First(a => a != world.Player);

        world.Combat.ApplyHit(world.Player, new Hit(0f, "unarmed", true, 2.2f, Vector2.UnitX, 0f, source, HitMethod.Melee));

        Assert.Equal(!knockedOut, world.Player.Ground!.Conscious);
        if (knockedOut) Assert.Equal(1.2f, world.Player.Ground.KnockedOutTotal, 3);
    }

    // ------------------------------------------------------------------ a wrong ground.json is reported, not applied silently

    private static ContentDatabase LoadWith(string groundJson)
    {
        string root = Path.Combine(Path.GetTempPath(), "pain-a03-" + Guid.NewGuid().ToString("N"));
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

    [Theory]
    [InlineData("""{ "getUp": { "presses": 0 } }""", "getUp.presses")]
    [InlineData("""{ "getUp": { "delay": -1 } }""", "getUp.delay")]
    [InlineData("""{ "presses": { "maxPerSecond": -2 } }""", "presses.maxPerSecond")]
    [InlineData("""{ "presses": { "swallowAfter": -0.1 } }""", "presses.swallowAfter")]
    [InlineData("""{ "struggle": { "attackerStep": 0 } }""", "struggle.attackerStep")]
    [InlineData("""{ "struggle": { "defenderStep": -0.1 } }""", "struggle.attackerStep")]
    [InlineData("""{ "struggle": { "prefer": "debout" } }""", "struggle.prefer")]
    [InlineData("""{ "fatigue": { "floor": 1.5 } }""", "fatigue.floor")]
    [InlineData("""{ "fatigue": { "perPress": -0.1 } }""", "'fatigue' values")]
    [InlineData("""{ "ai": { "jitter": 1 } }""", "ai.jitter")]
    [InlineData("""{ "ai": { "letGoBelowEndurance": 2 } }""", "ai.letGoBelowEndurance")]
    [InlineData("""{ "causes": { "explosion": {} } }""", "causes.explosion")]
    [InlineData("""{ "causes": { "door": { "effort": 0 } } }""", "causes.door.effort")]
    [InlineData("""{ "causes": { "door": { "seconds": -1 } } }""", "causes.door")]
    [InlineData("""{ "causes": { "door": { "minForceRatio": -1 } } }""", "causes.door.minForceRatio")]
    [InlineData("""{ "positions": { "lateral": { "start": 1 } } }""", "positions.lateral.start")]
    [InlineData("""{ "positions": { "lateral": { "start": 0 } } }""", "positions.lateral.start")]
    [InlineData("""{ "positions": { "lateral": { "defender": 0 } } }""", "positions.lateral")]
    [InlineData("""{ "positions": { "lateral": { "pushSpeed": -1 } } }""", "positions.lateral")]
    [InlineData("""{ "animationPositions": { "etranglement": "mounted" } }""", "animationPositions.etranglement")]
    [InlineData("""{ "positions": { "mounted": {} }, "animationPositions": { "stomp": "debout" } }""", "animationPositions.stomp")]
    [InlineData("""{ "weaponForce": { "bat": 0 } }""", "weaponForce.bat")]
    [InlineData("""{ "actors": { "thug": { "strength": 0 } } }""", "actors.thug")]
    [InlineData("""{ "actors": { "thug": { "pressRate": -1 } } }""", "actors.thug")]
    [InlineData("""{ "presets": { "x": { "getUp": { "presses": -3 } } } }""", "preset x")]
    [InlineData("""{ "presets": [] }""", "'presets' must be an object")]
    [InlineData("""{ "presets": { "x": 3 } }""", "Preset 'x'")]
    [InlineData("""{ "relevementAutomatique": true }""", "relevementAutomatique")]
    [InlineData("""{ "presses": { "early": "doubled" } }""", "ground.json")]
    public void A_wrong_ground_file_is_an_error(string json, string expected)
    {
        ContentDatabase content = LoadWith(json);

        Assert.Contains(content.Diagnostics.Errors, e => e.ToString().Contains(expected, StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("""{ "weaponForce": { "tronconneuse": 2 } }""", "weaponForce.tronconneuse")]
    [InlineData("""{ "actors": { "ninja": { "strength": 2 } } }""", "actors.ninja")]
    public void An_unknown_weapon_or_character_is_a_warning(string json, string expected)
    {
        ContentDatabase content = LoadWith(json);

        Assert.Empty(content.Diagnostics.Errors.Select(e => e.ToString()));
        Assert.Contains(content.Diagnostics.Warnings, w => w.ToString().Contains(expected, StringComparison.Ordinal));
    }

    /// <summary>A pack can carry the file switched off: loaded and validated, but no rule runs.</summary>
    [Fact]
    public void A_ground_file_switched_off_creates_no_rules()
    {
        ContentDatabase content = LoadWith("""{ "enabled": false }""");

        Assert.Empty(content.Diagnostics.Errors.Select(e => e.ToString()));
        Assert.NotNull(content.Definitions.Ground);
        Assert.Null(GameWorld.Create(content.Levels["arena"], content.Definitions, seed: 1).Ground);
    }

    /// <summary>An empty file is the built-in defaults: valid, with the three positions and a default cause.</summary>
    [Fact]
    public void An_empty_ground_file_is_valid_defaults()
    {
        ContentDatabase content = LoadWith("{}");

        Assert.Empty(content.Diagnostics.Items.Where(d => d.Severity != Severity.Info).Select(d => d.ToString()));
        GameWorld world = GameWorld.Create(content.Levels["arena"], content.Definitions, seed: 1);
        Assert.NotNull(world.Ground);
        Assert.Equal(5f, world.Ground!.Settings.GetUp.Presses);
        Assert.Equal(10f, world.Ground.Settings.Presses.MaxPerSecond);
    }
}
