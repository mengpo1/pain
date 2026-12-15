using System.Numerics;
using TopDown.Core.Ground;
using TopDown.Core.World;

namespace TopDown.Core.Presentation.Impacts;

/// <summary>How a character's drawing is moved for an impact: offset (world units), twist (radians), scale.</summary>
public readonly record struct ActorFx(Vector2 Offset, float Turn, float Scale)
{
    public static readonly ActorFx None = new(Vector2.Zero, 0f, 1f);

    public bool IsNone => Offset == Vector2.Zero && Turn == 0f && Scale == 1f;
}

public enum FxKind
{
    /// <summary>Play <see cref="FxCue.Sound"/> at <see cref="FxCue.Position"/>, volume <see cref="FxCue.Amount"/>.</summary>
    Sound,

    /// <summary>Jolt the view by <see cref="FxCue.Amount"/> world units along <see cref="FxCue.Direction"/> (player involved only).</summary>
    Shake,

    /// <summary><see cref="FxCue.Amount"/> puffs of dust at <see cref="FxCue.Position"/>.</summary>
    Dust,

    /// <summary>Hit flash of <see cref="FxCue.Actor"/>.</summary>
    Flash,
}

/// <summary>Something the screen should play or draw now (sounds, jolts, dust, flashes).</summary>
public readonly record struct FxCue(FxKind Kind, string? Sound, Actor Actor, Vector2 Position, Vector2 Direction, float Amount, bool Player, int Priority);

/// <summary>What one sequence moves: the striker, the target (one of its reactions), the rolled pair, or a struggle press.</summary>
public enum FxMotion
{
    Strike,
    Recoil,
    Kneel,
    Fly,
    Collapse,
    Roll,
    Jab,
    Hold,
    Oppose,
}

/// <summary>Counters of the presentation sounds (budget, <see cref="ImpactAudioBudget"/>) and of the cut sequences.</summary>
public sealed class FxStats
{
    public int Requested { get; internal set; }
    public int Played { get; internal set; }
    public int Dropped { get; internal set; }
    public int MostInWindow { get; internal set; }
    public int Cancelled { get; internal set; }

    internal void Clear() => Requested = Played = Dropped = MostInWindow = Cancelled = 0;
}

/// <summary>
/// ACTION-03/E3: turns the events and states of the floor rules into short drawn sequences and sounds, as the charter
/// (<see cref="ImpactCharter"/>) says. It only reads the world: no state, no clock, no random draw of the game depends on
/// it, so the same inputs give the same game with or without it. Its own generator chooses the sound variants.
/// <para>
/// Feed it every event of a step (<see cref="Observe"/>), then <see cref="Update"/> once; draw each character moved by
/// <see cref="Of"/>; play what <see cref="Drain"/> returns. Every sequence starts at the event that decides it (nothing is
/// shown before), holds a few hundredths at the contact while the game runs on, and stops at once when its character
/// dies, is hit by someone else, is caught in a new blow, or its state changes (released, back on its feet, roles swapped).
/// </para>
/// </summary>
public sealed class ImpactDirector
{
    private readonly ImpactCharter _charter;
    private readonly int _seed;
    private Random _random;
    private readonly List<Active> _motions = new();
    private readonly List<Scheduled> _scheduled = new();
    private readonly List<FxCue> _out = new();
    private readonly Dictionary<string, int> _lastVariant = new(StringComparer.Ordinal);
    private readonly Dictionary<(Actor, string), float> _gate = new();
    private readonly List<(float Time, Actor Actor)> _played = new();
    private readonly Dictionary<Actor, Track> _tracks = new();
    private readonly Dictionary<Actor, (float Time, int Count)> _strikes = new();

    public ImpactDirector(ImpactCharter charter, int seed = 41)
    {
        _charter = charter;
        _seed = seed;
        _random = new Random(seed);
    }

    public ImpactCharter Charter => _charter;

    /// <summary>Drawn accents (offsets, jolts, dust, flashes). Off: every character is drawn where the game puts it.</summary>
    public bool Visual { get; set; } = true;

    /// <summary>Presentation sounds. Off: none of the charter's sounds plays.</summary>
    public bool Sound { get; set; } = true;

    public FxStats Stats { get; } = new();

    /// <summary>Sequences under way (for the tests and the measures).</summary>
    public int ActiveCount => _motions.Count;

