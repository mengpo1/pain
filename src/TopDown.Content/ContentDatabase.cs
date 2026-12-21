using TopDown.Core.Definitions;

namespace TopDown.Content;

/// <summary>Everything loaded from the base pack and the enabled mods, already merged and validated.</summary>
public sealed class ContentDatabase
{
    internal ContentDatabase(
        IReadOnlyList<ContentPack> loadedPacks,
        IReadOnlyList<ContentPack> installedMods,
        DefinitionSet definitions,
        IReadOnlyDictionary<string, LevelDefinition> levels,
        IReadOnlyDictionary<string, ThemeDefinition> themes,
        AssetCatalog assets,
        IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>> locales,
        GameSettings game,
        DiagnosticList diagnostics)
    {
        LoadedPacks = loadedPacks;
        InstalledMods = installedMods;
        Definitions = definitions;
        Levels = levels;
        Themes = themes;
        Assets = assets;
        Locales = locales;
        Game = game;
        Diagnostics = diagnostics;
    }

    /// <summary>Base pack first, then enabled mods in load order (later wins).</summary>
    public IReadOnlyList<ContentPack> LoadedPacks { get; }

    /// <summary>Every mod found in the mods folder, enabled or not.</summary>
    public IReadOnlyList<ContentPack> InstalledMods { get; }

    public DefinitionSet Definitions { get; }
    public IReadOnlyDictionary<string, LevelDefinition> Levels { get; }
    public IReadOnlyDictionary<string, ThemeDefinition> Themes { get; }
    public AssetCatalog Assets { get; }
    public IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>> Locales { get; }
    public GameSettings Game { get; }
    public DiagnosticList Diagnostics { get; }

    /// <summary>
    /// Experimental framing and engagement settings (ACTION-02) with their presets; null unless a loaded pack
    /// has a <c>fairness.json</c>.
    /// </summary>
    public TopDown.Core.Fairness.FairnessCatalog? Fairness { get; init; }
    /// Experimental floor rules (ACTION-03) with their presets; null unless a loaded pack has a
    /// <c>ground.json</c>.
    /// </summary>
    public TopDown.Core.Ground.GroundCatalog? Ground { get; init; }

    /// <summary>
    /// ACTION-04/E1: the merged and validated difficulty.json of the packs; null when no pack brings one. The level in
    /// use is <see cref="DefinitionSet.Difficulty"/> (Normal in E1).
    /// </summary>
    public TopDown.Core.Difficulty.DifficultyCatalog? Difficulty { get; init; }

    /// <summary>ACTION-03/E3: the merged impacts.json of the packs (presentation only), null when no pack brings one.</summary>
    public TopDown.Core.Presentation.Impacts.ImpactCharter? Impacts { get; init; }

    /// <summary>Levels that failed validation and must not be started.</summary>
    public HashSet<string> InvalidLevels { get; } = new();

    public ThemeDefinition Theme =>
        Themes.TryGetValue(Game.Theme, out ThemeDefinition? theme) ? theme : Themes.Values.FirstOrDefault() ?? new ThemeDefinition { Id = "fallback" };

    /// <summary>Campaign levels that exist and are valid, in order.</summary>
    public IReadOnlyList<LevelDefinition> PlayableCampaign => Playable(Game.Campaign);

    /// <summary>Extra levels (test scenes…) that exist and are valid.</summary>
    public IReadOnlyList<LevelDefinition> PlayableExtraLevels => Playable(Game.ExtraLevels);

    private List<LevelDefinition> Playable(IEnumerable<string> ids) =>
        ids.Where(id => Levels.ContainsKey(id) && !InvalidLevels.Contains(id)).Select(id => Levels[id]).ToList();

    public Localizer CreateLocalizer(string? language) =>
        new(Locales, language ?? Game.DefaultLanguage, Game.FallbackLanguage);
}
