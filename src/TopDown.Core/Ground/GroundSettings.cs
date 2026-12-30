namespace TopDown.Core.Ground;

/// <summary>
/// Experimental floor rules (ACTION-03, docs/review/action-03). What floored a character decides
/// whether it is knocked out or conscious; getting up is an effort made of distinct presses; finishing
/// off a conscious character is a struggle that both sides press for, on one gauge. The player and
/// the AI follow the same rules: only where the presses come from differs.
/// Read from the optional <c>ground.json</c> of a pack. Without that file none of this code runs
/// and characters get up by themselves as before.
/// </summary>
public sealed class GroundSettings
{
    /// <summary>False: the file is loaded but the rules are off (the base behaviour, for comparison).</summary>
    public bool Enabled { get; set; } = true;

    public PressSettings Presses { get; set; } = new();

    /// <summary>
    /// How each cause of a fall leaves its victim. Keys, most specific first: "method:damageType"
    /// ("melee:blunt", "melee:unarmed"), then the method alone ("door", "thrown", "melee", "firearm"),
    /// then "release" (freed from an interrupted execution) and "default".
    /// </summary>
    public Dictionary<string, DownCauseSettings> Causes { get; set; } = new();

    public GetUpSettings GetUp { get; set; } = new();
    public StruggleSettings Struggle { get; set; } = new();

    /// <summary>Coefficients of each position of the attacker ("lateral", "lateralHold", "mounted").</summary>
    public Dictionary<string, PositionSettings> Positions { get; set; } = new();

    /// <summary>
    /// Position of each execution animation ("stomp": "lateral"). An animation that is not listed is
    /// "mounted" when the executioner sits astride its victim and "lateral" otherwise.
    /// </summary>
    public Dictionary<string, string> AnimationPositions { get; set; } = new();

    /// <summary>Weight of the attacker's presses by execution weapon id; "default" for the others.</summary>
    public Dictionary<string, float> WeaponForce { get; set; } = new();

    /// <summary>Per character definition id; "default" for the others. Missing values fall back to it.</summary>
    public Dictionary<string, ActorGroundSettings> Actors { get; set; } = new();

    public FatigueSettings Fatigue { get; set; } = new();
    public GroundAiSettings Ai { get; set; } = new();

    /// <summary>ACTION-03/E1: what the defender does to its attackers when it wins a struggle. Off by default (E0: a push).</summary>
    public CounterSettings Counters { get; set; } = new();

    /// <summary>ACTION-03/E1: two attackers on one victim. Off by default (E0: one attacker holds a victim).</summary>
    public DuoSettings Duo { get; set; } = new();

    /// <summary>
    /// ACTION-03/E1: pose keys of each floor role, most specific first ("duo.holder": ["struggle.hold", ...]).
    /// The renderer shows the first key the character's animation set defines; without any, the built-in
    /// placeholder of the role. Adding an animation under one of these keys replaces the placeholder: data only.
    /// </summary>
    public Dictionary<string, List<string>> Animations { get; set; } = new();

    /// <summary>
    /// ACTION-03/E2: audio feedback of floor events, by logical cue ("counter.kneel"): sound ids of the variants, played
    /// by the presentation only. Never a noise of the simulation (the AI does not hear it). Empty: the E1 sounds.
    /// </summary>
    public Dictionary<string, FeedbackCueSettings> Feedback { get; set; } = new();

    public const string Lateral = "lateral";
    public const string LateralHold = "lateralHold";
    public const string Mounted = "mounted";
    public const string DefaultKey = "default";
    public const string ReleaseCause = "release";

    public PositionSettings Position(string name) =>
        Positions.TryGetValue(name, out PositionSettings? position) ? position : FallbackPosition;

    public float ForceOf(string weaponId) =>
        WeaponForce.TryGetValue(weaponId, out float force) ? force
        : WeaponForce.TryGetValue(DefaultKey, out float fallback) ? fallback : 1f;

