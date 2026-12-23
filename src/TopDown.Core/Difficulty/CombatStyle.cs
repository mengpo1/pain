namespace TopDown.Core.Difficulty;

/// <summary>
/// ACTION-04/E3a (specification R3, § 3.12): the second layer of D9, between the individual values and the difficulty.
/// Only the place where ACTION-05 (#37) will plug its styles: nothing loads one, no pack, profile or menu can give one,
/// and without one no value is touched. The same coefficients, read by the same rules, for the player and for the others:
/// no rule ever asks which style a character has.
/// </summary>
public sealed class CombatStyle
{
    /// <summary>Weight of the presses, everywhere the strength counts (struggle both ways, knock-out condition).</summary>
    public const string Strength = "strength";
    public const string Resistance = "resistance";
    public const string Endurance = "endurance";

    /// <summary>Weight of the presses when finishing somebody off, on top of the strength.</summary>
    public const string Attack = "struggle.attack";

    /// <summary>Weight of the presses when breaking free, on top of the strength.</summary>
    public const string Escape = "struggle.escape";

    /// <summary>E3b: what its punches take from the balance of others. Never its damage, nor its strength in a struggle.</summary>
    public const string Impact = "combat.impact";

    /// <summary>E3b: what it takes from punches before falling.</summary>
    public const string Balance = "combat.balance";

    /// <summary>E3b: how long its punches make others stagger.</summary>
    public const string Stagger = "combat.stagger";

    public static readonly IReadOnlyList<string> Keys = Array.AsReadOnly([Strength, Resistance, Endurance, Attack, Escape, Impact, Balance, Stagger]);

    private readonly Dictionary<string, float> _coefficients;

    public CombatStyle(string name, IReadOnlyDictionary<string, float> coefficients)
    {
        foreach ((string key, float value) in coefficients)
        {
            if (!Keys.Contains(key)) throw new ArgumentException($"'{key}' is not a style coefficient.", nameof(coefficients));
            if (!float.IsFinite(value) || value <= 0f) throw new ArgumentOutOfRangeException(nameof(coefficients), $"'{key}' = {value} must be a finite number above 0.");
        }

        Name = name;
        _coefficients = new Dictionary<string, float>(coefficients, StringComparer.Ordinal);
    }

    public string Name { get; }

    /// <summary>The coefficient of one key, 1 when the style does not list it.</summary>
    public float Coefficient(string key) => _coefficients.TryGetValue(key, out float value) ? value : 1f;

    public bool IsNeutral => _coefficients.Values.All(value => value == 1f);
}
