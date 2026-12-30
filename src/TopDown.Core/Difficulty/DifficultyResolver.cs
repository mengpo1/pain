using TopDown.Core.Definitions;
using TopDown.Core.Ground;
using TopDown.Core.World;

namespace TopDown.Core.Difficulty;

/// <summary>One resolved value: as defined, as asked after the layers, as used after its bound.</summary>
public readonly record struct TunedValue(string Key, float Base, float Requested, float Effective)
{
    /// <summary>The bound lowered the requested value.</summary>
    public bool Capped => Effective != Requested;
}

/// <summary>
/// ACTION-04/E1: the effective values of ONE character that a difficulty level changes. Only exists for a character
/// hostile to the player in a world whose level has at least one coefficient other than 1 for it: everywhere else the
/// engine reads its definitions exactly as before (null tuning). Read by <see cref="Ai.EnemyBrain"/>, the noise delivery
/// and the floor rules.
/// </summary>
public sealed class ActorTuning
{
    internal ActorTuning(IReadOnlyList<TunedValue> values, ActorGroundValues? ground, bool contestsKnockedOut)
    {
        ContestsKnockedOut = contestsKnockedOut;
        Values = Array.AsReadOnly(values.ToArray());
        Ground = ground;
        foreach (TunedValue value in values) _effective[value.Key] = value.Effective;
    }

    private readonly Dictionary<string, float> _effective = new(StringComparer.Ordinal);

    /// <summary>Every parameter the level touches for this character (base, requested, effective), in key order.</summary>
    public IReadOnlyList<TunedValue> Values { get; }

    /// <summary>
    /// Floor values with the coefficients applied, for the STRUGGLE only (E3-1, E3-2: getting up and the knock-out
    /// condition read <see cref="GroundSystem.OwnValuesOf"/>); null when the level changes none of them.
    /// </summary>
    public ActorGroundValues? Ground { get; }

    /// <summary>E3-3: this character contests its execution even knocked out (read by <see cref="GroundSystem"/>).</summary>
    public bool ContestsKnockedOut { get; }

    /// <summary>The effective value of a key, or <paramref name="fallback"/> when the level does not change it.</summary>
    public float Get(string key, float fallback) => _effective.TryGetValue(key, out float value) ? value : fallback;
}

/// <summary>
/// ACTION-04/E1: resolves the values of a character for the difficulty level of its world, once, when it appears.
/// Order of the layers (D9): individual value (its definition, the floor entry of its id or "default") → combat style
/// (<see cref="CombatStyle"/>, ACTION-05, none yet: neutral) → difficulty → player advantages (D6: none, and never on an enemy). For the vision,
/// the modifier's factor comes last, as it does today (D8: cumulative). A coefficient of exactly 1 is NEVER applied (no
/// multiplication, no bound): a neutral level leaves every value bit for bit as defined. Draws no random number.
/// </summary>
public static class DifficultyResolver
{
    /// <summary>
    /// The coefficients of <paramref name="level"/> concern this character: it is not the player and it is hostile to
    /// the player (by faction, which only its definition carries). Allies and neutral characters keep their values.
    /// </summary>
    public static bool Concerns(Actor actor, Actor? player) =>
        !actor.IsPlayer && player is not null && actor != player && actor.IsHostileTo(player);

    /// <summary>
    /// The floor values of a character with its style, before any difficulty: individual × style. Null without a style
    /// that changes something (the settings are then read as they are). Any character, the player included.
    /// </summary>
    public static ActorGroundValues? Styled(CombatStyle? style, Actor actor, GroundSettings? ground)
    {
        if (style is null || style.IsNeutral || ground is null) return null;
        ActorGroundValues own = ground.ValuesOf(actor.Definition.Id);
        float strength = Times(own.Strength, style.Coefficient(CombatStyle.Strength));
        return own with
        {
            Strength = strength,
            Resistance = Times(own.Resistance, style.Coefficient(CombatStyle.Resistance)),
            Endurance = Times(own.Endurance, style.Coefficient(CombatStyle.Endurance)),
            Attack = Times(strength, style.Coefficient(CombatStyle.Attack)),
            Escape = Times(strength, style.Coefficient(CombatStyle.Escape)),
        };
    }

    /// <summary>
    /// ACTION-04/E3b: the punch values of a character with its style, before any difficulty: individual × style. Any
    /// character, the player included.
    /// </summary>
    public static StrikeValues Styled(CombatStyle style, StrikeValues own) => new(
        Times(own.Impact, style.Coefficient(CombatStyle.Impact)),
        Times(own.Balance, style.Coefficient(CombatStyle.Balance)),
        Times(own.Stagger, style.Coefficient(CombatStyle.Stagger)));

    /// <summary>A coefficient of exactly 1 is never applied.</summary>
    private static float Times(float value, float coefficient) => coefficient == 1f ? value : value * coefficient;

