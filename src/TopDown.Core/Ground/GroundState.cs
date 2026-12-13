using TopDown.Core.World;

namespace TopDown.Core.Ground;

/// <summary>What a character's presses are for at the moment.</summary>
public enum GroundRole
{
    /// <summary>Standing, dead, wounded, or held without being able to resist: presses do nothing.</summary>
    None,
    /// <summary>On the floor, nobody holds it: presses are the effort to get up (once conscious).</summary>
    Floor,
    /// <summary>Held by an attacker and conscious: presses push the attacker back.</summary>
    Defending,
    /// <summary>Finishing off a conscious victim: presses push towards the final blow.</summary>
    Attacking,
}

public enum StruggleOutcome
{
    /// <summary>The gauge reached the attacker's end: the final blow, by the usual rules.</summary>
    AttackerWon,
    /// <summary>The gauge reached the defender's end: the attacker is pushed away.</summary>
    DefenderBrokeFree,
    /// <summary>The attacker let go on purpose.</summary>
    AttackerLetGo,
    /// <summary>Something else ended it: the attacker was hit, a third party killed one of them…</summary>
    Interrupted,
}

/// <summary>
/// The floor state of one character under the ACTION-03 rules: why it fell, whether it is knocked
/// out, how far it is into getting up, how tired it is. Created the first time the rules need it.
/// </summary>
public sealed class GroundState
{
    /// <summary>On the floor under these rules: it will not get up by itself, only by effort.</summary>
    public bool ByEffort { get; internal set; }

    /// <summary>Key of the cause settings that applied to the last fall ("door", "melee:unarmed"…).</summary>
    public string Cause { get; internal set; } = "";

    /// <summary>Seconds left knocked out; 0 = conscious.</summary>
    public float KnockedOutLeft { get; internal set; }

    /// <summary>Length of the current knock-out when it began (for display).</summary>
    public float KnockedOutTotal { get; internal set; }

    public bool Conscious => KnockedOutLeft <= 0f;

    /// <summary>Seconds spent conscious on the floor since the fall or since coming to.</summary>
    public float ConsciousFor { get; internal set; }

    /// <summary>Effort made towards getting up, in presses, and the effort needed.</summary>
    public float Effort { get; internal set; }
    public float EffortNeeded { get; internal set; }

    /// <summary>From 1 (fresh) down to 0 (exhausted).</summary>
    public float Endurance { get; internal set; } = 1f;

    /// <summary>World time of the last press that counted.</summary>
    public float LastPressTime { get; internal set; } = float.NegativeInfinity;

    /// <summary>Presses counted, and presses lost to the cadence limit or made while knocked out, since the world began.</summary>
    public int Counted { get; internal set; }
    public int Lost { get; internal set; }

    public GroundRole Role { get; internal set; }

    /// <summary>A press arrived this step (it is weighed with the others in <see cref="GroundSystem.Update"/>).</summary>
    internal bool Pending { get; set; }

    /// <summary>A press that came sooner than the cadence limit allows, waiting for its turn (at most one).</summary>
    internal bool Held { get; set; }

    /// <summary>AI: can press now, and world time of its next press.</summary>
    internal bool AiReady { get; set; }
    internal float NextAiPress { get; set; }

    /// <summary>World time before which this character may not start an execution again.</summary>
    internal float NoExecuteUntil { get; set; } = float.NegativeInfinity;
}

/// <summary>One attacker finishing off one conscious victim: a single gauge both press on.</summary>
public sealed class Struggle
{
    internal Struggle(Actor attacker, Actor defender, string position, float gauge, float time)
    {
        Attacker = attacker;
        Defender = defender;
        Position = position;
        Gauge = gauge;
        StartGauge = gauge;
        StartedAt = time;
    }

    public Actor Attacker { get; }
    public Actor Defender { get; }

    /// <summary>Name of the position settings in use ("lateral", "lateralHold", "mounted"…).</summary>
    public string Position { get; }

    /// <summary>0 = the defender breaks free, 1 = the attacker delivers the final blow.</summary>
    public float Gauge { get; internal set; }
    public float StartGauge { get; }
    public float StartedAt { get; }

    public int AttackerPresses { get; internal set; }
    public int DefenderPresses { get; internal set; }
    public float LastAttackerPress { get; internal set; } = float.NegativeInfinity;
    public float LastDefenderPress { get; internal set; } = float.NegativeInfinity;

    /// <summary>The attacking player gave no movement input at some point since the struggle began.</summary>
    internal bool MoveReleased { get; set; }
}