    /// <summary>The values of one character, completed with those of "default" and then with neutral ones.</summary>
    public ActorGroundValues ValuesOf(string actorId)
    {
        Actors.TryGetValue(actorId, out ActorGroundSettings? own);
        Actors.TryGetValue(DefaultKey, out ActorGroundSettings? shared);
        float strength = own?.Strength ?? shared?.Strength ?? 1f;
        return new ActorGroundValues(
            strength,
            own?.Resistance ?? shared?.Resistance ?? 1f,
            own?.Endurance ?? shared?.Endurance ?? 1f,
            own?.PressRate ?? shared?.PressRate ?? 3f,
            own?.Reaction ?? shared?.Reaction ?? 0.3f,
            Attack: strength,
            Escape: strength);
    }

    /// <summary><see cref="ActorGroundSettings.DiesWhenMounted"/> of one character, completed by "default".</summary>
    public bool DiesWhenMounted(string actorId) =>
        Actors.GetValueOrDefault(actorId)?.DiesWhenMounted ?? Actors.GetValueOrDefault(DefaultKey)?.DiesWhenMounted ?? false;

    private static readonly PositionSettings FallbackPosition = new();
}

/// <summary>What becomes of a press that comes sooner than the cadence limit allows.</summary>
public enum EarlyPress
{
    Held,
    Lost,
}

public sealed class PressSettings
{
    /// <summary>
    /// Presses counted per character and per second of simulation, at most: two counted presses are at
    /// least 1 / maxPerSecond apart. 0 = no limit. What happens to a press that comes sooner: <see cref="Early"/>.
    /// </summary>
    public float MaxPerSecond { get; set; } = 10f;

    /// <summary>
    /// A press that comes sooner than the limit allows. <see cref="EarlyPress.Held"/>: it waits and counts
    /// as soon as the limit allows (one waiting press at most, the others are lost), so pressing faster than the
    /// limit is never worse than pressing at the limit. <see cref="EarlyPress.Lost"/>: it is lost.
    /// </summary>
    public EarlyPress Early { get; set; } = EarlyPress.Held;

    /// <summary>
    /// Seconds after the player's effort ends during which a press of the struggle key does not also
    /// attack or interact (the key is shared with those actions by default, and nobody stops mashing at once).
    /// </summary>
    public float SwallowAfter { get; set; } = 0.2f;
}

public sealed class DownCauseSettings
{
    /// <summary>Knocked out for a while (true), or on the floor but conscious (false).</summary>
    public bool KnockedOut { get; set; }

    /// <summary>Seconds knocked out. Null: the knockdown duration of what hit (weapon, thrown weapon, door).</summary>
    public float? Seconds { get; set; }

    /// <summary>Multiplies the time knocked out.</summary>
    public float Scale { get; set; } = 1f;

    /// <summary>Multiplies the presses needed to get up after this fall.</summary>
    public float Effort { get; set; } = 1f;

    /// <summary>
    /// Threshold: the fall only knocks out when the strength of whoever hit, divided by the resistance
    /// of the victim, reaches this value. Below it the victim falls conscious. 0 = always knocks out.
    /// </summary>
    public float MinForceRatio { get; set; }
}

public sealed class GetUpSettings
{
    /// <summary>Distinct presses a conscious character needs to get up when nobody holds it.</summary>
    public float Presses { get; set; } = 5f;

    /// <summary>A new fall while already on the floor loses the effort made so far.</summary>
    public bool ResetOnHit { get; set; } = true;

    /// <summary>Seconds conscious on the floor before presses count (the time of the fall itself).</summary>
    public float Delay { get; set; }

    /// <summary>Getting up also tires: each press costs endurance and weighs less when tired.</summary>
    public bool UsesEndurance { get; set; }

    /// <summary>Presses credited towards getting up to a defender that has just broken free.</summary>
    public float CreditAfterEscape { get; set; }

    /// <summary>
    /// ACTION-03/E1: presses a defender that has just won a struggle needs to get up (1 = the last press). 0 = the
    /// same as any fall (E0), minus <see cref="CreditAfterEscape"/>.
    /// </summary>
    public float PressesAfterEscape { get; set; }
}

/// <summary>How a player who attacks lets go of a struggle on purpose.</summary>
public enum LetGoInput
{
    /// <summary>Cannot let go.</summary>
    None,
    /// <summary>The pick up / throw button.</summary>
    Throw,
    /// <summary>A movement input given after the struggle began (releasing the keys first if they were held).</summary>
    Move,
}