    /// <summary>Cues waiting for their time (a voice, a fall, the second impact of a pair). Bounded by the sequences.</summary>
    public int PendingCount => _scheduled.Count;

    public IEnumerable<(Actor Actor, FxMotion Kind, float Start)> Motions => _motions.Select(m => (m.Actor, m.Kind, m.Start));

    /// <summary>Forgets everything (a new attempt): same choices of variants again.</summary>
    public void Reset()
    {
        _random = new Random(_seed);
        _motions.Clear();
        _scheduled.Clear();
        _out.Clear();
        _lastVariant.Clear();
        _gate.Clear();
        _played.Clear();
        _tracks.Clear();
        _strikes.Clear();
        Stats.Clear();
    }

    /// <summary>True when the charter gives this event its own contact sound: the screen does not add the older one.</summary>
    public bool Covers(string eventKey) =>
        _charter.Enabled && Sound && Layer(eventKey, s => s.Impact) is { Count: > 0 };

    /// <summary>Reads one event of the step just run. Call <see cref="Update"/> after the last one.</summary>
    public void Observe(GameWorld world, GameEvent gameEvent)
    {
        if (!_charter.Enabled) return;
        float now = world.Time;
        switch (gameEvent)
        {
            case ActorHit hit:
                CancelActor(hit.Target);
                break;
            case ActorKnockedDown down:
                CancelActor(down.Target);
                break;
            case ActorWounded wounded:
                CancelActor(wounded.Target);
                break;
            case ActorKilled killed:
                CancelActor(killed.Victim);
                _tracks.Remove(killed.Victim);
                break;
            case StruggleExchange exchange:
                OnExchange(world, exchange, now);
                break;
            case StruggleEnded ended:
                CancelRhythm(ended.Attacker);
                CancelRhythm(ended.Defender);
                foreach (Actor other in _tracks.Keys.Where(a => _tracks[a].Defender == ended.Defender).ToList()) CancelRhythm(other);
                break;
            case CounterAttack counter when counter.Kind != CounterSettings.ReversalName:
                OnCounter(world, counter, now);
                break;
            case Reversed reversed:
                OnReversed(reversed, now);
                break;
            case ExecutionStrike strike when world.Ground is not null && !strike.Shot:
                OnExecution(strike, now);
                break;
        }
    }

    /// <summary>Ends what must end (interrupted or over) and releases the cues whose time has come.</summary>
    public void Update(GameWorld world)
    {
        float now = world.Time;
        for (int i = _motions.Count - 1; i >= 0; i--)
        {
            Active motion = _motions[i];
            if (now >= motion.End)
            {
                _motions.RemoveAt(i);
                continue;
            }

            if (!Holds(world, motion)) Cancel(motion);
        }

        foreach (Actor actor in _tracks.Keys.ToList())
        {
            Track track = _tracks[actor];
            if (!actor.IsAlive || world.Ground?.Struggles.Contains(track.Struggle) != true) _tracks.Remove(actor);
        }

        BreathAndEffort(world, now);

        _scheduled.Sort((a, b) => a.At.CompareTo(b.At));
        for (int i = 0; i < _scheduled.Count;)
        {
            Scheduled cue = _scheduled[i];
            if (cue.At > now + 1e-5f)
            {
                i++;
                continue;
            }

            _scheduled.RemoveAt(i);
            Emit(cue, now);
        }
    }

    /// <summary>What has to be played or drawn since the last call.</summary>
    public IReadOnlyList<FxCue> Drain()
    {
        FxCue[] cues = [.. _out];
        _out.Clear();
        return cues;
    }

    /// <summary>How <paramref name="actor"/> is drawn at <paramref name="time"/> (the world's clock): the sum of its sequences.</summary>
    public ActorFx Of(Actor actor, float time)
    {
        if (!_charter.Enabled || !Visual) return ActorFx.None;
        Vector2 offset = Vector2.Zero;
        float turn = 0f, scale = 1f;
        foreach (Active motion in _motions)
        {
            if (motion.Actor != actor) continue;
            float t = time - motion.Start;
            if (t < 0f || time >= motion.End) continue;
            (Vector2 o, float r, float s) = Shape(motion, t);
            offset += o;
            turn += r;
            scale *= s;
        }

        if (_tracks.TryGetValue(actor, out Track? track))
        {
            float tremble = _charter.Rhythm.Tremble * track.Intensity * Fade(time - track.Last, 0.6f);
            if (tremble > 0f) offset += new Vector2(MathF.Sin(time * 53f + actor.Id), MathF.Cos(time * 47f + actor.Id * 1.7f)) * tremble;
        }

        return offset == Vector2.Zero && turn == 0f && scale == 1f ? ActorFx.None : new ActorFx(offset, turn, scale);
    }

