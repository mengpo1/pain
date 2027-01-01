using TopDown.Core.World;

namespace TopDown.Core.Definitions;

/// <summary>
/// ACTION-04/E3b (specification R3, § 3.11): the resistance to punches, from the optional <c>punches.json</c> of a pack.
/// Without the file (every shipped profile) none of this exists: the first punch floors, by the rule of always. With it too,
/// as long as nobody has a balance above 1.
/// </summary>
public sealed class PunchSettings
{
    /// <summary>Key of <see cref="Actors"/> for the characters not listed.</summary>
    public const string DefaultKey = "default";

    /// <summary>
    /// A standing character that takes a punch without falling staggers this long (seconds), unless <see cref="Actors"/> says
    /// otherwise (<see cref="StaggerOf"/>).
    /// </summary>
    public float Stagger { get; set; } = 0.3f;

    /// <summary>Without a punch for longer than this, the balance is whole again (seconds).</summary>
    public float Recovery { get; set; } = 1.5f;

    /// <summary>
    /// R1: the shove of a punch taken standing, as a share of the knockback of the weapon. A fall keeps the whole knockback.
    /// </summary>
    public float Recoil { get; set; } = 0.5f;

    /// <summary>E3c: the player may guard against punches with bare hands (<see cref="PlayerGuard"/>). Off by default.</summary>
    public bool Guard { get; set; }

    /// <summary>
    /// E3c-E2: how long a fresh press of the guard key parries a punch instead of blocking it (seconds). 0, the default: no parry.
    /// Only read with <see cref="Guard"/>.
    /// </summary>
    public float ParryWindow { get; set; }

    /// <summary>
    /// R1: per difficulty level, the share of its own speed the player or an enemy of the player keeps when a punch reaches it on
    /// its feet (0 = stopped dead), before the shove is added. Null or a level not listed: the speed is not touched.
    /// </summary>
    public Dictionary<string, float>? SpeedKept { get; set; }

    /// <summary>Per character definition id; "default" for the others. Missing values fall back to it, then to 1.</summary>
    public Dictionary<string, ActorPunchSettings> Actors { get; set; } = new();

    /// <summary>R2: the balance set for this character at this level (<see cref="ActorPunchSettings.BalanceAt"/>), if any.</summary>
    public float? BalanceAt(string actorId, string level)
    {
        foreach (string key in new[] { actorId, DefaultKey })
            if (Actors.GetValueOrDefault(key)?.BalanceAt is { } levels && levels.TryGetValue(level, out float balance)) return balance;
        return null;
    }

    /// <summary>
    /// R3: how long this character staggers at this level (Normal without one): its own entry first, then "default", then
    /// <see cref="Stagger"/>. In an entry, <see cref="ActorPunchSettings.StaggerAt"/> goes before its stagger.
    /// </summary>
    public float StaggerOf(string actorId, string level)
    {
        foreach (string key in new[] { actorId, DefaultKey })
        {
            if (Actors.GetValueOrDefault(key) is not { } values) continue;
            if (values.StaggerAt is { } levels && levels.TryGetValue(level, out float at)) return at;
            if (values.Stagger is { } own) return own;
        }

        return Stagger;
    }

    /// <summary>R3: <see cref="ActorPunchSettings.Respite"/> of this character: its own entry, then "default", then none (0).</summary>
    public float RespiteOf(string actorId) =>
        Actors.GetValueOrDefault(actorId)?.Respite ?? Actors.GetValueOrDefault(DefaultKey)?.Respite ?? 0f;

    /// <summary>The individual values of one character, before its style and the difficulty.</summary>
    public StrikeValues ValuesOf(string actorId)
    {
        Actors.TryGetValue(actorId, out ActorPunchSettings? own);
        Actors.TryGetValue(DefaultKey, out ActorPunchSettings? shared);
        return new StrikeValues(own?.Impact ?? shared?.Impact ?? 1f, own?.Balance ?? shared?.Balance ?? 1f, 1f);
    }
}

public sealed class ActorPunchSettings
{
    /// <summary>What one of its punches takes from the balance of its target.</summary>
    public float? Impact { get; set; }

    /// <summary>What it takes to floor it. Up to 1: any punch does.</summary>
    public float? Balance { get; set; }

    /// <summary>
    /// R2: its balance at some difficulty levels, when it is an enemy of the player: this value takes the place of
    /// <see cref="Balance"/> × the coefficient of the level. Its style still multiplies it.
    /// </summary>
    public Dictionary<string, float>? BalanceAt { get; set; }

    /// <summary>R3: how long it staggers under a punch it takes standing, in seconds.</summary>
    public float? Stagger { get; set; }

    /// <summary>R3: the same at some difficulty levels, in place of <see cref="Stagger"/>. The player's too: a duration, not a coefficient.</summary>
    public Dictionary<string, float>? StaggerAt { get; set; }

    /// <summary>
    /// R3: whoever punches this character without flooring it does not strike again before this long (seconds), so that it has the
    /// time to answer. The pace of the weapon stays the shortest. Nobody else is held back. Under "default" it would hold the player's
    /// own punches back too; it delays blows and shots, not an execution.
    /// </summary>
    public float? Respite { get; set; }
}
