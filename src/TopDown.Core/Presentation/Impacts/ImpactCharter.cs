namespace TopDown.Core.Presentation.Impacts;

/// <summary>
/// ACTION-03/E3: the charter of impacts, read from a pack's <c>impacts.json</c> (merged over the packs like
/// <c>ground.json</c>). Pure presentation data: how a blow, a reaction and a fall look and sound, never what they do.
/// The simulation does not read it, so loading it or not changes no state, no time, no event of the game.
/// <para>
/// An impact <see cref="Classes">class</see> (light, heavy, projection, counter, reversal, finisher) gives the phases
/// and intensities; an <see cref="Events">event</see> of the game ("counter.kneel"…) names its class and how its
/// target reacts. A later fighting style (boxing, MMA, kung-fu) is meant to add classes and map its own events to
/// them, not to add code: see docs/review/action-03-e3/charte_impacts.md.
/// </para>
/// </summary>
public sealed class ImpactCharter
{
    /// <summary>Off: the game draws and plays exactly as without the charter (E2).</summary>
    public bool Enabled { get; set; } = true;

    public Dictionary<string, ImpactClass> Classes { get; set; } = new(StringComparer.Ordinal);

    public Dictionary<string, ImpactEvent> Events { get; set; } = new(StringComparer.Ordinal);

    public RhythmSettings Rhythm { get; set; } = new();

    public ImpactAudioBudget Audio { get; set; } = new();

    /// <summary>The player's stress on the floor: heartbeat, red edges and a tremor of the whole image. Off unless a pack sets it.</summary>
    public StressSettings Stress { get; set; } = new();

    /// <summary>
    /// In a pair, the second impact of the same counter-attack sounds and flashes this long after the first (s):
    /// close but distinct. Its motion is not delayed (it follows the simulation).
    /// </summary>
    public float DuoStagger { get; set; } = 0.07f;

    public const string Light = "light";
    public const string Heavy = "heavy";
    public const string Projection = "projection";
    public const string Counter = "counter";
    public const string Reversal = "reversal";
    public const string Finisher = "finisher";

    /// <summary>The six classes of the charter. Other names are allowed (a later style), these are the reference.</summary>
    public static readonly IReadOnlyList<string> ReferenceClasses = [Light, Heavy, Projection, Counter, Reversal, Finisher];

    /// <summary>The events of the floor rules a charter can map ("counter.&lt;kind&gt;", struggle presses, execution blows).</summary>
    public static readonly IReadOnlyList<string> KnownEvents =
    [
        "counter.kneel", "counter.projection", "counter.leg", "counter.second", "counter.push", "counter.reversal",
        "execution.strike", "execution.final",
    ];

    /// <summary>
    /// The class of an event and its fallbacks, first to last: the event's class, then each class's
    /// <see cref="ImpactClass.Fallback"/> (cycles are cut). Empty when the event is not mapped.
    /// </summary>
    public IReadOnlyList<ImpactClass> Chain(string eventKey)
    {
        var chain = new List<ImpactClass>(3);
        if (!Events.TryGetValue(eventKey, out ImpactEvent? mapped)) return chain;
        var seen = new HashSet<string>(StringComparer.Ordinal);
        string? name = mapped.Class;
        while (name is not null && seen.Add(name) && Classes.TryGetValue(name, out ImpactClass? found))
        {
            chain.Add(found);
            name = found.Fallback;
        }

        return chain;
    }
}

/// <summary>
/// One kind of impact. Phases, in time after the event that decides it (the contact is the event itself: nothing is
/// shown before the simulation decides it):
/// <list type="number">
/// <item><b>accent</b> (<see cref="Accent"/>): the striker stays at full reach and the target at full recoil, a local
/// visual hold; the game, its inputs and its clock go on.</item>
/// <item><b>motion</b> (<see cref="Motion"/>): the striker comes back, the target's recoil settles.</item>
/// <item><b>fall</b> (<see cref="Fall"/>, optional): the moment the body lands (projection) or collapses (leg),
/// with its own sound, dust and jolt.</item>
/// </list>
/// <see cref="Anticipation"/> is kept for the styles whose blows are known in advance (a wind-up already decided);
/// the floor rules decide at the instant, so their classes leave it at 0 and show a neutral effort instead (rhythm).
/// </summary>
public sealed class ImpactClass
{
    public float Anticipation { get; set; }
    public float Accent { get; set; } = 0.03f;
    public float Motion { get; set; } = 0.12f;

    /// <summary>Reach of the striker towards the target at the contact (world units).</summary>
    public float Lunge { get; set; } = 3f;

    /// <summary>How far the target's body is pushed back at the contact, on top of its real movement (world units).</summary>
    public float Recoil { get; set; } = 2f;