    /// <summary>
    /// The tuning of <paramref name="actor"/>, or null when the level changes nothing for it. <paramref name="styled"/>: its
    /// floor values with its style (<see cref="Styled(CombatStyle, Actor, GroundSettings)"/>), the ones the difficulty multiplies.
    /// <paramref name="strike"/>: its punch values, style included. <paramref name="balanceAt"/>: the balance its definition sets
    /// for this level, style included, in place of the coefficient (<see cref="PunchSettings.BalanceAt"/>).
    /// </summary>
    public static ActorTuning? Resolve(DifficultyLevel? level, Actor actor, Actor? player, ModifierDefinition modifier, GroundSettings? ground,
        ActorGroundValues? styled = null, StrikeValues? strike = null, float? balanceAt = null)
    {
        if (level is null || (level.IsNeutral && balanceAt is null) || !Concerns(actor, player)) return null;
        AiDefinition ai = actor.Definition.Ai;
        var values = new List<TunedValue>();

        // Perception and alert. The vision keeps today's product with the modifier, the difficulty inserted before it.
        Add(values, level, DifficultyKeys.VisionRange, ai.VisionRange, modifier.EnemyVision, float.PositiveInfinity);
        Add(values, level, DifficultyKeys.VisionAngle, ai.VisionAngleDegrees, 1f, 360f);
        Add(values, level, DifficultyKeys.Hearing, ai.HearingMultiplier, 1f, float.PositiveInfinity);
        Add(values, level, DifficultyKeys.AlertAllies, ai.AlertAlliesRadius, 1f, float.PositiveInfinity);
        Add(values, level, DifficultyKeys.CloseDetection, ai.CloseDetectionRadius, 1f, float.PositiveInfinity);
        Add(values, level, DifficultyKeys.LoseTarget, ai.LoseTargetTime, 1f, float.PositiveInfinity);
        Add(values, level, DifficultyKeys.Search, ai.SearchDuration, 1f, float.PositiveInfinity);

        // Floor, from the values of its own id completed by "default" (the entry is read, never written).
        ActorGroundValues? floor = null;
        if (ground is not null)
        {
            int before = values.Count;
            ActorGroundValues own = styled ?? ground.ValuesOf(actor.Definition.Id);
            float maxRate = ground.Presses.MaxPerSecond > 0f ? ground.Presses.MaxPerSecond : float.PositiveInfinity;
            float strength = level.Coefficient(DifficultyKeys.Strength);
            ActorGroundValues tuned = own with
            {
                Strength = Add(values, level, DifficultyKeys.Strength, own.Strength, 1f, float.PositiveInfinity),
                Resistance = Add(values, level, DifficultyKeys.Resistance, own.Resistance, 1f, float.PositiveInfinity),
                Endurance = Add(values, level, DifficultyKeys.Endurance, own.Endurance, 1f, float.PositiveInfinity),
                PressRate = Add(values, level, DifficultyKeys.PressRate, own.PressRate, 1f, maxRate),
                // The difficulty has one strength for both roles; only a style tells them apart.
                Attack = Times(own.Attack, strength),
                Escape = Times(own.Escape, strength),
                // Reaction: frozen (A3), copied as it is.
            };
            if (values.Count > before) floor = tuned;
        }

        // Punches: the balance only (the impact has no coefficient: the punches of the enemies are the same at every level),
        // and never of a character that no blow floors anyway.
        if (strike is { } punches && !actor.Definition.KnockdownImmune)
        {
            if (balanceAt is not { } own) Add(values, level, DifficultyKeys.Balance, punches.Balance, 1f, float.PositiveInfinity);
            else if (own != punches.Balance) values.Add(new TunedValue(DifficultyKeys.Balance, punches.Balance, own, own));
        }

        // The floor rules alone read the switch: without them the character stays untuned.
        bool contests = level.ContestKnockedOut && ground is not null;
        return values.Count == 0 && !contests ? null : new ActorTuning(values, floor, contests);
    }

    /// <summary>
    /// Adds one resolved value when the level changes it, and returns the value to use (<paramref name="individual"/>
    /// itself, style included, untouched when it does not). <paramref name="after"/>: the factor the engine already applies after the
    /// layers (the modifier's, for the vision; 1 elsewhere). <paramref name="cap"/>: bound of the effective value, only
    /// ever applied to a value a coefficient changed. A zero stays zero (an AI that never presses keeps never pressing).
    /// </summary>
    private static float Add(List<TunedValue> values, DifficultyLevel level, string key, float individual, float after, float cap)
    {
        float difficulty = level.Coefficient(key);
        if (difficulty == 1f) return individual;
        float requested = individual * difficulty;
        float today = individual;
        if (after != 1f)
        {
            requested *= after;
            today *= after;
        }

        float effective = MathF.Min(requested, cap);
        values.Add(new TunedValue(key, today, requested, effective));
        return effective;
    }
}
