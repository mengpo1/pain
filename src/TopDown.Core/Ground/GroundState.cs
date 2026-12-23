using TopDown.Core.World;

namespace TopDown.Core.Ground;

/// <summary>What a character's presses are for at the moment.</summary>
public enum GroundRole
{
    /// <summary>Standing, dead, wounded, or held without being able to resist: presses do nothing.</summary>
    None,
    /// <summary>On the floor, nobody holds it: presses are the effort to get up (once conscious).</summary>
    Floor,
    /// <summary>Held by an attacker and contesting (see <see cref="GroundSystem"/>): presses push the attacker back.</summary>
    Defending,
    /// <summary>Finishing off a victim that contests: presses push towards the final blow.</summary>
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
    /// <summary>ACTION-03/E2: the defender rolled the attacker over and took its place: a new struggle follows.</summary>
    DefenderReversed,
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

    /// <summary>ACTION-03/E1: last counter-attack this character underwent ("kneel", "projection", "leg", "second", "push"), and when.</summary>
    public string? Counter { get; internal set; }
    public float CounterAt { get; internal set; } = float.NegativeInfinity;
    public float CounterSeconds { get; internal set; }

    /// <summary>The counter-attack still shows (its pose and its marker).</summary>
    public bool UnderCounter(float time) => Counter is not null && time - CounterAt < CounterSeconds;

    /// <summary>ACTION-03/E2: the end of the current counter was announced (<see cref="CounterRecovered"/>).</summary>
    internal bool CounterEndSent { get; set; }

    /// <summary>
    /// ACTION-03/E2, "explicit" reversal: this defender asks to roll its attacker over if it wins (the player's toggle,
    /// the AI's draw when the struggle begins). Cleared when the struggle ends.
    /// </summary>
    public bool ReversalIntent { get; internal set; }

    /// <summary>ACTION-03/E2: the last character this one reversed or was reversed by, when, and the length of the chain.</summary>
    public Actor? ReversalPartner { get; internal set; }
    public float LastReversalAt { get; internal set; } = float.NegativeInfinity;
    public int ReversalChain { get; internal set; }

    /// <summary>ACTION-03/E2: this character's execution comes from a reversal; its struggle starts at the reversal's gauge.</summary>
    internal bool FromReversal { get; set; }

    /// <summary>ACTION-03/E2: world time before which the let-go input of this attacker is ignored (just reversed).</summary>
    internal float LetGoGuardUntil { get; set; } = float.NegativeInfinity;
}

/// <summary>ACTION-03/E1: what a member of a pair does on the body.</summary>
public enum DuoRole
{
    /// <summary>Strikes from beside the body (stomp, weapon blows).</summary>
    Striker,
    /// <summary>Pins the body: astride, or kneeling beside it.</summary>
    Holder,
}

/// <summary>
/// ACTION-03/E1: two attackers on one victim. The leader is the victim's executioner (the reservation, and the
/// final blow); the assistant joined it. Both stay in the execution state, each at its own place.
/// </summary>
public sealed class Duo
{
    internal Duo(Actor victim, Actor leader, Actor assistant, string configuration, DuoRole leaderRole, DuoRole assistantRole,
        int leaderSide, int assistantSide, float time)
    {
        Victim = victim;
        Leader = leader;
        Assistant = assistant;
        Configuration = configuration;
        LeaderRole = leaderRole;
        AssistantRole = assistantRole;
        LeaderSide = leaderSide;
        AssistantSide = assistantSide;
        FormedAt = time;
    }

    public Actor Victim { get; }
    public Actor Leader { get; }
    public Actor Assistant { get; }

    /// <summary>"lateralPair", "holdAndStrike" or "doubleHold".</summary>
    public string Configuration { get; }

    public DuoRole LeaderRole { get; }
    public DuoRole AssistantRole { get; }

    /// <summary>Side of the victim each one is on (+1 its right, -1 its left).</summary>
    public int LeaderSide { get; }
    public int AssistantSide { get; }
    public float FormedAt { get; }

    public bool Has(Actor actor) => actor == Leader || actor == Assistant;
    public DuoRole RoleOf(Actor actor) => actor == Leader ? LeaderRole : AssistantRole;
    public int SideOf(Actor actor) => actor == Leader ? LeaderSide : AssistantSide;
    public Actor Other(Actor actor) => actor == Leader ? Assistant : Leader;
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

    /// <summary>The victim's executioner (it delivers the final blow). Can change when a pair loses its leader.</summary>
    public Actor Attacker { get; internal set; }
    public Actor Defender { get; }

    /// <summary>ACTION-03/E1: the second attacker of a pair, if any; its presses push with the attacker's.</summary>
    public Actor? Assistant { get; internal set; }

    /// <summary>Configuration of the pair ("lateralPair"…), null when one attacker struggles alone.</summary>
    public string? Configuration { get; internal set; }

    public bool IsAttacker(Actor actor) => actor == Attacker || actor == Assistant;

    /// <summary>Name of the position settings in use ("lateral", "lateralHold", "mounted"…).</summary>
    public string Position { get; internal set; }

    /// <summary>0 = the defender breaks free, 1 = the attacker delivers the final blow.</summary>
    public float Gauge { get; internal set; }
    public float StartGauge { get; }
    public float StartedAt { get; }

    /// <summary>Presses of the attackers (both members of a pair), and of the defender.</summary>
    public int AttackerPresses { get; internal set; }
    public int DefenderPresses { get; internal set; }
    public float LastAttackerPress { get; internal set; } = float.NegativeInfinity;
    public float LastDefenderPress { get; internal set; } = float.NegativeInfinity;

    /// <summary>The attacking player gave no movement input at some point since the struggle began.</summary>
    internal bool MoveReleased { get; set; }
}
