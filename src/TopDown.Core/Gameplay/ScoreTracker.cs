using TopDown.Core.Definitions;
using TopDown.Core.World;

namespace TopDown.Core.Gameplay;

/// <summary>
/// Optional score with combos. Kills are counted even when the score is disabled.
/// A knockdown can also score (points "knockdown", none when absent): once per victim, without counting as
/// a kill nor touching the combo.
/// </summary>
public sealed class ScoreTracker
{
    /// <summary>Key of the knockdown points in <see cref="ScoreRules.Points"/>.</summary>
    public const string KnockdownKey = "knockdown";

    private readonly ScoreRules _rules;
    /// <summary>Victims whose knockdown already scored: one knockdown each, however often they fall.</summary>
    private readonly HashSet<int> _knockedDown = new();
    /// <summary>Points of the kills of the current combo, for its summary.</summary>
    private int _comboPoints;

    internal ScoreTracker(ScoreRules rules) => _rules = rules;

    public bool Enabled => _rules.Enabled;
    public int Total { get; private set; }
    public int Kills { get; private set; }
    public int Combo { get; private set; }
    public int BestCombo { get; private set; }
    public float ComboTimeLeft { get; private set; }
    public float ComboWindow => _rules.ComboWindow;
    public int LastKillPoints { get; private set; }

    internal void OnKill(HitMethod method)
    {
        Kills++;
        if (!Enabled) return;
        Combo = ComboTimeLeft > 0f ? Combo + 1 : 1;
        BestCombo = Math.Max(BestCombo, Combo);
        ComboTimeLeft = _rules.ComboWindow;
        int basePoints = _rules.Points.GetValueOrDefault(MethodKey(method), 100);
        LastKillPoints = basePoints * Combo;
        Total += LastKillPoints;
        _comboPoints = Combo == 1 ? LastKillPoints : _comboPoints + LastKillPoints;
    }

    /// <summary>
    /// A knockdown the player caused, on a living enemy: the points it earns (0 if the score is off, knockdowns
    /// score nothing, or this victim already scored one).
    /// </summary>
    internal int OnKnockdown(Actor victim)
    {
        if (!Enabled) return 0;
        int points = _rules.Points.GetValueOrDefault(KnockdownKey, 0);
        if (points <= 0 || !_knockedDown.Add(victim.Id)) return 0;
        Total += points;
        return points;
    }

    /// <summary>Counts the combo down. Returns the combo that has just ended, when it had two kills or more.</summary>
    internal ComboEnded? Update(float dt)
    {
        if (ComboTimeLeft <= 0f) return null;
        ComboTimeLeft -= dt;
        if (ComboTimeLeft > 0f) return null;
        int count = Combo;
        Combo = 0;
        return count >= 2 ? new ComboEnded(count, _comboPoints) : null;
    }

    public static string MethodKey(HitMethod method) => method switch
    {
        HitMethod.Melee => "melee",
        HitMethod.Firearm => "firearm",
        HitMethod.Thrown => "thrown",
        HitMethod.Door => "door",
        HitMethod.Execution => "execution",
        _ => "other",
    };
}
