using System.Collections.Frozen;
using TopDown.Core.World;

namespace TopDown.Core.Difficulty;

/// <summary>
/// ACTION-04/E1 (mengpo1/pain#54): one validated difficulty level of <c>difficulty.json</c>. It only holds coefficients
/// on the values of the characters hostile to the player, by parameter key (<see cref="DifficultyKeys"/>), and the rule
/// switches the model already knows. Built by the content loader, which refuses any value that is not finite, out of its
/// bounds, frozen or unknown (docs/review/action-04-e1). Never changes a shared definition: the world resolves effective
/// values per character from it (<see cref="DifficultyResolver"/>).
/// </summary>
public sealed class DifficultyLevel
{
    public DifficultyLevel(string name, IReadOnlyDictionary<string, float> enemies, bool duoEscapable = true, bool contestKnockedOut = false)
    {
        if (!DifficultyKeys.Levels.Contains(name)) throw new ArgumentException($"Unknown difficulty level '{name}'.", nameof(name));
        foreach ((string key, float coefficient) in enemies)
        {
            if (DifficultyKeys.Range(key) is not { } range) throw new ArgumentException($"'{key}' is not a difficulty coefficient.", nameof(enemies));
            if (!float.IsFinite(coefficient) || coefficient < range.Min || coefficient > range.Max)
                throw new ArgumentOutOfRangeException(nameof(enemies), $"'{key}' = {coefficient} is out of [{range.Min}, {range.Max}].");
            if (coefficient != 1f && !DifficultyKeys.MayChange(name, key))
                throw new ArgumentException($"'{key}' only exists in Extreme (E3-6), not in '{name}'.", nameof(enemies));
        }

        // E4 only (D4, O2): the strict duo cannot be switched on before its own lot.
        if (!duoEscapable) throw new ArgumentException("The strict duo (duo.escapable false) is not available before ACTION-04/E4.", nameof(duoEscapable));
        // E3-3: Easy and Normal keep the received behaviour, a knocked-out enemy never contests there.
        if (contestKnockedOut && !DifficultyKeys.MayContestKnockedOut(name))
            throw new ArgumentException($"A knocked-out enemy never contests its execution in '{name}' (E3-3).", nameof(contestKnockedOut));
        Name = name;
        Enemies = new System.Collections.ObjectModel.ReadOnlyDictionary<string, float>(new Dictionary<string, float>(enemies, StringComparer.Ordinal));
        DuoEscapable = duoEscapable;
        ContestKnockedOut = contestKnockedOut;
        if (name == DifficultyKeys.Normal && !IsNeutral) throw new ArgumentException("Normal is the identity: every coefficient must be exactly 1.", nameof(enemies));
    }

    /// <summary>"easy", "normal", "hard" or "extreme" (D2).</summary>
    public string Name { get; }

    /// <summary>
    /// Coefficients on the values of the characters hostile to the player, as the file asked for them (1 included:
    /// a coefficient of exactly 1 is kept for the record but never applied, see <see cref="Coefficient"/>).
    /// </summary>
    public IReadOnlyDictionary<string, float> Enemies { get; }

    /// <summary>The duo can be escaped by pressing (every level until E4).</summary>
    public bool DuoEscapable { get; }

    /// <summary>
    /// ACTION-04/E3a (E3-3): an enemy contests an execution even knocked out. It stays knocked out: only Hard and Extreme
    /// may set it, and it is carried by each hostile character (<see cref="ActorTuning.ContestsKnockedOut"/>).
    /// </summary>
    public bool ContestKnockedOut { get; }

    /// <summary>The coefficient of one key, 1 when the level does not list it.</summary>
    public float Coefficient(string key) => Enemies.TryGetValue(key, out float value) ? value : 1f;

    /// <summary>True when the level changes nothing: every coefficient exactly 1 and every rule as in Normal.</summary>
    public bool IsNeutral => DuoEscapable && !ContestKnockedOut && Enemies.Values.All(value => value == 1f);

    /// <summary>The identity: Normal without any coefficient.</summary>
    public static DifficultyLevel Neutral { get; } = new(DifficultyKeys.Normal, new Dictionary<string, float>());
}

/// <summary>The levels of the merged <c>difficulty.json</c>. Normal is always there and always neutral.</summary>
public sealed class DifficultyCatalog
{
    public DifficultyCatalog(IReadOnlyDictionary<string, DifficultyLevel> levels)
    {
        var copy = new Dictionary<string, DifficultyLevel>(StringComparer.Ordinal);
        foreach ((string key, DifficultyLevel level) in levels)
        {
            if (!DifficultyKeys.Levels.Contains(key)) throw new ArgumentException($"Unknown difficulty level '{key}'.", nameof(levels));
            if (level is null || level.Name != key) throw new ArgumentException($"The level filed under '{key}' is named '{level?.Name}'.", nameof(levels));
            copy[key] = level;
        }

        if (!copy.TryGetValue(DifficultyKeys.Normal, out DifficultyLevel? normal)) copy[DifficultyKeys.Normal] = normal = DifficultyLevel.Neutral;
        if (!normal.IsNeutral) throw new ArgumentException("Normal must be neutral.", nameof(levels));
        Levels = new System.Collections.ObjectModel.ReadOnlyDictionary<string, DifficultyLevel>(copy);
        Normal = normal;
    }

