namespace TopDown.Core.Definitions;

/// <summary>Every gameplay definition available to a world, indexed by id.</summary>
public sealed class DefinitionSet
{
    public DefinitionSet(
        IReadOnlyDictionary<string, WeaponDefinition> weapons,
        IReadOnlyDictionary<string, ActorDefinition> actors,
        IReadOnlyDictionary<string, TileDefinition> tiles,
        IReadOnlyDictionary<string, DoorDefinition> doors,
        IReadOnlyDictionary<string, ModifierDefinition> modifiers,
        GameRules rules)
    {
        Weapons = weapons;
        Actors = actors;
        Tiles = tiles;
        Doors = doors;
        Modifiers = modifiers;
        Rules = rules;
    }

    public IReadOnlyDictionary<string, WeaponDefinition> Weapons { get; }
    public IReadOnlyDictionary<string, ActorDefinition> Actors { get; }
    public IReadOnlyDictionary<string, TileDefinition> Tiles { get; }
    public IReadOnlyDictionary<string, DoorDefinition> Doors { get; }
    public IReadOnlyDictionary<string, ModifierDefinition> Modifiers { get; }
    public GameRules Rules { get; }

    /// <summary>
    /// Experimental framing and engagement settings (ACTION-02). Null unless a loaded pack brings them: none
    /// of that code runs then.
    /// </summary>
    public Fairness.FairnessSettings? Fairness { get; init; }
    /// Experimental floor rules (ACTION-03): knocked out or conscious by cause, getting up by effort,
    /// struggles. Null unless a loaded pack brings a <c>ground.json</c>: none of that code runs then.
    /// </summary>
    public Ground.GroundSettings? Ground { get; set; }

    /// <summary>
    /// ACTION-04/E3b: the resistance to punches. Null unless a loaded pack brings a <c>punches.json</c>: none of that code
    /// runs then.
    /// </summary>
    public PunchSettings? Punches { get; init; }

    /// <summary>
    /// ACTION-04/E1: the difficulty level the next worlds are created with. Null unless a loaded pack brings a
    /// <c>difficulty.json</c> (then Normal, the identity, until a later lot lets the player choose): none of that code
    /// runs then. Applied per character when a world is created; never written into these definitions.
    /// </summary>
    public TopDown.Core.Difficulty.DifficultyLevel? Difficulty { get; set; }

    /// <summary>
    /// ACTION-04/E3a: the combat style of a character that appears (the player included). Always null in the game: no file,
    /// menu or option gives one. ACTION-05 will; until then only the tests plug a style here, to check the layer.
    /// </summary>
    internal Func<World.Actor, TopDown.Core.Difficulty.CombatStyle?>? StyleOf { get; set; }

    public WeaponDefinition Weapon(string id) => Find(Weapons, id, "weapon");
    public ActorDefinition Actor(string id) => Find(Actors, id, "actor");
    public TileDefinition Tile(string id) => Find(Tiles, id, "tile");
    public DoorDefinition Door(string id) => Find(Doors, id, "door");

    private static T Find<T>(IReadOnlyDictionary<string, T> table, string id, string kind) =>
        table.TryGetValue(id, out T? value)
            ? value
            : throw new KeyNotFoundException($"Unknown {kind} definition '{id}'.");
}