    /// <summary>Twist of the target's body at the contact (radians).</summary>
    public float Turn { get; set; } = 0.15f;

    /// <summary>Thrown body: how much bigger it looks at the top of its flight (0.1 = 10 %).</summary>
    public float Lift { get; set; }

    /// <summary>Thrown body: whole turns before it lands. A roll (reversal): half turns of the rolled body.</summary>
    public float Spin { get; set; }

    /// <summary>When the body lands or collapses (s after the event), 0 for none.</summary>
    public float Fall { get; set; }

    /// <summary>How much the body flattens when it lands (0.1 = 10 %), back to normal in <see cref="Settle"/>.</summary>
    public float Squash { get; set; }

    public float Settle { get; set; } = 0.12f;

    /// <summary>Camera jolt at the contact (world units), only when the player takes part; at the fall too.</summary>
    public float Shake { get; set; } = 1f;

    /// <summary>Hit flash of the target at the contact (0 or 1).</summary>
    public float Flash { get; set; } = 1f;

    /// <summary>Puffs of dust where the body lands.</summary>
    public int Dust { get; set; }

    public CueSounds Sounds { get; set; } = new();
    public float Volume { get; set; } = 1f;

    /// <summary>The class whose sounds (and only sounds) are used for a layer this one leaves empty.</summary>
    public string? Fallback { get; set; }
}

/// <summary>Sound layers of an impact, each a list of interchangeable variants (asset ids).</summary>
public sealed class CueSounds
{
    /// <summary>The movement itself (a body flying, a roll on the floor), at the event.</summary>
    public List<string> Motion { get; set; } = new();

    /// <summary>The contact, at the event.</summary>
    public List<string> Impact { get; set; } = new();

    /// <summary>The voice of the one who takes it, just after (<see cref="ImpactAudioBudget.VoiceDelay"/>).</summary>
    public List<string> Reaction { get; set; } = new();

    /// <summary>The body landing or collapsing, at the class's fall.</summary>
    public List<string> Fall { get; set; } = new();

    public IEnumerable<List<string>> Layers() => [Motion, Impact, Reaction, Fall];
}

/// <summary>An event of the game drawn by a class, and how its target reacts.</summary>
public sealed class ImpactEvent
{
    public string Class { get; set; } = ImpactCharter.Light;

    /// <summary>recoil, kneel, fly, collapse, roll or none. See <see cref="Reactions"/>.</summary>
    public string Reaction { get; set; } = Recoil;

    /// <summary>Layers that replace the class's own for this event only (empty layers keep the class's).</summary>
    public CueSounds? Sounds { get; set; }

    public const string Recoil = "recoil";
    public const string Kneel = "kneel";
    public const string Fly = "fly";
    public const string Collapse = "collapse";
    public const string Roll = "roll";
    public const string None = "none";

    public static readonly IReadOnlyList<string> Reactions = [Recoil, Kneel, Fly, Collapse, Roll, None];
}

/// <summary>
/// The rhythm of a struggle: each press the simulation counts shows a try (a blow held back for a striker, a heave for a
/// holder) or a push back (the defender), as strong as the presses are frequent. No blow, no damage: only the drawing.
/// </summary>
public sealed class RhythmSettings
{
    /// <summary>Reach of an attacker's try at full intensity (world units).</summary>
    public float Jab { get; set; } = 2.2f;

    /// <summary>Lean of a holder's heave at full intensity (world units).</summary>
    public float Hold { get; set; } = 1.2f;

    /// <summary>Push of the defender towards its attacker at full intensity (world units).</summary>
    public float Oppose { get; set; } = 1.6f;

    /// <summary>Twist of the defender's body at full intensity, alternating sides (radians).</summary>
    public float Twist { get; set; } = 0.12f;

    /// <summary>Time to full reach after the press (s), then back in <see cref="Settle"/>.</summary>
    public float Rise { get; set; } = 0.05f;

    public float Settle { get; set; } = 0.1f;

    /// <summary>Counted presses per second that give full intensity; fewer give less, never under <see cref="Floor"/>.</summary>
    public float RateFull { get; set; } = 8f;

    public float Floor { get; set; } = 0.35f;

    /// <summary>Tremble of the bodies locked in a struggle at full intensity (world units), fading 0.6 s after a press.</summary>
    public float Tremble { get; set; } = 0.35f;

    /// <summary>A soft scuffle on counted presses, at most every <see cref="ScuffleInterval"/> per character.</summary>
    public List<string> Scuffle { get; set; } = new();

    public float ScuffleInterval { get; set; } = 0.16f;

    /// <summary>Grunts of effort, at most every <see cref="EffortInterval"/> per character, more likely when intense.</summary>
    public List<string> Attack { get; set; } = new();

