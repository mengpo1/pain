using TopDown.Content;
using TopDown.Core.Definitions;
using TopDown.Core.Difficulty;
using TopDown.Core.World;

namespace TopDown.Desktop;

/// <summary>
/// ACTION-04/E2 (mengpo1/pain#56): which difficulty level the next level is played at. The choice is made in the main menu
/// and on the end-of-level screen, never during a level; it is saved per content profile in <see cref="UserSettings.Difficulty"/>.
/// <c>--difficulty</c> wins over the saved choice for the session without overwriting it; a choice made in the game is the
/// player's and is saved (the command line no longer applies after it). Normal is the default. A profile whose packs bring no
/// <c>difficulty.json</c> has no difficulty at all: no setting, nothing read, nothing saved, the worlds get none (as before).
/// </summary>
public sealed class DifficultySelection
{
    private readonly Action<string> _warn;

    public DifficultySelection(string? commandLine, Action<string> warn)
    {
        CommandLine = string.IsNullOrWhiteSpace(commandLine) ? null : commandLine.Trim();
        _warn = warn;
    }

    /// <summary>The level asked on the command line, until the player chooses one in the game.</summary>
    public string? CommandLine { get; private set; }

    /// <summary>The catalog of the loaded profile; null: the profile has no difficulty.</summary>
    public DifficultyCatalog? Catalog { get; private set; }

    /// <summary>The level the next world is created with; null exactly when <see cref="Catalog"/> is null.</summary>
    public DifficultyLevel? Active { get; private set; }

    /// <summary>
    /// Why <see cref="Active"/> is Normal instead of the level asked (saved or command line), shown in the main menu; null when
    /// the level asked is the active one.
    /// </summary>
    public string? Warning { get; private set; }

    /// <summary>Where <see cref="Active"/> comes from, for the log: none, default, saved, command line, fallback, choice.</summary>
    public string Source { get; private set; } = "none";

    /// <summary>Whether the menus offer the setting: only where a pack brings a catalog.</summary>
    public bool Offered => Catalog is not null;

    /// <summary>
    /// Resolves the active level for a newly loaded profile: the command line, else the saved choice of this profile, else
    /// Normal. A name the catalog does not have (unknown, or a level removed by a mod) gives Normal and a warning; the saved
    /// value is kept as it is, so that the level comes back if the pack that brings it is loaded again.
    /// </summary>
    public void Load(DifficultyCatalog? catalog, UserSettings settings, string profileId)
    {
        Catalog = catalog;
        Warning = null;
        if (catalog is null)
        {
            Active = null;
            Source = "none";
            if (CommandLine is not null) _warn($"--difficulty {CommandLine} is ignored: no loaded pack of profile '{profileId}' has a difficulty.json.");
            return;
        }

        if (CommandLine is { } asked)
        {
            Active = Pick(catalog, asked, $"--difficulty {asked}", "command line");
            return;
        }

        if (settings.Difficulty.TryGetValue(profileId, out string? saved) && !string.IsNullOrWhiteSpace(saved))
        {
            Active = Pick(catalog, saved, $"saved difficulty '{saved}' of profile '{profileId}'", "saved");
            return;
        }

        Active = catalog.Normal;
        Source = "default";
    }

    /// <summary>
    /// The player's choice (main menu, end-of-level screen): the next or previous level of the catalog, in the order easy,
    /// normal, hard, extreme. Saved for this profile; the command line stops applying. False when there is nothing to choose
    /// (no catalog, or a single level): nothing changes then, nothing is saved.
    /// </summary>
    public bool Cycle(int step, UserSettings settings, string profileId)
    {
        if (Catalog is not { } catalog || Active is not { } active || step == 0) return false;
        List<string> names = catalog.Names.ToList();
        if (names.Count < 2) return false;
        int current = Math.Max(0, names.IndexOf(active.Name));
        int next = ((current + Math.Sign(step)) % names.Count + names.Count) % names.Count;
        Active = catalog.Levels[names[next]];
        settings.Difficulty[profileId] = Active.Name;
        CommandLine = null;
        Warning = null;
        Source = "choice";
        return true;
    }

    /// <summary>
    /// A world of a level at the difficulty the level was started with. The play screen captures <see cref="Active"/> once,
    /// when the level starts, and passes it again on every restart: a choice made meanwhile (on the end-of-level screen)
    /// applies to the next level only. A null level (profile without catalog) gives the worlds of before ACTION-04. The world
    /// keeps the level it was created with (E1); the shared definitions get back the loader's value right after.
    /// </summary>
    public static GameWorld CreateWorld(LevelDefinition level, DefinitionSet definitions, int seed, ModifierDefinition? modifier, DifficultyLevel? difficulty)
    {
        DifficultyLevel? loaded = definitions.Difficulty;
        definitions.Difficulty = difficulty;
        try
        {
            return GameWorld.Create(level, definitions, seed, modifier);
        }
        finally
        {
            definitions.Difficulty = loaded;
        }
    }

    /// <summary>
    /// ACTION-04/E3a (R1, § 3.5): what the level of a world changes, for the log: one line per kind of enemy present, each
    /// value as defined → as used, and what was asked when a bound lowered it. Empty in Normal and without a difficulty.
    /// </summary>
    public static IReadOnlyList<string> Describe(GameWorld world)
    {
        var lines = new List<string>();
        foreach (IGrouping<string, Actor> kind in world.Actors.Where(a => a.Tuning is not null).GroupBy(a => a.Definition.Id).OrderBy(g => g.Key, StringComparer.Ordinal))
        {
            ActorTuning tuning = kind.First().Tuning!;
            IEnumerable<string> parts = tuning.Values.Select(v =>
                FormattableString.Invariant($"{v.Key} {v.Base:0.###} -> {v.Effective:0.###}") + (v.Capped ? FormattableString.Invariant($" (bounded, asked {v.Requested:0.###})") : ""));
            if (tuning.ContestsKnockedOut) parts = parts.Append("contests knocked out");
            lines.Add($"{kind.Key} x{kind.Count()}: {string.Join(", ", parts)}");
        }

        return lines;
    }

    /// <summary>The name shown for a level: its text in the pack's locale (difficulty.&lt;name&gt;), else its name.</summary>
    public static string Label(Localizer texts, DifficultyLevel level) =>
        texts.Has($"difficulty.{level.Name}") ? texts.Get($"difficulty.{level.Name}") : level.Name;

    /// <summary>A text of the pack's locale, with an English fallback when the pack has none (fixtures, mods).</summary>
    public static string Text(Localizer texts, string key, string fallback, params (string Name, object Value)[] arguments)
    {
        if (texts.Has(key)) return texts.Format(key, arguments);
        foreach ((string name, object value) in arguments) fallback = fallback.Replace("{" + name + "}", value.ToString(), StringComparison.Ordinal);
        return fallback;
    }

    private DifficultyLevel Pick(DifficultyCatalog catalog, string name, string what, string source)
    {
        if (catalog.Level(name.Trim().ToLowerInvariant()) is { } level)
        {
            Source = source;
            return level;
        }

        Warning = name;
        Source = "fallback";
        _warn($"The {what} is not available (available: {string.Join(", ", catalog.Names)}); playing at Normal.");
        return catalog.Normal;
    }
}
