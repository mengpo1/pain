using System.Text.Json;
using TopDown.Content;
using TopDown.Content.Json;
using TopDown.Core.Definitions;
using Xunit.Abstractions;

namespace TopDown.Tests;

/// <summary>
/// Where the art and music of the levels a thermal profile offers come from (SIGNAL-01B, mengpo1/pain#18).
/// A level offered in the menu of Noct or Signal (campaign or extra levels) must not draw a texture, nor play a
/// music or an ambience, that the action pack ("base") provides and the profile's own pack does not replace. Sound
/// effects are shared: the action pack's ones the thermal levels already used (SIGNAL-01, mengpo1/pain#17) are
/// allowed, listed in <see cref="SharedActionSounds"/>. Levels loaded but not offered (technical launches with
/// <c>--level</c>) are not covered.
/// </summary>
public class OfferedLevelProvenanceTests(ITestOutputHelper output)
{
    private const string ActionPack = "base";

    private static readonly (string Profile, string Mod)[] ThermalProfiles = [("noct", "noct_prototype"), ("signal", "noct_inspired")];

    /// <summary>
    /// Art left out of the level check because no level chooses it: the engine draws it by a fixed id in every level
    /// of a profile (fx: blood, gore, muzzle flash, bullets, sparks, shards, smoke; ui: crosshair, arrow), whichever
    /// level names it. Fonts are another catalogue (menu, HUD), chosen by the profile's theme, never named by a level.
    /// The same goes for the profile's generic sounds (game.json "sounds") and its modifiers, chosen in the menu for
    /// every level. They are the profile pack's business: <see cref="The_global_art_left_out_is_each_thermal_pack_s_own"/>
    /// checks that both thermal packs provide them today.
    /// </summary>
    internal static readonly string[] GlobalArtPrefixes = ["fx.", "ui."];

    /// <summary>
    /// Action pack sound effects the thermal levels shared before SIGNAL-01 (7 to 11 per level, see the study on
    /// mengpo1/pain#17): weapons, hits, glass, pickups, falls. Allowed. Any other sound of the action pack in an
    /// offered thermal level fails the check until it is reviewed and added here.
    /// </summary>
    internal static readonly string[] SharedActionSounds =
    [
        "sound.death", "sound.empty", "sound.flare", "sound.glass", "sound.groan", "sound.hit_blunt",
        "sound.hit_sharp", "sound.pickup", "sound.pistol", "sound.revolver", "sound.shotgun", "sound.swing",
    ];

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

    internal static ContentDatabase Load(params string[] mods) => ContentLoader.Load(new ContentLoadOptions
    {
        ContentRoot = Path.Combine(RepositoryRoot, "Content"),
        ModsRoot = Path.Combine(RepositoryRoot, "Mods"),
        EnabledMods = mods,
    });

    /// <summary>The assets a level uses, by kind. Texture and sound ids resolve through <see cref="AssetCatalog"/>.</summary>
    internal sealed record LevelAssets(
        SortedSet<string> Textures,
        SortedSet<string> Sounds,
        SortedSet<string> Animations,
        SortedSet<string> GlobalArt,
        string? Music,
        string? Ambience);