public sealed class StruggleSettings
{
    /// <summary>False: a conscious victim cannot resist (only the consciousness and get-up rules apply).</summary>
    public bool Enabled { get; set; } = true;

    /// <summary>How far one press of the attacker moves the gauge, before coefficients (the gauge goes from 0 to 1).</summary>
    public float AttackerStep { get; set; } = 0.1f;

    /// <summary>How far one press of the defender moves the gauge back, before coefficients.</summary>
    public float DefenderStep { get; set; } = 0.1f;

    /// <summary>False: a point-blank shot is not contested (the execution by gunshot keeps its rules).</summary>
    public bool ContestShots { get; set; }

    /// <summary>False: a wounded character (crawling, never gets up) cannot resist.</summary>
    public bool WoundedStruggle { get; set; }

    public LetGoInput LetGo { get; set; } = LetGoInput.Throw;

    /// <summary>
    /// Position chosen when the weapon offers several execution animations ("" = any, drawn at random
    /// as before). For test scenes: "lateral" or "mounted".
    /// </summary>
    public string Prefer { get; set; } = "";

    /// <summary>ACTION-03/E1: position preferred in one level (level id → position), before <see cref="Prefer"/>. For test scenes.</summary>
    public Dictionary<string, string> PreferByLevel { get; set; } = new();

    /// <summary>Seconds before an attacker that let go, or was pushed away, may engage again.</summary>
    public float RetryDelay { get; set; } = 0.5f;

    /// <summary>
    /// ACTION-04/E3b R4: the difficulty levels where one press of the player carries an execution through ("easy", "normal"...).
    /// Without a difficulty, the answer is the one of Normal, like everywhere. Empty: every execution as before.
    /// See <see cref="GroundSystem.MayExecuteAlone"/>.
    /// </summary>
    public List<string> SinglePress { get; set; } = new();

    /// <summary>R4: anatomies of the victims <see cref="SinglePress"/> concerns (a dog keeps its own rules).</summary>
    public List<string> SinglePressAnatomies { get; set; } = ["human"];
}

public sealed class PositionSettings
{
    /// <summary>Gauge when the struggle begins: 0 = the defender is free, 1 = the attacker finishes.</summary>
    public float Start { get; set; } = 0.5f;

    /// <summary>Multiplies the attacker's presses.</summary>
    public float Attacker { get; set; } = 1f;

    /// <summary>Multiplies the defender's presses (higher = easier to break free).</summary>
    public float Defender { get; set; } = 1f;

    /// <summary>Speed given to the attacker when the defender pushes it away (units/s; walls stop it).</summary>
    public float PushSpeed { get; set; } = 240f;

    /// <summary>Seconds the attacker stays dazed after being pushed away.</summary>
    public float Stagger { get; set; } = 0.7f;
}

public sealed class ActorGroundSettings
{
    /// <summary>Weight of this character's presses in a struggle.</summary>
    public float? Strength { get; set; }

    /// <summary>Divides the weight of the opponent's presses.</summary>
    public float? Resistance { get; set; }

    /// <summary>Higher = tires more slowly and recovers faster.</summary>
    public float? Endurance { get; set; }

    /// <summary>Presses per second when the AI controls this character (never above the limit of all characters).</summary>
    public float? PressRate { get; set; }

    /// <summary>Seconds before the first press of the AI (after coming to, or when a struggle begins).</summary>
    public float? Reaction { get; set; }

    /// <summary>
    /// ACTION-04/E3b R2: dies as soon as an attacker is in place astride it: no struggle, no further blow, at every
    /// difficulty. The other positions are not concerned. Null: the "default" entry's, else false.
    /// </summary>
    public bool? DiesWhenMounted { get; set; }
}

/// <summary>
/// The floor values of one character. <paramref name="Attack"/> and <paramref name="Escape"/> (ACTION-04/E3a, § 3.12):
/// the strength it puts in finishing somebody off and in breaking free, equal to <paramref name="Strength"/> as long as
/// no style tells them apart. The strength itself decides the knock-out condition.
/// </summary>
public readonly record struct ActorGroundValues(float Strength, float Resistance, float Endurance, float PressRate, float Reaction, float Attack, float Escape);