    public List<string> Defend { get; set; } = new();
    public float EffortInterval { get; set; } = 0.6f;

    /// <summary>A breath now and then while a character struggles without a grunt.</summary>
    public List<string> Breath { get; set; } = new();

    public float BreathInterval { get; set; } = 1.4f;
    public float Volume { get; set; } = 0.6f;
}

/// <summary>
/// The ceiling on presentation sounds: at most <see cref="MaxPerWindow"/> in any <see cref="Window"/>. Impacts, voices and
/// falls go first; efforts, scuffles and breaths only while <see cref="Reserve"/> places are left, and at most
/// <see cref="MaxPerActor"/> per character. What does not fit is dropped, never queued.
/// </summary>
public sealed class ImpactAudioBudget
{
    public float Window { get; set; } = 0.25f;
    public int MaxPerWindow { get; set; } = 6;
    public int MaxPerActor { get; set; } = 3;
    public int Reserve { get; set; } = 2;

    /// <summary>The reaction voice follows the contact by this much (s).</summary>
    public float VoiceDelay { get; set; } = 0.06f;
}

/// <summary>
/// ACTION-03/E3 (porteur's request): the player's stress while on the floor, read from the game and never fed back to
/// it. It rises while the player is pinned (more as the gauge goes the attacker's way, more against a pair, at low
/// health) and shows as a heartbeat that quickens, red edges that pulse with it and a tremor of the whole image (the
/// aim is not moved). Impacts the player takes or gives add a short kick of the image.
/// </summary>
public sealed class StressSettings
{
    public bool Enabled { get; set; }

    /// <summary>How fast the level climbs to its target and falls back (per second).</summary>
    public float Rise { get; set; } = 2.5f;
    public float Fall { get; set; } = 0.8f;

    /// <summary>Target while pinned (any struggle where the player defends), plus the gauge's share, plus a pair's.</summary>
    public float Pinned { get; set; } = 0.35f;
    public float Gauge { get; set; } = 0.55f;
    public float Pair { get; set; } = 0.15f;

    /// <summary>Lying on the floor without a struggle (an attacker may come).</summary>
    public float Down { get; set; } = 0.15f;

    /// <summary>Added as health runs out (full at 0 health, from half health down).</summary>
    public float Hurt { get; set; } = 0.3f;

    /// <summary>Under the final blow (the struggle is lost).</summary>
    public float Executed { get; set; } = 1f;

    /// <summary>The heartbeat starts above this level; its interval goes from slow to fast with the level (s).</summary>
    public float Threshold { get; set; } = 0.2f;
    public float SlowBeat { get; set; } = 0.95f;
    public float FastBeat { get; set; } = 0.4f;
    public List<string> Heartbeat { get; set; } = new();
    public float Volume { get; set; } = 0.7f;

    /// <summary>Red edges: opacity at full stress, pulsing with each beat.</summary>
    public float Vignette { get; set; } = 0.5f;
    public string VignetteColor { get; set; } = "#8a0000";

    /// <summary>Tremor of the whole image at full stress (screen pixels), and the kick of an impact (pixels, decays per second).</summary>
    public float Tremor { get; set; } = 3f;
    public float Kick { get; set; } = 6f;
    public float KickDecay { get; set; } = 14f;

    // ACTION-03/E4: the red grows toward an imminent faint. With deepen, spread and veil at 0 (the defaults) the picture is
    // E3's exactly; the danger is still measured, never shown.

    /// <summary>
    /// The danger, 0 to 1, pinned: the attacker's share of the gauge above <see cref="DangerFrom"/> (0 below it, 1 at the
    /// final blow), plus <see cref="DangerPair"/> times the gauge against a pair; <see cref="DangerExecuted"/> under the final
    /// blow. Never the time spent on the floor.
    /// </summary>
    public float DangerFrom { get; set; } = 0.4f;
    public float DangerPair { get; set; } = 0.2f;
    public float DangerExecuted { get; set; } = 1f;

    /// <summary>How fast the danger climbs to what the struggle asks and falls back (per second): no jump.</summary>
    public float DangerRise { get; set; } = 1.2f;
    public float DangerFall { get; set; } = 0.6f;

    /// <summary>Opacity added to the red edges at full danger (on top of E3's pulsing edges, without pulse of its own).</summary>
    public float Deepen { get; set; }

    /// <summary>How much of the clear middle the red edges take at full danger (0: E3's edges; 0.45: the middle shrinks by 45 %).</summary>
    public float Spread { get; set; }

    /// <summary>Dark red veil over the whole picture: its opacity at full danger, from a danger of <see cref="VeilFrom"/> up.</summary>
    public float Veil { get; set; }
    public float VeilFrom { get; set; } = 0.5f;
    public string VeilColor { get; set; } = "#2a0000";
}