    // --- Events --------------------------------------------------------------------------------------------------

    private void OnExchange(GameWorld world, StruggleExchange exchange, float now)
    {
        if (world.Ground?.StruggleOf(exchange.Defender) is not { } struggle) return;
        Duo? duo = world.Ground.DuoOf(exchange.Defender);
        if (exchange.AttackerPressed)
        {
            foreach (Actor? attacker in new[] { struggle.Attacker, struggle.Assistant })
            {
                // Only the one(s) whose press the simulation counted at this very step.
                if (attacker?.Ground is not { } state || state.LastPressTime != now) continue;
                FxMotion kind = duo is not null && duo.Has(attacker) && duo.RoleOf(attacker) == DuoRole.Holder ? FxMotion.Hold : FxMotion.Jab;
                Press(attacker, exchange.Defender, struggle, kind, now, exchange.Gauge, attacking: true);
            }
        }

        if (exchange.DefenderPressed) Press(exchange.Defender, struggle.Attacker, struggle, FxMotion.Oppose, now, exchange.Gauge, attacking: false);
    }

    private void Press(Actor actor, Actor towards, Struggle struggle, FxMotion kind, float now, float gauge, bool attacking)
    {
        RhythmSettings rhythm = _charter.Rhythm;
        if (!_tracks.TryGetValue(actor, out Track? track) || track.Struggle != struggle)
            _tracks[actor] = track = new Track(struggle, struggle.Defender);
        // The rate of the counted presses, from the gap since the previous one (smoothed over two): it answers at once.
        if (track.Last > float.NegativeInfinity)
        {
            float instant = 1f / MathF.Max(now - track.Last, 1f / 30f);
            track.Rate = track.Rate > 0f ? 0.5f * (track.Rate + instant) : instant;
        }

        float rate = Math.Clamp(track.Rate / MathF.Max(0.1f, rhythm.RateFull), 0f, 1f);
        float progress = attacking ? gauge : 1f - gauge;
        track.Intensity = Math.Clamp((rhythm.Floor + (1f - rhythm.Floor) * rate) * (0.85f + 0.15f * progress), 0f, 1f);
        track.Last = now;
        track.Side = -track.Side;

        CancelRhythm(actor, keepTrack: true);
        Vector2 direction = Direction(actor, towards);
        Add(new Active(actor, kind, now, now + rhythm.Rise + rhythm.Settle, null)
        {
            Dir = direction,
            Sign = track.Side,
            Intensity = track.Intensity,
            Struggle = struggle,
        });

        bool player = actor.IsPlayer || towards.IsPlayer;
        if (rhythm.Scuffle.Count > 0 && Gate(actor, "scuffle", rhythm.ScuffleInterval, now))
            PlaySound(now, null, "rhythm.scuffle", rhythm.Scuffle, actor, rhythm.Volume * (0.6f + 0.4f * track.Intensity), player, priority: 1);
        List<string> grunts = attacking ? rhythm.Attack : rhythm.Defend;
        if (grunts.Count > 0 && _random.NextDouble() < track.Intensity && Gate(actor, "effort", rhythm.EffortInterval, now))
        {
            _gate[(actor, "breath")] = now;
            PlaySound(now, null, attacking ? "rhythm.attack" : "rhythm.defend", grunts, actor, rhythm.Volume, player, priority: 1);
        }
    }

    /// <summary>A breath now and then for whoever struggles without grunting.</summary>
    private void BreathAndEffort(GameWorld world, float now)
    {
        RhythmSettings rhythm = _charter.Rhythm;
        if (rhythm.Breath.Count == 0 || rhythm.BreathInterval <= 0f) return;
        foreach ((Actor actor, Track track) in _tracks)
        {
            if (now - track.Last > 1f) continue;
            if (!_gate.ContainsKey((actor, "breath"))) _gate[(actor, "breath")] = now;
            if (!Gate(actor, "breath", rhythm.BreathInterval, now)) continue;
            PlaySound(now, null, "rhythm.breath", rhythm.Breath, actor, rhythm.Volume * 0.7f, actor.IsPlayer, priority: 1);
        }
    }