    /// <summary>
    /// Every asset <paramref name="level"/> uses, directly or through the definitions it names:
    /// tiles (legend, door symbols, what they break into), doors (symbols and listed doors), characters (placed,
    /// the player, spawned by triggers), weapons (on the floor, as loot, the one each character holds and its
    /// natural weapon), and the animations of those characters (named, or the whole animation set): each animation draws
    /// all its frames from one sheet, its texture. Music: the level's, else the profile's menu music, as the game
    /// plays it.
    /// </summary>
    internal static LevelAssets Collect(ContentDatabase content, LevelDefinition level)
    {
        DefinitionSet definitions = content.Definitions;
        AssetCatalog assets = content.Assets;
        var sources = new List<object> { level };

        var tiles = new HashSet<string>(level.Legend.Values.Concat(level.DoorSymbols.Values.Select(d => d.Tile)), StringComparer.Ordinal);
        var pendingTiles = new Queue<string>(tiles);
        while (pendingTiles.TryDequeue(out string? tile))
        {
            if (!definitions.Tiles.TryGetValue(tile, out TileDefinition? definition)) continue;
            sources.Add(definition);
            if (definition.BreaksInto is { } broken && tiles.Add(broken)) pendingTiles.Enqueue(broken);
        }

        foreach (string door in level.DoorSymbols.Values.Select(d => d.Door).Concat(level.Doors.Select(d => d.Definition)).Distinct())
            if (definitions.Doors.TryGetValue(door, out DoorDefinition? definition)) sources.Add(definition);

        IEnumerable<LootEntry> loot = level.Player.Inventory.Concat(level.Items.SelectMany(i => i.Loot)).Concat(level.Interactables.SelectMany(i => i.Loot));
        var weapons = new HashSet<string?>(level.Weapons.Select(w => w.Definition).Concat(loot.Select(l => l.Weapon)));

        // Each character with the weapon it holds: the one the level gives it, else its definition's (LevelBuilder);
        // a character spawned by a trigger holds its definition's. Its natural weapon is always there.
        IEnumerable<(string? Id, string? Weapon)> characters = level.Actors.Select(a => ((string?)a.Definition, a.WeaponId))
            .Append((level.Player.Definition, level.Player.WeaponId))
            .Concat(level.Triggers.SelectMany(t => t.Actions).Where(a => a.Type == TriggerActionType.Spawn).Select(a => (a.Definition, (string?)null)));
        var animations = new SortedSet<string>(StringComparer.Ordinal);
        var characterIds = new HashSet<string>(StringComparer.Ordinal);
        foreach ((string? id, string? held) in characters)
        {
            if (id is null || !definitions.Actors.TryGetValue(id, out ActorDefinition? actor)) continue;
            weapons.Add(held ?? actor.WeaponId);
            weapons.Add(actor.NaturalWeaponId);
            if (!characterIds.Add(id)) continue;
            sources.Add(actor);
            if (actor.Sprites.AnimationSet is { } set)
                animations.UnionWith(assets.Animations.Keys.Where(k => k.StartsWith(set + ".", StringComparison.Ordinal)));
        }

        foreach (string? id in weapons)
            if (id is not null && id != "none" && definitions.Weapons.TryGetValue(id, out WeaponDefinition? weapon)) sources.Add(weapon);

        var textures = new SortedSet<string>(StringComparer.Ordinal);
        var sounds = new SortedSet<string>(StringComparer.Ordinal);
        var global = new SortedSet<string>(StringComparer.Ordinal);
        foreach (string value in sources.SelectMany(Strings))
        {
            if (assets.Animations.ContainsKey(value)) animations.Add(value);
            else if (assets.Sounds.ContainsKey(value)) sounds.Add(value);
            else if (assets.Textures.ContainsKey(value)) (IsGlobalArt(value) ? global : textures).Add(value);
        }

        foreach (string animation in animations)
        {
            string sheet = assets.Animations[animation].Texture;
            (IsGlobalArt(sheet) ? global : textures).Add(sheet);
        }

        return new LevelAssets(textures, sounds, animations, global, level.Music ?? content.Game.MenuMusic, level.Ambience);
    }

    private static bool IsGlobalArt(string id) => GlobalArtPrefixes.Any(p => id.StartsWith(p, StringComparison.Ordinal));

    private static readonly JsonSerializerOptions WalkOptions = new(ContentJson.Options) { WriteIndented = false };

    /// <summary>Every string value of <paramref name="value"/> as the content files spell it (keys left out).</summary>
    private static List<string> Strings(object value)
    {
        // JsonDocument, not JsonNode: a legend may hold keys that differ only by case ("B", "b").
        using JsonDocument document = JsonDocument.Parse(JsonSerializer.Serialize(value, value.GetType(), WalkOptions));
        var found = new List<string>();
        Walk(document.RootElement);
        return found;

        void Walk(JsonElement element)
        {
            switch (element.ValueKind)
            {
                case JsonValueKind.Object: foreach (JsonProperty property in element.EnumerateObject()) Walk(property.Value); break;
                case JsonValueKind.Array: foreach (JsonElement item in element.EnumerateArray()) Walk(item); break;
                case JsonValueKind.String: found.Add(element.GetString()!); break;
            }
        }
    }

    private static string? PackOf(IReadOnlyDictionary<string, AssetEntry> catalog, string? id) =>
        id is not null && catalog.TryGetValue(id, out AssetEntry? entry) ? entry.PackId : null;

