using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using TopDown.Core.Difficulty;

namespace TopDown.Content;

/// <summary>
/// ACTION-04/E1 (mengpo1/pain#54): reads, merges and validates the optional <c>difficulty.json</c> of the packs.
/// <code>
/// { "levels": { "normal": {}, "hard": { "enemies": { "ground.pressRate": 1.25 }, "rules": { "execution.contestKnockedOut": true } } } }
/// </code>
/// Merge, in pack load order (later wins, like every other file): a level is merged key by key; a later pack that gives
/// another value to a key an earlier pack set wins, with a warning naming both packs (a conflict is never silent); a level
/// set to <c>null</c> is removed (warning when an earlier pack defined it); a later pack may define it again.
/// Validation, after the merge: an unknown level, an unknown key, a frozen key (D3, A3: not configurable, even at 1), a
/// value that is not a finite number in its range (<see cref="DifficultyKeys.Ranges"/>), a common rule (A2) or the strict
/// duo switched on before E4 is an error, and that entry is dropped: the level is built without it. Normal is the
/// identity: any coefficient other than 1 or any rule switched on in it is an error and dropped, removing it is an error and ignored, so that no
/// merge can make it non-neutral. Without any <c>difficulty.json</c>, nothing of this runs.
/// </summary>
internal sealed class DifficultyLoader
{
    public const string File = "difficulty.json";

    private const string LevelsKey = "levels";
    private const string EnemiesKey = "enemies";
    private const string RulesKey = "rules";

    /// <summary>Prefixes of the common floor rules (A2: the same for both sides, unchanged by difficulty).</summary>
    private static readonly string[] CommonRules = ["getUp.", "fatigue.", "struggle.", "positions.", "presses.", "duo."];

    private sealed record Entry(JsonNode? Value, string Pack);

    private sealed class LevelEntries
    {
        public required string Pack { get; init; }
        public Dictionary<string, Entry> Enemies { get; } = new(StringComparer.Ordinal);
        public Dictionary<string, Entry> Rules { get; } = new(StringComparer.Ordinal);
    }

    /// <summary>Merged levels: null value = removed by the last pack that named it.</summary>
    private readonly Dictionary<string, LevelEntries?> _levels = new(StringComparer.Ordinal);
    private readonly Dictionary<string, string> _removedBy = new(StringComparer.Ordinal);
    private readonly DiagnosticList _diagnostics;

    public DifficultyLoader(DiagnosticList diagnostics) => _diagnostics = diagnostics;

    /// <summary>At least one pack brought the file (even an empty or invalid one).</summary>
    public bool Present { get; private set; }

    /// <summary>Adds the file of one pack, if it has one.</summary>
    public void Add(ContentPack pack)
    {
        string path = Path.Combine(pack.RootDirectory, File);
        if (ContentLoader.ReadJson(path, _diagnostics, optional: true) is not { } root)
        {
            if (System.IO.File.Exists(path)) Present = true;
            return;
        }

        Present = true;
        string packId = pack.Manifest.Id;
        string source = $"{packId}/{File}";
        if (root is not JsonObject file)
        {
            _diagnostics.Error(source, "The file must be a JSON object.");
            return;
        }

        foreach ((string key, JsonNode? _) in file)
            if (key != LevelsKey) _diagnostics.Error(source, $"Unknown property '{key}' ignored (only '{LevelsKey}').");
        if (file[LevelsKey] is null) return;
        if (file[LevelsKey] is not JsonObject levels)
        {
            _diagnostics.Error(source, $"'{LevelsKey}' must be an object.");
            return;
        }

        foreach ((string name, JsonNode? node) in levels) AddLevel(source, packId, name, node);
    }