    private void OnCounter(GameWorld world, CounterAttack counter, float now)
    {
        string key = $"counter.{counter.Kind}";
        IReadOnlyList<ImpactClass> chain = _charter.Chain(key);
        if (chain.Count == 0) return;
        ImpactClass impact = chain[0];
        ImpactEvent mapped = _charter.Events[key];
        Actor striker = counter.Defender, target = counter.Target;
        bool player = striker.IsPlayer || target.IsPlayer;

        // A pair thrown off at once: the second impact a little later, distinct.
        int index = _strikes.TryGetValue(striker, out var previous) && previous.Time == now ? previous.Count + 1 : 0;
        _strikes[striker] = (now, index);
        float delay = index * MathF.Max(0f, _charter.DuoStagger);

        CancelActor(target);
        Vector2 direction = Direction(striker, target);
        if (index == 0)
        {
            CancelActor(striker);
            Add(new Active(striker, FxMotion.Strike, now, now + impact.Accent + impact.Motion, impact) { Dir = direction, State = striker.State });
        }

        FxMotion? reaction = mapped.Reaction switch
        {
            ImpactEvent.Kneel => FxMotion.Kneel,
            ImpactEvent.Fly => FxMotion.Fly,
            ImpactEvent.Collapse => FxMotion.Collapse,
            ImpactEvent.None => null,
            _ => FxMotion.Recoil,
        };
        Active? owner = null;
        if (reaction is { } motion)
        {
            float end = motion switch
            {
                FxMotion.Fly => now + MathF.Max(impact.Fall, impact.Accent + impact.Motion) + impact.Settle,
                FxMotion.Collapse => now + MathF.Max(impact.Fall, impact.Accent + impact.Motion) + impact.Settle,
                _ => now + impact.Accent + impact.Motion,
            };
            owner = Add(new Active(target, motion, now, end, impact)
            {
                Dir = direction,
                Sign = _random.Next(2) == 0 ? -1f : 1f,
                State = target.State,
            });
        }

        // The low blow keeps its E2 feedback (impact and voice, ground.json "feedback"): the charter adds the rest.
        bool e2Cue = world.Ground?.Settings.Feedback.TryGetValue(key, out FeedbackCueSettings? e2) == true
                     && (e2!.Impact.Count > 0 || e2.Voice.Count > 0);
        float volume = impact.Volume;
        PlaySound(now, owner, $"{key}#motion", Layer(key, s => s.Motion), target, volume * 0.8f, player, 0);
        if (!e2Cue)
        {
            PlaySound(now + delay, owner, $"{key}#impact", Layer(key, s => s.Impact), target, volume, player, 0);
            PlaySound(now + delay + _charter.Audio.VoiceDelay, owner, $"{key}#reaction", Layer(key, s => s.Reaction), target, volume, player, 0);
        }
        if (impact.Flash > 0f) Schedule(now + delay, owner, new FxCue(FxKind.Flash, null, target, target.Position, direction, impact.Flash, player, 0));
        if (impact.Shake > 0f) Schedule(now + delay, owner, new FxCue(FxKind.Shake, null, target, target.Position, direction, impact.Shake, player, 0));
        if (impact.Fall > 0f && owner is not null)
        {
            float fall = now + impact.Fall;
            PlaySound(fall, owner, $"{key}#fall", Layer(key, s => s.Fall), target, volume, player, 0);
            if (impact.Dust > 0) Schedule(fall, owner, new FxCue(FxKind.Dust, null, target, target.Position, direction, impact.Dust, player, 0));
            if (impact.Shake > 0f) Schedule(fall, owner, new FxCue(FxKind.Shake, null, target, target.Position, direction, impact.Shake * 0.6f, player, 0));
        }
    }

