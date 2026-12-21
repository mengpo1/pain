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
    internal ActorTuning(IReadOnlyList<TunedValue> values, ActorGroundValues? ground)
    {
        Values = Array.AsReadOnly(values.ToArray());
        Ground = ground;
        foreach (TunedValue value in values) _effective[value.Key] = value.Effective;
    }

    private readonly Dictionary<string, float> _effective = new(StringComparer.Ordinal);

    /// <summary>Every parameter the level touches for this character (base, requested, effective), in key order.</summary>
    public IReadOnlyList<TunedValue> Values { get; }

    /// <summary>Floor values with the coefficients applied; null when the world has no floor rules.</summary>
    public ActorGroundValues? Ground { get; }

    /// <summary>The effective value of a key, or <paramref name="fallback"/> when the level does not change it.</summary>
    public float Get(string key, float fallback) => _effective.TryGetValue(key, out float value) ? value : fallback;
}

/// <summary>
/// ACTION-04/E1: resolves the values of a character for the difficulty level of its world, once, when it appears.
/// Order of the layers (D9): individual value (its definition, the floor entry of its id or "default") → combat style
/// (ACTION-05, none yet: neutral) → difficulty → player advantages (D6: none, and never on an enemy). For the vision,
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

    /// <summary>The tuning of <paramref name="actor"/>, or null when the level changes nothing for it.</summary>
    public static ActorTuning? Resolve(DifficultyLevel? level, Actor actor, Actor? player, ModifierDefinition modifier, GroundSettings? ground)
    {
        if (level is null || level.IsNeutral || !Concerns(actor, player)) return null;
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
            ActorGroundValues own = ground.ValuesOf(actor.Definition.Id);
            float maxRate = ground.Presses.MaxPerSecond > 0f ? ground.Presses.MaxPerSecond : float.PositiveInfinity;
            ActorGroundValues tuned = own with
            {
                Strength = Add(values, level, DifficultyKeys.Strength, own.Strength, 1f, float.PositiveInfinity),
                Resistance = Add(values, level, DifficultyKeys.Resistance, own.Resistance, 1f, float.PositiveInfinity),
                Endurance = Add(values, level, DifficultyKeys.Endurance, own.Endurance, 1f, float.PositiveInfinity),
                PressRate = Add(values, level, DifficultyKeys.PressRate, own.PressRate, 1f, maxRate),
                // Reaction: frozen (A3), copied as it is.
            };
            if (values.Count > before) floor = tuned;
        }

        return values.Count == 0 ? null : new ActorTuning(values, floor);
    }

    /// <summary>
    /// Adds one resolved value when a layer changes it, and returns the value to use (<paramref name="individual"/>
    /// itself, untouched, when no layer does). <paramref name="after"/>: the factor the engine already applies after the
    /// layers (the modifier's, for the vision; 1 elsewhere). <paramref name="cap"/>: bound of the effective value, only
    /// ever applied to a value a coefficient changed. A zero stays zero (an AI that never presses keeps never pressing).
    /// </summary>
    private static float Add(List<TunedValue> values, DifficultyLevel level, string key, float individual, float after, float cap)
    {
        float style = StyleCoefficient(key);
        float difficulty = level.Coefficient(key);
        if (style == 1f && difficulty == 1f) return individual;
        float requested = individual;
        if (style != 1f) requested *= style;
        if (difficulty != 1f) requested *= difficulty;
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

    /// <summary>D9, second layer: the combat style of ACTION-05 (#37), not built. Neutral for every key until it is.</summary>
    private static float StyleCoefficient(string key) => 1f;
}