    /// <summary>By name, Normal included.</summary>
    public IReadOnlyDictionary<string, DifficultyLevel> Levels { get; }

    public DifficultyLevel Normal { get; }

    /// <summary>A level by name; null when the merged file has none of that name (the caller falls back to Normal).</summary>
    public DifficultyLevel? Level(string name) => Levels.TryGetValue(name, out DifficultyLevel? level) ? level : null;

    /// <summary>The level names in the order of <see cref="DifficultyKeys.Levels"/>.</summary>
    public IEnumerable<string> Names => DifficultyKeys.Levels.Where(Levels.ContainsKey);
}

/// <summary>Allowed range of one coefficient (bounds included).</summary>
public readonly record struct CoefficientRange(float Min, float Max);

/// <summary>
/// The vocabulary of <c>difficulty.json</c> (proposal R1 of #53, § 3.4 and 3.5). One table, read by the validator and by
/// the resolver, so that a key cannot be valid in one and unknown in the other.
/// </summary>
public static class DifficultyKeys
{
    public const string Easy = "easy";
    public const string Normal = "normal";
    public const string Hard = "hard";
    public const string Extreme = "extreme";

    /// <summary>The four levels of D2, from the easiest. Any other name is refused.</summary>
    public static readonly IReadOnlyList<string> Levels = Array.AsReadOnly([Easy, Normal, Hard, Extreme]);

    // Perception and alert (enemies/*.json, "ai").
    public const string VisionRange = "ai.visionRange";
    public const string VisionAngle = "ai.visionAngleDegrees";
    public const string Hearing = "ai.hearingMultiplier";
    public const string AlertAllies = "ai.alertAlliesRadius";
    public const string CloseDetection = "ai.closeDetectionRadius";
    public const string LoseTarget = "ai.loseTargetTime";
    public const string Search = "ai.searchDuration";

    // Floor, per character (ground.json, "actors").
    public const string PressRate = "ground.pressRate";
    public const string Strength = "ground.strength";
    public const string Resistance = "ground.resistance";
    public const string Endurance = "ground.endurance";

    /// <summary>
    /// Punches (E3b, E3-6, punches.json): how much the enemies take before a punch floors them (<see cref="StrikeValues.Balance"/>).
    /// Extreme only (<see cref="MayChange"/>): everywhere else the first punch floors, by the code of always.
    /// </summary>
    public const string Balance = "combat.balance";

    /// <summary>
    /// Admitted coefficient of each configurable key (R1, § 3.5). Vision never above 1 (A5: D reads it). The four levers
    /// held at ×1 for the first experiment (R1-4) are known keys whose only admitted value is 1: they become adjustable by
    /// widening their range here, after an arbitration, and by nothing else.
    /// </summary>
    public static readonly IReadOnlyDictionary<string, CoefficientRange> Ranges = new Dictionary<string, CoefficientRange>(StringComparer.Ordinal)
    {
        [PressRate] = new(0.5f, 2f),
        [Strength] = new(0.5f, 2f),
        [Resistance] = new(0.5f, 2f),
        [AlertAllies] = new(0f, 2f),
        [Hearing] = new(0.5f, 2f),
        [VisionRange] = new(0.5f, 1f),
        [VisionAngle] = new(0.5f, 1.5f),
        [Endurance] = new(1f, 1f),
        [LoseTarget] = new(1f, 1f),
        [Search] = new(1f, 1f),
        [CloseDetection] = new(1f, 1f),
        [Balance] = new(1f, 10f),
    }.ToFrozenDictionary(StringComparer.Ordinal);

    /// <summary>
    /// Frozen for the whole first version (D3, A3): reaction, precision and aim speed of the enemies, reaction on the
    /// floor. Not configurable at all: listing one, even at 1, is an error (×1 in the matrix means "no change").
    /// </summary>
    public static readonly IReadOnlySet<string> Frozen = new HashSet<string>(StringComparer.Ordinal)
    {
        "ai.reactionTime", "ai.aimErrorDegrees", "ai.turnSpeedDegrees", "ground.reaction",
    }.ToFrozenSet(StringComparer.Ordinal);

    /// <summary>Rule switch: the strict duo of Extreme (E4). Refused switched on until then.</summary>
    public const string DuoEscapable = "duo.escapable";

    /// <summary>Rule switch of E3a (E3-3): a knocked-out enemy contests its execution. Hard and Extreme only.</summary>
    public const string ContestKnockedOut = "execution.contestKnockedOut";

    /// <summary>The levels that may switch <see cref="ContestKnockedOut"/> on.</summary>
    public static bool MayContestKnockedOut(string level) => level is Hard or Extreme;

    /// <summary>The level may give this key another coefficient than 1.</summary>
    public static bool MayChange(string level, string key) => key != Balance || level == Extreme;

    public static CoefficientRange? Range(string key) => Ranges.TryGetValue(key, out CoefficientRange range) ? range : null;
}