public sealed class FatigueSettings
{
    /// <summary>Endurance (from 1 down to 0) one press of a struggle costs, divided by the character's endurance value.</summary>
    public float PerPress { get; set; } = 0.03f;

    /// <summary>Weight of a press when exhausted, as a share of a fresh one (1 = fatigue changes nothing).</summary>
    public float Floor { get; set; } = 0.4f;

    /// <summary>Endurance recovered per second of rest, multiplied by the character's endurance value.</summary>
    public float Recovery { get; set; } = 0.2f;

    /// <summary>Seconds without pressing before recovering.</summary>
    public float RestDelay { get; set; } = 0.5f;
}

public sealed class GroundAiSettings
{
    /// <summary>Irregularity of the AI's presses: each interval is longer or shorter by up to this share (0 = metronome).</summary>
    public float Jitter { get; set; } = 0.15f;

    /// <summary>
    /// An attacking AI lets go on its own when its endurance falls below this value while the gauge is
    /// no better for it than at the start. 0 = never lets go.
    /// </summary>
    public float LetGoBelowEndurance { get; set; } = 0.15f;
}

/// <summary>
/// ACTION-03/E1: the counter-attack of a defender that wins a struggle, chosen from the position of the attacker
/// it throws off and from what that attacker can undergo (anatomy, knock-down immunity, room behind it).
/// </summary>
public sealed class CounterSettings
{
    /// <summary>False: the E0 push (the attacker is pushed away and staggers, see <see cref="PositionSettings"/>).</summary>
    public bool Enabled { get; set; }

    /// <summary>
    /// Counters to try, in order, for each position of the attacker ("lateral": ["kneel", "projection", "push"]).
    /// The first one the attacker can undergo is used. Known counters: "kneel", "projection", "push". A position
    /// that is not listed uses "default", else "push".
    /// </summary>
    public Dictionary<string, List<string>> ByPosition { get; set; } = new();

    /// <summary>Low blow: the attacker drops to its knees in pain, out of the fight for a while, then gets up by itself.</summary>
    public KneelCounterSettings Kneel { get; set; } = new();

    /// <summary>The attacker is thrown off and lands knocked out (then gets up by effort, like any fall).</summary>
    public ProjectionCounterSettings Projection { get; set; } = new();

    /// <summary>Rarer: the attacker's leg is hurt for good: it falls and crawls (the existing wounded state).</summary>
    public LegCounterSettings Leg { get; set; } = new();

    /// <summary>The other attacker of a pair, when the defender breaks free: shoved off balance for a while.</summary>
    public SecondCounterSettings Second { get; set; } = new();

    /// <summary>
    /// ACTION-03/E2: the defender of a duel rolls its attacker over and takes its place astride. Off by default
    /// (<see cref="ReversalSettings.Mode"/> "off"): the counters above, as in E1.
    /// </summary>
    public ReversalSettings Reversal { get; set; } = new();

    public const string KneelName = "kneel";
    public const string ProjectionName = "projection";
    public const string PushName = "push";
    public const string LegName = "leg";
    public const string SecondName = "second";
    public const string ReversalName = "reversal";
    public static readonly string[] Known = [KneelName, ProjectionName, PushName];
}

public sealed class KneelCounterSettings
{
    /// <summary>Seconds on its knees, unable to act (it can still be hit, shot or finished off by the usual rules).</summary>
    public float Seconds { get; set; } = 3f;

    /// <summary>Anatomies that can be put on their knees (a dog cannot).</summary>
    public List<string> Anatomies { get; set; } = ["human"];

    /// <summary>Short shove away from the defender (units/s).</summary>
    public float PushSpeed { get; set; } = 120f;

    /// <summary>
    /// ACTION-03/E2: last seconds of <see cref="Seconds"/> shown as getting back up (pose key "counter.kneel.recover",
    /// recovery sound). Presentation only: the time on its knees does not change. 0 = no recovery phase (E1).
    /// </summary>
    public float RecoverSeconds { get; set; }
}