    private void OnReversed(Reversed reversed, float now)
    {
        const string key = "counter.reversal";
        IReadOnlyList<ImpactClass> chain = _charter.Chain(key);
        if (chain.Count == 0) return;
        ImpactClass impact = chain[0];
        Actor winner = reversed.NewAttacker, loser = reversed.NewDefender;
        CancelActor(winner);
        CancelActor(loser);
        bool player = winner.IsPlayer || loser.IsPlayer;
        float end = now + MathF.Max(0.01f, impact.Motion);
        // The game swaps them at once: each is drawn from the other's place to its own, the rolled one turning over.
        float sign = _random.Next(2) == 0 ? -1f : 1f;
        Add(new Active(winner, FxMotion.Roll, now, end, impact) { Delta = loser.Position - winner.Position, State = winner.State, Sign = sign });
        Active owner = Add(new Active(loser, FxMotion.Roll, now, end, impact)
        {
            Delta = winner.Position - loser.Position,
            State = loser.State,
            Sign = sign,
            Rolled = true,
        });

        Vector2 direction = Direction(winner, loser);
        PlaySound(now, owner, $"{key}#motion", Layer(key, s => s.Motion), loser, impact.Volume, player, 0);
        PlaySound(now + _charter.Audio.VoiceDelay, owner, $"{key}#reaction", Layer(key, s => s.Reaction), loser, impact.Volume, player, 0);
        // The rolled body lands on its back at the end of the roll.
        float landing = now + (impact.Fall > 0f ? impact.Fall : impact.Motion);
        PlaySound(landing, owner, $"{key}#impact", Layer(key, s => s.Impact), loser, impact.Volume, player, 0);
        if (impact.Flash > 0f) Schedule(landing, owner, new FxCue(FxKind.Flash, null, loser, loser.Position, direction, impact.Flash, player, 0));
        if (impact.Shake > 0f) Schedule(landing, owner, new FxCue(FxKind.Shake, null, loser, loser.Position, direction, impact.Shake, player, 0));
        if (impact.Dust > 0) Schedule(landing, owner, new FxCue(FxKind.Dust, null, loser, loser.Position, direction, impact.Dust, player, 0));
    }

    private void OnExecution(ExecutionStrike strike, float now)
    {
        string key = strike.Final ? "execution.final" : "execution.strike";
        IReadOnlyList<ImpactClass> chain = _charter.Chain(key);
        if (chain.Count == 0) return;
        ImpactClass impact = chain[0];
        Actor striker = strike.Executioner, target = strike.Victim;
        bool player = striker.IsPlayer || target.IsPlayer;
        Vector2 direction = Direction(striker, target);
        CancelRhythm(striker);
        Active owner = Add(new Active(striker, FxMotion.Strike, now, now + impact.Accent + impact.Motion, impact) { Dir = direction, State = striker.State });
        PlaySound(now, owner, $"{key}#impact", Layer(key, s => s.Impact), target, impact.Volume, player, 0);
        if (impact.Shake > 0f) Schedule(now, owner, new FxCue(FxKind.Shake, null, target, target.Position, direction, impact.Shake, player, 0));
    }

    // --- Shapes ------------------------------------------------------------------------------------------------

    /// <summary>The offset, twist and scale a sequence gives its character <paramref name="t"/> seconds after its event.</summary>
    private (Vector2, float, float) Shape(Active m, float t)
    {
        RhythmSettings rhythm = _charter.Rhythm;
        ImpactClass c = m.Class ?? Fallback;
        switch (m.Kind)
        {
            case FxMotion.Strike:
                return (m.Dir * (c.Lunge * Hit(c, t)), 0f, 1f);
            case FxMotion.Recoil:
                return (m.Dir * (c.Recoil * Hit(c, t)), m.Sign * c.Turn * Hit(c, t), 1f);
            case FxMotion.Kneel:
                // The pain pose itself is drawn by the renderer; here the jolt of the blow and a short fold.
                return (m.Dir * (c.Recoil * Hit(c, t)), m.Sign * c.Turn * Hit(c, t), 1f - 0.06f * Hit(c, t));
            case FxMotion.Fly:
            {
                float flight = MathF.Max(c.Fall, 0.01f);
                if (t < flight)
                {
                    float u = t / flight;
                    // Explosive start, a whole number of turns so the body lands the way the game lays it.
                    float spin = m.Sign * MathF.Tau * MathF.Round(c.Spin) * EaseOut(u);
                    return (m.Dir * (c.Recoil * Hit(c, t)), spin, 1f + c.Lift * MathF.Sin(MathF.PI * u));
                }

                return (Vector2.Zero, 0f, 1f - c.Squash * Fade(t - flight, c.Settle));
            }
            case FxMotion.Collapse:
            {
                float fall = MathF.Max(c.Fall, 0.01f);
                float down = t < fall ? Smooth(t / fall) : 1f - Smooth((t - fall) / MathF.Max(0.01f, c.Settle));
                return (m.Dir * (c.Recoil * Hit(c, t)), m.Sign * c.Turn * (t < fall ? Smooth(t / fall) : 1f) * Fade(t - fall, c.Settle), 1f - c.Squash * down);
            }
            case FxMotion.Roll:
            {
                float u = Smooth(t / MathF.Max(0.01f, c.Motion));
                Vector2 offset = m.Delta * (1f - u);
                return m.Rolled
                    ? (offset, m.Sign * MathF.PI * MathF.Max(0f, c.Spin) * (1f - u), 1f)
                    : (offset, 0f, 1f - 0.08f * (1f - u));
            }
            case FxMotion.Jab:
                return (m.Dir * (rhythm.Jab * m.Intensity * Pulse(t)), 0f, 1f);
            case FxMotion.Hold:
                return (m.Dir * (rhythm.Hold * m.Intensity * Pulse(t)), 0f, 1f + 0.03f * m.Intensity * Pulse(t));
            case FxMotion.Oppose:
                return (m.Dir * (rhythm.Oppose * m.Intensity * Pulse(t)), m.Sign * rhythm.Twist * m.Intensity * Pulse(t), 1f);
        }

        return (Vector2.Zero, 0f, 1f);
    }