    /// <summary>What <paramref name="level"/> takes from the action pack that it may not, as readable lines.</summary>
    internal static List<string> Problems(ContentDatabase content, LevelDefinition level)
    {
        LevelAssets used = Collect(content, level);
        AssetCatalog assets = content.Assets;
        var problems = new List<string>();
        List<string> textures = used.Textures.Where(t => PackOf(assets.Textures, t) == ActionPack).ToList();
        if (textures.Count > 0) problems.Add($"{level.Id}: {textures.Count} action pack textures: {string.Join(" ", textures)}");
        if (PackOf(assets.Sounds, used.Music) == ActionPack) problems.Add($"{level.Id}: action pack music {used.Music}");
        if (PackOf(assets.Sounds, used.Ambience) == ActionPack) problems.Add($"{level.Id}: action pack ambience {used.Ambience}");
        // The level's own music and ambience fields are checked above, as music and ambience.
        List<string> sounds = used.Sounds.Where(s => s != level.Music && s != level.Ambience)
            .Where(s => PackOf(assets.Sounds, s) == ActionPack && !SharedActionSounds.Contains(s)).ToList();
        if (sounds.Count > 0) problems.Add($"{level.Id}: action pack sounds not shared before: {string.Join(" ", sounds)}");
        return problems;
    }

    private static IEnumerable<LevelDefinition> OfferedLevels(ContentDatabase content) =>
        content.PlayableCampaign.Concat(content.PlayableExtraLevels);

    /// <summary>The check itself: on main before SIGNAL-01B, Signal's demo and arena failed it; Noct always passed.</summary>
    [Theory]
    [InlineData("noct", "noct_prototype")]
    [InlineData("signal", "noct_inspired")]
    public void The_levels_a_thermal_profile_offers_take_no_texture_music_or_ambience_from_the_action_pack(string profile, string mod)
    {
        ContentDatabase content = Load(mod);
        var problems = new List<string>();
        foreach (LevelDefinition level in OfferedLevels(content))
        {
            LevelAssets used = Collect(content, level);
            output.WriteLine($"{profile} {level.Id}: textures {used.Textures.Count}, animations {used.Animations.Count}, sounds {used.Sounds.Count} " +
                $"(shared from the action pack: {string.Join(" ", used.Sounds.Where(s => PackOf(content.Assets.Sounds, s) == ActionPack))}), " +
                $"music {used.Music} ({PackOf(content.Assets.Sounds, used.Music)}), ambience {used.Ambience ?? "-"}, left out as global art {used.GlobalArt.Count}");
            problems.AddRange(Problems(content, level).Select(p => $"{profile}: {p}"));
        }

        Assert.NotEmpty(OfferedLevels(content));
        Assert.True(problems.Count == 0, string.Join(Environment.NewLine, problems));
    }

    /// <summary>
    /// What the check finds in the action levels Signal no longer offers (SIGNAL-01, mengpo1/pain#17): offering
    /// them again fails it. These counts are the study's: demo, 45 textures (floors, wall, props, the dog), the
    /// action music, the dog's bark and the SMG; arena, the dog's 17 textures, the action music and the bark.
    /// </summary>
    [Theory]
    [InlineData("demo", 45, "sound.dog_bark sound.smg")]
    [InlineData("arena", 17, "sound.dog_bark")]
    public void The_action_levels_signal_no_longer_offers_would_fail_the_check(string id, int textures, string sounds)
    {
        ContentDatabase content = Load("noct_inspired");
        Assert.DoesNotContain(id, OfferedLevels(content).Select(l => l.Id));

        Assert.Equal(
            [
                $"{id}: {textures} action pack textures: {string.Join(" ", Collect(content, content.Levels[id]).Textures.Where(t => PackOf(content.Assets.Textures, t) == ActionPack))}",
                $"{id}: action pack music music.action",
                $"{id}: action pack sounds not shared before: {sounds}",
            ],
            Problems(content, content.Levels[id]));

        // Offered again (the change SIGNAL-01B removed), it fails the check of the offered levels.
        content.Game.ExtraLevels.Add(id);
        Assert.Contains(id, OfferedLevels(content).Select(l => l.Id));
        Assert.NotEmpty(OfferedLevels(content).SelectMany(level => Problems(content, level)));
    }