public sealed class ProjectionCounterSettings
{
    /// <summary>Seconds knocked out where it lands (0 = it lands conscious).</summary>
    public float Seconds { get; set; } = 2f;

    /// <summary>Speed it is thrown at (units/s; walls stop it).</summary>
    public float Speed { get; set; } = 320f;

    /// <summary>Free distance needed behind the attacker; less than that (a wall), another counter is chosen.</summary>
    public float Room { get; set; } = 24f;
}

public sealed class LegCounterSettings
{
    /// <summary>Chance (0..1) that the counter hurts a leg for good instead, when the attacker can be wounded. 0 = never.</summary>
    public float Chance { get; set; }

    /// <summary>Positions of the attacker it can happen from (a kick at a standing leg).</summary>
    public List<string> Positions { get; set; } = ["lateral"];
}

public sealed class SecondCounterSettings
{
    /// <summary>Seconds the other attacker stays dazed.</summary>
    public float Seconds { get; set; } = 1.5f;

    /// <summary>Speed it is shoved away at (units/s).</summary>
    public float PushSpeed { get; set; } = 200f;
}

/// <summary>
/// ACTION-03/E1: a second attacker may join an execution in progress. The pair shares one struggle against the
/// defender, on one gauge; their presses are added and normalised so that two attackers pressing like one push
/// <see cref="CollectiveBonus"/> harder than one alone, never twice as hard.
/// </summary>
public sealed class DuoSettings
{
    public bool Enabled { get; set; }

    /// <summary>
    /// Extra weight of a pair over one attacker of the same strength and cadence (0.25 = +25 %): each press of a
    /// pair member weighs (1 + bonus) / 2 of a lone attacker's.
    /// </summary>
    public float CollectiveBonus { get; set; } = 0.25f;

    /// <summary>Gauge when a struggle begins with the pair already there.</summary>
    public float Start { get; set; } = 0.6f;

    /// <summary>
    /// When the second attacker joins a struggle in progress, the gauge moves towards the attackers by the
    /// difference between <see cref="Start"/> and the start of the first attacker's position, never past this value.
    /// </summary>
    public float JoinCap { get; set; } = 0.85f;

    /// <summary>Multiplies the defender's presses against a pair.</summary>
    public float Defender { get; set; } = 1f;

    /// <summary>Distance (gap between bodies) within which a second attacker can join.</summary>
    public float JoinRange { get; set; } = 40f;

    /// <summary>A pair member farther than this from its place (moved, shoved) has left the pair.</summary>
    public float Leash { get; set; } = 30f;

    /// <summary>Anatomies of the victims a pair can hold, and of the characters that can join.</summary>
    public List<string> Anatomies { get; set; } = ["human"];

    /// <summary>
    /// Configurations to try, in order, for the position of the first attacker ("lateral": ["lateralPair",
    /// "holdAndStrike", "doubleHold"]). The first one whose places are free is used; none, the second does not join.
    /// Known: "lateralPair" (two attackers beside the body), "holdAndStrike" (one holds astride or beside the body, the
    /// other strikes from the side) and "doubleHold" (both hold, one on each side).
    /// </summary>
    public Dictionary<string, List<string>> Configurations { get; set; } = new();

    /// <summary>Configuration preferred when it is possible ("" = the order above). For test scenes.</summary>
    public string Prefer { get; set; } = "";

    /// <summary>Configuration preferred in one level (level id → configuration), before <see cref="Prefer"/>: one test scene per configuration.</summary>
    public Dictionary<string, string> PreferByLevel { get; set; } = new();

    public const string LateralPair = "lateralPair";
    public const string HoldAndStrike = "holdAndStrike";
    public const string DoubleHold = "doubleHold";
    public static readonly string[] Known = [LateralPair, HoldAndStrike, DoubleHold];

    /// <summary>
    /// ACTION-03/E2: the configurations that may be used at all. One that is not listed is skipped wherever it comes
    /// from (<see cref="Configurations"/>, <see cref="Prefer"/>, <see cref="PreferByLevel"/>, a test key): the next
    /// one is tried. Default: all known (E1).
    /// </summary>
    public List<string> Allowed { get; set; } = [.. Known];