    /// <summary>1 from the contact to the end of the accent (the local hold), then back to 0 over the motion.</summary>
    internal static float Hit(ImpactClass c, float t)
    {
        if (t < 0f) return 0f;
        if (t <= c.Accent) return 1f;
        return 1f - Smooth((t - c.Accent) / MathF.Max(0.001f, c.Motion));
    }

    /// <summary>A press: up to full reach in the rise, back in the settle.</summary>
    private float Pulse(float t)
    {
        RhythmSettings rhythm = _charter.Rhythm;
        if (t < 0f) return 0f;
        if (t < rhythm.Rise) return Smooth(t / MathF.Max(0.001f, rhythm.Rise));
        return 1f - Smooth((t - rhythm.Rise) / MathF.Max(0.001f, rhythm.Settle));
    }

    private static readonly ImpactClass Fallback = new();

    // --- Interruptions -------------------------------------------------------------------------------------------

    /// <summary>A sequence goes on only while its character is alive and in the state it began in (or in its struggle).</summary>
    private static bool Holds(GameWorld world, Active m)
    {
        if (!m.Actor.IsAlive) return false;
        if (m.Struggle is { } struggle)
            return world.Ground?.Struggles.Contains(struggle) == true && (struggle.IsAttacker(m.Actor) || struggle.Defender == m.Actor);
        return m.Actor.State == m.State;
    }

    private Active Add(Active motion)
    {
        _motions.Add(motion);
        return motion;
    }

    private void Cancel(Active motion)
    {
        _motions.Remove(motion);
        _scheduled.RemoveAll(s => s.Owner == motion);
        Stats.Cancelled++;
    }

    /// <summary>Stops at once everything drawn on this character (and the cues that belong to it).</summary>
    private void CancelActor(Actor actor)
    {
        foreach (Active motion in _motions.Where(m => m.Actor == actor).ToList()) Cancel(motion);
    }

    private void CancelRhythm(Actor actor, bool keepTrack = false)
    {
        foreach (Active motion in _motions.Where(m => m.Actor == actor && m.Struggle is not null).ToList()) Cancel(motion);
        if (!keepTrack) _tracks.Remove(actor);
    }

    // --- Sounds and cues -----------------------------------------------------------------------------------------

    private void Schedule(float at, Active? owner, FxCue cue) => _scheduled.Add(new Scheduled(at, owner, cue));

    /// <summary>One sound of a layer at <paramref name="at"/>, its variant chosen when it plays. Nothing for an empty layer.</summary>
    private bool PlaySound(float at, Active? owner, string layer, List<string> variants, Actor actor, float volume, bool player, int priority)
    {
        if (variants.Count == 0) return false;
        _scheduled.Add(new Scheduled(at, owner, SoundCue(null, actor, volume, player, priority), layer, variants));
        return true;
    }

    private static FxCue SoundCue(string? id, Actor actor, float volume, bool player, int priority) =>
        new(FxKind.Sound, id, actor, actor.Position, Vector2.Zero, volume, player, priority);