    /// <summary>Each shared sound is used by an offered thermal level: the list holds nothing it does not need.</summary>
    [Fact]
    public void Every_shared_action_sound_is_used_by_an_offered_thermal_level()
    {
        var used = new SortedSet<string>(StringComparer.Ordinal);
        foreach ((_, string mod) in ThermalProfiles)
        {
            ContentDatabase content = Load(mod);
            foreach (LevelDefinition level in OfferedLevels(content))
                used.UnionWith(Collect(content, level).Sounds.Where(s => PackOf(content.Assets.Sounds, s) == ActionPack));
        }

        Assert.Equal(SharedActionSounds.Order(StringComparer.Ordinal), used);
    }

    /// <summary>
    /// The art left out of the level check is each thermal profile's own today: every fx and ui texture of the action
    /// pack is replaced by the profile's pack, and the font of the profile's theme comes from it (the action pack's
    /// fonts stay loaded: "font.ui" is only the engine's fallback for an unknown font).
    /// </summary>
    [Theory]
    [InlineData("noct_prototype")]
    [InlineData("noct_inspired")]
    public void The_global_art_left_out_is_each_thermal_pack_s_own(string mod)
    {
        ContentDatabase action = Load();
        ContentDatabase content = Load(mod);
        List<string> global = action.Assets.Textures.Keys.Where(IsGlobalArt).ToList();

        Assert.Equal(13, global.Count);
        Assert.All(global, id => Assert.Equal(mod, PackOf(content.Assets.Textures, id)));
        Assert.Equal(mod, PackOf(content.Assets.Fonts, content.Theme.Ui.Font));
        // The engine draws these by fixed ids; any other texture is named by content and goes through the level check.
        Assert.Equal(["fx.", "ui."], GlobalArtPrefixes);
    }

    /// <summary>The loader builds plain dictionaries: a test adds a definition of its own to them.</summary>
    private static void Add<T>(IReadOnlyDictionary<string, T> definitions, string id, T definition) =>
        ((IDictionary<string, T>)definitions)[id] = definition;

    private static T Copy<T>(T value) => JsonSerializer.Deserialize<T>(JsonSerializer.Serialize(value, WalkOptions), WalkOptions)!;