    private void AddLevel(string source, string packId, string name, JsonNode? node)
    {
        _levels.TryGetValue(name, out LevelEntries? existing);
        if (node is null)
        {
            if (!DifficultyKeys.Levels.Contains(name))
            {
                _diagnostics.Error(source, $"Unknown difficulty level '{name}' ignored (known: {string.Join(", ", DifficultyKeys.Levels)}).");
                return;
            }

            if (name == DifficultyKeys.Normal)
            {
                _diagnostics.Error(source, "Normal cannot be removed (it is the identity); 'normal': null ignored.");
                return;
            }

            if (existing is not null) _diagnostics.Warning(source, $"Pack '{packId}' removes the level '{name}' defined by '{existing.Pack}'.");
            _levels[name] = null;
            _removedBy[name] = packId;
            return;
        }

        if (node is not JsonObject level)
        {
            _diagnostics.Error(source, $"Level '{name}' must be an object or null.");
            return;
        }

        if (existing is null)
        {
            if (_levels.ContainsKey(name)) _diagnostics.Info(source, $"Pack '{packId}' defines again the level '{name}' removed by '{_removedBy[name]}'.");
            _levels[name] = existing = new LevelEntries { Pack = packId };
        }

        foreach ((string section, JsonNode? content) in level)
        {
            Dictionary<string, Entry>? target = section switch
            {
                EnemiesKey => existing.Enemies,
                RulesKey => existing.Rules,
                _ => null,
            };
            if (target is null)
            {
                _diagnostics.Error(source, $"Level '{name}': unknown section '{section}' ignored (only '{EnemiesKey}' and '{RulesKey}').");
                continue;
            }

            if (content is not JsonObject values)
            {
                _diagnostics.Error(source, $"Level '{name}': '{section}' must be an object.");
                continue;
            }

            foreach ((string key, JsonNode? value) in values)
            {
                if (target.TryGetValue(key, out Entry? previous) && !JsonNode.DeepEquals(previous.Value, value))
                    _diagnostics.Warning(source,
                        $"Conflict on '{name}.{section}.{key}': pack '{packId}' replaces {Show(previous.Value)} of '{previous.Pack}' with {Show(value)} (the later pack wins).");
                target[key] = new Entry(value?.DeepClone(), packId);
            }
        }
    }

    /// <summary>The validated catalog, or null when no pack brought the file.</summary>
    public DifficultyCatalog? Build()
    {
        if (!Present) return null;
        var levels = new Dictionary<string, DifficultyLevel>(StringComparer.Ordinal);
        foreach ((string name, LevelEntries? entries) in _levels)
        {
            if (entries is null) continue;
            string source = $"{entries.Pack}/{File}";
            if (!DifficultyKeys.Levels.Contains(name))
            {
                _diagnostics.Error(source, $"Unknown difficulty level '{name}' ignored (known: {string.Join(", ", DifficultyKeys.Levels)}).");
                continue;
            }

            var coefficients = new Dictionary<string, float>(StringComparer.Ordinal);
            foreach ((string key, Entry entry) in entries.Enemies)
                if (Coefficient(name, key, entry) is { } coefficient) coefficients[key] = coefficient;

            bool escapable = true, contests = false;
            foreach ((string key, Entry entry) in entries.Rules)
            {
                string at = $"{entry.Pack}/{File}";
                if (key == DifficultyKeys.DuoEscapable)
                {
                    if (entry.Value is not JsonValue flag || !flag.TryGetValue(out bool value))
                        _diagnostics.Error(at, $"Level '{name}': '{key}' must be true or false.");
                    else if (!value)
                        _diagnostics.Error(at, $"Level '{name}': the strict duo ('{key}': false) belongs to ACTION-04/E4 and is not available yet; ignored.");
                    continue;
                }

                if (key == DifficultyKeys.ContestKnockedOut)
                {
                    if (entry.Value is not JsonValue flag || !flag.TryGetValue(out bool value))
                        _diagnostics.Error(at, $"Level '{name}': '{key}' must be true or false.");
                    else if (value && !DifficultyKeys.MayContestKnockedOut(name))
                        _diagnostics.Error(at, $"Level '{name}': '{key}' is refused, a knocked-out enemy only contests its execution in Hard and Extreme (E3-3); ignored.");
                    else
                        contests = value;
                    continue;
                }

                _diagnostics.Error(at, CommonRules.Any(prefix => key.StartsWith(prefix, StringComparison.Ordinal))
                    ? $"Level '{name}': '{key}' is a common floor rule, the same for every level (A2); ignored."
                    : $"Level '{name}': unknown rule '{key}' ignored (known: {DifficultyKeys.DuoEscapable}, {DifficultyKeys.ContestKnockedOut}).");
            }

            levels[name] = new DifficultyLevel(name, coefficients, escapable, contests);
        }

        CheckOrder(levels);

        return new DifficultyCatalog(levels);
    }