    private void Emit(Scheduled scheduled, float now)
    {
        FxCue cue = scheduled.Cue;
        if (cue.Kind != FxKind.Sound)
        {
            if (Visual) _out.Add(cue);
            return;
        }

        if (!Sound) return;
        Stats.Requested++;
        ImpactAudioBudget budget = _charter.Audio;
        _played.RemoveAll(p => now - p.Time >= budget.Window - 1e-5f);
        int total = _played.Count, own = _played.Count(p => p.Actor == cue.Actor);
        int room = cue.Priority == 0 ? budget.MaxPerWindow : budget.MaxPerWindow - budget.Reserve;
        // The cap per character holds back the efforts and breaths; the few sounds of one impact are never split up.
        if (total >= room || (cue.Priority > 0 && own >= budget.MaxPerActor))
        {
            Stats.Dropped++;
            return;
        }

        // The variant is chosen only for a sound that plays: what is heard never repeats the same variant twice in a row.
        string? id = scheduled.Layer is { } layer ? Pick(layer, scheduled.Variants!) : cue.Sound;
        if (id is null) return;
        _played.Add((now, cue.Actor));
        Stats.Played++;
        Stats.MostInWindow = Math.Max(Stats.MostInWindow, _played.Count);
        _out.Add(cue with { Sound = id, Position = cue.Actor.Position });
    }

    /// <summary>True (and the gate rearmed) when this layer of this character last sounded at least <paramref name="interval"/> ago.</summary>
    private bool Gate(Actor actor, string layer, float interval, float now)
    {
        if (_gate.TryGetValue((actor, layer), out float last) && now - last < interval - 1e-5f) return false;
        _gate[(actor, layer)] = now;
        return true;
    }

    /// <summary>The variants of one layer for an event: the event's own, else the first class of its chain that has some.</summary>
    private List<string> Layer(string key, Func<CueSounds, List<string>> layer)
    {
        if (!_charter.Events.TryGetValue(key, out ImpactEvent? mapped)) return [];
        if (mapped.Sounds is { } own && layer(own) is { Count: > 0 } ownList) return ownList;
        foreach (ImpactClass c in _charter.Chain(key))
        {
            if (layer(c.Sounds) is { Count: > 0 } list) return list;
        }

        return [];
    }

    /// <summary>A variant other than the previous one of this layer (when there are two or more).</summary>
    private string? Pick(string layer, List<string> variants)
    {
        if (variants.Count == 0) return null;
        int previous = _lastVariant.TryGetValue(layer, out int p) ? p : -1;
        int index = _random.Next(variants.Count);
        if (variants.Count > 1 && index == previous) index = (index + 1 + _random.Next(variants.Count - 1)) % variants.Count;
        _lastVariant[layer] = index;
        return variants[index];
    }

    private static Vector2 Direction(Actor from, Actor to)
    {
        Vector2 d = to.Position - from.Position;
        return d.LengthSquared() > 1e-4f ? Vector2.Normalize(d) : new Vector2(MathF.Cos(from.Facing), MathF.Sin(from.Facing));
    }

    private static float Smooth(float t)
    {
        t = Math.Clamp(t, 0f, 1f);
        return t * t * (3f - 2f * t);
    }

    private static float EaseOut(float t)
    {
        t = Math.Clamp(t, 0f, 1f);
        return 1f - (1f - t) * (1f - t);
    }

    private static float Fade(float since, float duration) => since >= 0f && since < duration ? 1f - since / duration : 0f;

    private sealed class Active(Actor actor, FxMotion kind, float start, float end, ImpactClass? @class)
    {
        public Actor Actor { get; } = actor;
        public FxMotion Kind { get; } = kind;
        public float Start { get; } = start;
        public float End { get; } = end;
        public ImpactClass? Class { get; } = @class;
        public Vector2 Dir { get; init; }
        public Vector2 Delta { get; init; }
        public float Sign { get; init; } = 1f;
        public float Intensity { get; init; } = 1f;
        public ActorState State { get; init; }
        public Struggle? Struggle { get; init; }
        public bool Rolled { get; init; }
    }

    private readonly record struct Scheduled(float At, Active? Owner, FxCue Cue, string? Layer = null, List<string>? Variants = null);

    private sealed class Track(Struggle struggle, Actor defender)
    {
        public Struggle Struggle { get; } = struggle;
        public Actor Defender { get; } = defender;
        public float Rate { get; set; }
        public float Intensity { get; set; }
        public float Last { get; set; } = float.NegativeInfinity;
        public float Side { get; set; } = 1f;
    }
}