    /// <summary>
    /// The check follows every path from a level to an asset. Each case gives an offered Signal level (outpost) an
    /// asset of the action pack in two steps: first the asset, or a new definition using it, exists but nothing in
    /// the level leads to it (the level still passes); then the path under test, and only it, leads to it (caught).
    /// </summary>
    [Theory]
    [InlineData("a tile of its legend")]
    [InlineData("a tile its tiles break into")]
    [InlineData("a door symbol")]
    [InlineData("a listed door")]
    [InlineData("a placed character")]
    [InlineData("a character spawned by a trigger")]
    [InlineData("the player's definition")]
    [InlineData("a character's default weapon")]
    [InlineData("a character's natural weapon")]
    [InlineData("a weapon on the floor")]
    [InlineData("a weapon in a character's hands")]
    [InlineData("a weapon in the player's hands")]
    [InlineData("a weapon the player carries")]
    [InlineData("a weapon given by an item")]
    [InlineData("a weapon found in a container")]
    [InlineData("an animation of a character's set")]
    [InlineData("an animation a character names")]
    [InlineData("a weapon's sound not shared before")]
    [InlineData("a prop")]
    [InlineData("a decor")]
    [InlineData("a roof")]
    [InlineData("an item")]
    [InlineData("a container once used")]
    [InlineData("the level music")]
    [InlineData("the menu music the level falls back to")]
    [InlineData("the ambience")]
    [InlineData("a sound effect not shared before")]
    public void The_check_follows_every_path_to_an_asset(string path)
    {
        ContentDatabase content = Load("noct_inspired");
        LevelDefinition outpost = content.Levels["outpost"];
        DefinitionSet definitions = content.Definitions;
        Assert.Empty(Problems(content, outpost));

        string actionTexture = content.Assets.Textures.Values.First(t => t.PackId == ActionPack && !IsGlobalArt(t.Id)).Id;
        string actionMusic = content.Assets.Sounds.Values.First(s => s.PackId == ActionPack && s.Id.StartsWith("music.", StringComparison.Ordinal)).Id;
        string actionSound = content.Assets.Sounds.Values.First(s => s.PackId == ActionPack && s.Id.StartsWith("sound.", StringComparison.Ordinal) && !SharedActionSounds.Contains(s.Id)).Id;
        string actionTile = definitions.Tiles.Values.First(t => PackOf(content.Assets.Textures, t.SpriteId) == ActionPack).Id;
        string floor = outpost.Legend.Values.First(t => definitions.Tiles[t].BreaksInto is null && !definitions.Tiles[t].BlocksMovement);
        string nativeBody = definitions.Actors[outpost.Player.Definition].Sprites.Body;

        // New definitions drawn with Signal's art, but for what the case gives them from the action pack.
        string Door()
        {
            DoorDefinition door = Copy(definitions.Doors.Values.First());
            door.Id = "probe_door";
            door.SpriteId = actionTexture;
            Add(definitions.Doors, door.Id, door);
            return door.Id;
        }

        string Weapon(bool actionSprite = true)
        {
            WeaponDefinition weapon = Copy(definitions.Weapons[definitions.Actors[outpost.Player.Definition].WeaponId ?? definitions.Weapons.Keys.First()]);
            weapon.Id = "probe_weapon";
            if (actionSprite) weapon.HeldSprite = actionTexture;
            Add(definitions.Weapons, weapon.Id, weapon);
            return weapon.Id;
        }

        ActorDefinition Character(string? body = null)
        {
            ActorDefinition actor = Copy(definitions.Actors[outpost.Player.Definition]);
            actor.Id = "probe_character";
            actor.Sprites.Body = body ?? nativeBody;
            actor.WeaponId = null;
            actor.NaturalWeaponId = null;
            Add(definitions.Actors, actor.Id, actor);
            return actor;
        }

        string Animation(string id)
        {
            content.Assets.SetAnimation(id, new AnimationDefinition { Texture = actionTexture, FrameWidth = 32, FrameHeight = 32 });
            return id;
        }

        LevelActor Placed(ActorDefinition actor) => new() { Definition = actor.Id, Position = outpost.Player.Position };

        Action leadThere;
        switch (path)
        {
            case "a tile of its legend": leadThere = () => outpost.Legend["~"] = actionTile; break;
            case "a tile its tiles break into": leadThere = () => definitions.Tiles[floor].BreaksInto = actionTile; break;
            case "a door symbol": { string door = Door(); leadThere = () => outpost.DoorSymbols["~"] = new LevelDoorSymbol { Tile = floor, Door = door }; } break;
            case "a listed door": { string door = Door(); leadThere = () => outpost.Doors.Add(new LevelDoor { Definition = door, Tile = new(1, 1) }); } break;
            case "a placed character": { ActorDefinition actor = Character(actionTexture); leadThere = () => outpost.Actors.Add(Placed(actor)); } break;
            case "a character spawned by a trigger":
                {
                    ActorDefinition actor = Character(actionTexture);
                    leadThere = () => outpost.Triggers.Add(new TriggerDefinition { Actions = [new TriggerAction { Type = TriggerActionType.Spawn, Definition = actor.Id }] });
                }
                break;
            case "the player's definition": { ActorDefinition actor = Character(actionTexture); leadThere = () => outpost.Player.Definition = actor.Id; } break;
            case "a character's default weapon": { string weapon = Weapon(); ActorDefinition actor = Character(); leadThere = () => { actor.WeaponId = weapon; outpost.Actors.Add(Placed(actor)); }; } break;
            case "a character's natural weapon": { string weapon = Weapon(); ActorDefinition actor = Character(); leadThere = () => { actor.NaturalWeaponId = weapon; outpost.Actors.Add(Placed(actor)); }; } break;
            case "a weapon on the floor": { string weapon = Weapon(); leadThere = () => outpost.Weapons.Add(new LevelWeapon { Definition = weapon }); } break;
            case "a weapon in a character's hands": { string weapon = Weapon(); leadThere = () => outpost.Actors[0].WeaponId = weapon; } break;
            case "a weapon in the player's hands": { string weapon = Weapon(); leadThere = () => outpost.Player.WeaponId = weapon; } break;
            case "a weapon the player carries": { string weapon = Weapon(); leadThere = () => outpost.Player.Inventory.Add(new LootEntry { Weapon = weapon }); } break;
            case "a weapon given by an item":
                { string weapon = Weapon(); leadThere = () => outpost.Items.Add(new LevelItem { Id = "probe", Sprite = outpost.Props[0].Sprite, Loot = [new LootEntry { Weapon = weapon }] }); }
                break;
            case "a weapon found in a container":
                { string weapon = Weapon(); leadThere = () => outpost.Interactables.Add(new LevelInteractable { Id = "probe", Sprite = outpost.Props[0].Sprite, Loot = [new LootEntry { Weapon = weapon }] }); }
                break;
            case "an animation of a character's set":
                { Animation("probe_set.walk"); ActorDefinition actor = Character(); leadThere = () => { actor.Sprites.AnimationSet = "probe_set"; outpost.Actors.Add(Placed(actor)); }; }
                break;
            case "an animation a character names":
                { string animation = Animation("probe_animation"); ActorDefinition actor = Character(); leadThere = () => { actor.Sprites.Animations["walk"] = animation; outpost.Actors.Add(Placed(actor)); }; }
                break;
            case "a weapon's sound not shared before":
                { string weapon = Weapon(actionSprite: false); definitions.Weapons[weapon].Sounds.Attack = actionSound; leadThere = () => outpost.Weapons.Add(new LevelWeapon { Definition = weapon }); }
                break;
            case "a prop": leadThere = () => outpost.Props.Add(new LevelProp { Sprite = actionTexture }); break;
            case "a decor": leadThere = () => outpost.Decor.Add(new LevelDecor { Sprite = actionTexture }); break;
            case "a roof": leadThere = () => outpost.Roofs.Add(new LevelRoof { Sprite = actionTexture, Width = 1, Height = 1 }); break;
            case "an item": leadThere = () => outpost.Items.Add(new LevelItem { Id = "probe", Sprite = actionTexture }); break;
            case "a container once used": leadThere = () => outpost.Interactables.Add(new LevelInteractable { Id = "probe", Sprite = outpost.Props[0].Sprite, UsedSprite = actionTexture }); break;
            case "the level music": leadThere = () => outpost.Music = actionMusic; break;
            case "the menu music the level falls back to": content.Game.MenuMusic = actionMusic; leadThere = () => outpost.Music = null; break;
            case "the ambience": leadThere = () => outpost.Ambience = actionMusic; break;
            case "a sound effect not shared before":
                leadThere = () => outpost.Triggers.Add(new TriggerDefinition { Actions = [new TriggerAction { Type = TriggerActionType.PlaySound, Sound = actionSound }] });
                break;
            default: throw new ArgumentException(path);
        }

        Assert.Empty(Problems(content, outpost));
        leadThere();

        List<string> problems = Problems(content, outpost);
        output.WriteLine($"{path}: {string.Join(" | ", problems)}");
        Assert.NotEmpty(problems);
    }