    /// <summary>
    /// T3a (ACTION-04/E3a): each coefficient grows, or stays, from Easy to Extreme (each of them makes the enemies more
    /// dangerous as it grows). A pack may do otherwise on purpose: a warning, nothing is dropped. A level that the
    /// catalog does not have is skipped; Normal is always there, at 1.
    /// </summary>
    private void CheckOrder(Dictionary<string, DifficultyLevel> levels)
    {
        foreach (string key in DifficultyKeys.Ranges.Keys.Order(StringComparer.Ordinal))
        {
            (string Name, float Value)? previous = null;
            foreach (string name in DifficultyKeys.Levels)
            {
                if (!levels.TryGetValue(name, out DifficultyLevel? level) && name != DifficultyKeys.Normal) continue;
                float value = level?.Coefficient(key) ?? 1f;
                if (previous is { } easier && value < easier.Value)
                    _diagnostics.Warning(_levels.GetValueOrDefault(name)?.Pack is { } pack ? $"{pack}/{File}" : File,
                        $"'{key}' goes down from '{easier.Name}' ({easier.Value.ToString(CultureInfo.InvariantCulture)}) to '{name}' ({value.ToString(CultureInfo.InvariantCulture)}): the harder level is easier on this point.");
                previous = (name, value);
            }
        }
    }

    /// <summary>The coefficient of one entry, or null (with an error) when it must be dropped.</summary>
    private float? Coefficient(string level, string key, Entry entry)
    {
        string source = $"{entry.Pack}/{File}";
        if (DifficultyKeys.Frozen.Contains(key))
        {
            _diagnostics.Error(source, $"Level '{level}': '{key}' is frozen (D3, A3) and not configurable; ×1 means no change, remove the key.");
            return null;
        }

        if (DifficultyKeys.Range(key) is not { } range)
        {
            _diagnostics.Error(source, $"Level '{level}': unknown coefficient '{key}' ignored (known: {string.Join(", ", DifficultyKeys.Ranges.Keys)}).");
            return null;
        }

        if (entry.Value is not JsonValue number || number.GetValueKind() != JsonValueKind.Number || !number.TryGetValue(out double asDouble))
        {
            _diagnostics.Error(source, $"Level '{level}': '{key}' must be a number.");
            return null;
        }

        // The range is checked on the number as written, before it becomes a float (2.00000001 is out of [0.5, 2]).
        float value = (float)asDouble;
        if (!double.IsFinite(asDouble) || !float.IsFinite(value) || asDouble < range.Min || asDouble > range.Max)
        {
            _diagnostics.Error(source, $"Level '{level}': '{key}' = {asDouble.ToString(CultureInfo.InvariantCulture)} is outside [{range.Min.ToString(CultureInfo.InvariantCulture)}, {range.Max.ToString(CultureInfo.InvariantCulture)}]; ignored.");
            return null;
        }

        // Normal keeps its own message below.
        if (level != DifficultyKeys.Normal && asDouble != 1.0 && !DifficultyKeys.MayChange(level, key))
        {
            _diagnostics.Error(source, $"Level '{level}': '{key}' is refused, the enemies only resist punches in Extreme (E3-6); ignored.");
            return null;
        }

        // Checked on the number as written: 1.00000001 would become exactly 1 as a float.
        if (level == DifficultyKeys.Normal && asDouble != 1.0)
        {
            _diagnostics.Error(source, $"Normal is the identity: '{key}' = {asDouble.ToString(CultureInfo.InvariantCulture)} refused (only 1).");
            return null;
        }

        return value;
    }

    private static string Show(JsonNode? value) => value?.ToJsonString() ?? "null";
}
