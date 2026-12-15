using System.Numerics;
using TopDown.Content;
using TopDown.Core.Definitions;
using TopDown.Core.Fairness;
using TopDown.Core.World;

namespace TopDown.Tests;

/// <summary>Shared by the tests and probes of the ACTION-02 prototype (framing and fair engagement).</summary>
internal static class Action02Support
{
    public const float Dt = 1f / 120f;

    public static string RepositoryRoot
    {
        get
        {
            DirectoryInfo? directory = new(AppContext.BaseDirectory);
            while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "TopDown.slnx"))) directory = directory.Parent;
            return directory?.FullName ?? throw new InvalidOperationException("Repository root not found.");
        }
    }

    /// <summary>The action profile with the prototype pack (tools/Prototypes/action02).</summary>
    public static ContentDatabase LoadPrototype() => Cached.Value;

    private static readonly Lazy<ContentDatabase> Cached = new(() => ContentLoader.Load(new ContentLoadOptions
    {
        ContentRoot = Path.Combine(RepositoryRoot, "Content"),
        ModsRoot = Path.Combine(RepositoryRoot, "tools", "Prototypes"),
        EnabledMods = ["action02"],
    }));

    /// <summary>A content profile as shipped (mods from Mods/).</summary>
    public static ContentDatabase LoadProfile(params string[] mods) => ContentLoader.Load(new ContentLoadOptions
    {
        ContentRoot = Path.Combine(RepositoryRoot, "Content"),
        ModsRoot = Path.Combine(RepositoryRoot, "Mods"),
        EnabledMods = mods,
    });

    public static LevelDefinition Copy(LevelDefinition level) => BodyWidthTests.Copy(level);

    /// <summary>The same definitions with other fairness settings (or none).</summary>
    public static DefinitionSet With(DefinitionSet definitions, FairnessSettings? fairness) =>
        new(definitions.Weapons, definitions.Actors, definitions.Tiles, definitions.Doors, definitions.Modifiers, definitions.Rules) { Fairness = fairness };

    /// <summary>A deep copy of the settings, to change one value in a test.</summary>
    public static FairnessSettings Copy(FairnessSettings settings) =>
        System.Text.Json.JsonSerializer.Deserialize<FairnessSettings>(
            System.Text.Json.JsonSerializer.Serialize(settings, TopDown.Content.Json.ContentJson.Options), TopDown.Content.Json.ContentJson.Options)!;

    public static FairnessSettings Variant(FairnessSettings settings, FairnessVariant variant)
    {
        FairnessSettings copy = Copy(settings);
        copy.Variant = variant;
        return copy;
    }

    /// <summary>An empty hall of <paramref name="tiles"/> tiles a side, walls around.</summary>
    public static LevelDefinition Hall(ContentDatabase content, int tiles) => Probes.Action02E0Probes.Hall(content, tiles);

    /// <summary>World position of the centre of a tile position as written in levels.</summary>
    public static Vector2 At(float tileX, float tileY) => new((tileX + 0.5f) * 32f, (tileY + 0.5f) * 32f);

    public static LevelActor Guard(string id, Vector2 tile, float facingDegrees, string weapon, string behavior = "guard") => new()
    {
        Id = id, Definition = "guard", Position = tile, FacingDegrees = facingDegrees, WeaponId = weapon,
        Behavior = Enum.Parse<AiBehavior>(behavior, ignoreCase: true),
    };

    public static void Step(GameWorld world, PlayerCommands commands = default)
    {
        world.Step(Dt, commands);
        world.ClearEvents();
    }
}