    /// <summary>
    /// A character's default weapon counts only when it holds it: a weapon the level gives the character replaces it
    /// (as in tunnels, where the guard holds a shotgun, not its pistol), a character spawned by a trigger holds it.
    /// </summary>
    [Fact]
    public void A_default_weapon_counts_only_when_the_character_holds_it()
    {
        ContentDatabase content = Load("noct_inspired");
        LevelDefinition outpost = content.Levels["outpost"];
        DefinitionSet definitions = content.Definitions;
        string actionTexture = content.Assets.Textures.Values.First(t => t.PackId == ActionPack && !IsGlobalArt(t.Id)).Id;
        string native = definitions.Actors[outpost.Player.Definition].WeaponId ?? definitions.Weapons.Keys.First();
        WeaponDefinition weapon = Copy(definitions.Weapons[native]);
        weapon.Id = "probe_weapon";
        weapon.HeldSprite = actionTexture;
        Add(definitions.Weapons, weapon.Id, weapon);
        ActorDefinition actor = Copy(definitions.Actors[outpost.Player.Definition]);
        actor.Id = "probe_character";
        actor.WeaponId = weapon.Id;
        actor.NaturalWeaponId = null;
        Add(definitions.Actors, actor.Id, actor);

        outpost.Actors.Add(new LevelActor { Definition = actor.Id, WeaponId = native });
        Assert.Empty(Problems(content, outpost));
        outpost.Actors.Add(new LevelActor { Definition = actor.Id, WeaponId = "none" });
        Assert.Empty(Problems(content, outpost));

        outpost.Triggers.Add(new TriggerDefinition { Actions = [new TriggerAction { Type = TriggerActionType.Spawn, Definition = actor.Id }] });
        Assert.Equal([$"outpost: 1 action pack textures: {actionTexture}"], Problems(content, outpost));
    }
}