    public bool IsAllowed(string configuration) => Allowed.Contains(configuration);
}

/// <summary>
/// ACTION-03/E2: the defender of a conscious duel who wins against an attacker astride it may roll it over and take its
/// place: roles and anchors swap, a new struggle starts (no death without it). When it cannot (pair, third party
/// near, weapon, anatomy, wound, no room, a chain of reversals too long), the E1 counter applies.
/// </summary>
public sealed class ReversalSettings
{
    /// <summary>"off" (E1 counters), "contextual" (whenever possible) or "explicit" (only when the defender asked for it).</summary>
    public string Mode { get; set; } = Off;

    /// <summary>Mode in one level (level id → mode), before <see cref="Mode"/>: test scenes.</summary>
    public Dictionary<string, string> ModeByLevel { get; set; } = new();

    /// <summary>Positions of the attacker it can be done from (astride by default).</summary>
    public List<string> Positions { get; set; } = [GroundSettings.Mounted];

    /// <summary>Anatomies of both characters (a dog is not rolled over, it does not roll a person over).</summary>
    public List<string> Anatomies { get; set; } = ["human"];

    /// <summary>Gauge of the new struggle (attacker's net advantage: start / step presses). 0 = the start of the new position.</summary>
    public float Start { get; set; }

    /// <summary>"explicit" mode: chance (0..1) that an AI asks for it, drawn when its struggle begins.</summary>
    public float AiChance { get; set; } = 1f;

    /// <summary>
    /// Successive reversals between the same two characters, each less than <see cref="ChainWindow"/> s after the
    /// previous one, beyond which the next win gives the E1 counter instead: no endless see-saw. 0 = no limit.
    /// </summary>
    public int MaxChain { get; set; } = 2;

    public float ChainWindow { get; set; } = 10f;

    /// <summary>
    /// Free distance (units) needed beside the body to roll over, towards the attacker's side or the other one; less on
    /// both sides (a corridor, a corner): no reversal, the E1 counter.
    /// </summary>
    public float Room { get; set; } = 24f;

    /// <summary>A hostile of the defender standing and free within this gap (units): no reversal, the E1 counter.</summary>
    public float ThirdPartyRange { get; set; } = 48f;

    /// <summary>Seconds after a reversal during which the new attacker's let-go input is ignored (it was the defender's key).</summary>
    public float LetGoGuard { get; set; } = 0.4f;

    public const string Off = "off";
    public const string Contextual = "contextual";
    public const string Explicit = "explicit";
    public static readonly string[] Modes = [Off, Contextual, Explicit];
}

/// <summary>ACTION-03/E2: sound variants of one feedback cue, and how often it may sound.</summary>
public sealed class FeedbackCueSettings
{
    /// <summary>The hit itself, at the event.</summary>
    public List<string> Impact { get; set; } = new();

    /// <summary>The reaction of the one who undergoes it (a pained voice), at the event too.</summary>
    public List<string> Voice { get; set; } = new();

    /// <summary>When it gets back up (end of the effect).</summary>
    public List<string> Recover { get; set; } = new();

    /// <summary>The same cue does not sound again sooner than this (s), wherever it happens: no intrusive repetition.</summary>
    public float MinInterval { get; set; } = 0.6f;

    public float Volume { get; set; } = 1f;
}

/// <summary>The settings of <c>ground.json</c> and one full set per entry of its <c>presets</c> object.</summary>
public sealed class GroundCatalog
{
    public GroundCatalog(GroundSettings settings, IReadOnlyList<(string Name, GroundSettings Settings)> presets)
    {
        Settings = settings;
        Presets = presets;
    }

    public GroundSettings Settings { get; }
    public IReadOnlyList<(string Name, GroundSettings Settings)> Presets { get; }

    public GroundSettings? Preset(string name)
    {
        foreach ((string candidate, GroundSettings settings) in Presets)
        {
            if (string.Equals(candidate, name, StringComparison.OrdinalIgnoreCase)) return settings;
        }

        return null;
    }
}
