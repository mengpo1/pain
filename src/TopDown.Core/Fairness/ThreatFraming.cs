using System.Numerics;
using TopDown.Core.Definitions;
using TopDown.Core.Geometry;
using TopDown.Core.World;

namespace TopDown.Core.Fairness;

/// <summary>
/// Variant D of the framing experiment (ACTION-02/E1): the view widens only to show the armed threats the
/// player sees directly, and narrows again when none is left far away.
/// <para>
/// A threat is a living actor hostile to the player, holding a firearm with rounds left, whose body the walls,
/// closed doors and opaque props let the player see (<see cref="Blocking.Vision"/>, the same test as the eyes of
/// the guards and the thermal camera: glass lets it through), whatever the camera, the mouse or the way the
/// threat faces. It counts within the distance it could shoot from (see <see cref="ThreatFramingSettings.Reach"/>).
/// </para>
/// <para>
/// It is an observer: it reads the world after each step and writes nothing to it, draws no random number,
/// and nothing in the simulation reads it back, so a run plays the same with or without it. The view at rest
/// (<see cref="RestHalfSize"/>) is the camera's own, given by whoever draws; the result is a scale applied to it
/// (1: as variant A).
/// </para>
/// </summary>
public sealed class ThreatFraming
{
    /// <summary>What hides a body from the player's eyes: walls, closed doors and props that block vision; not glass.</summary>
    private const Blocking Sight = Blocking.Vision;

    private readonly GameWorld _world;
    private readonly ThreatFramingSettings _settings;
    private readonly Dictionary<Actor, Seen> _seen = new();
    private readonly List<Actor> _forget = new();
    private readonly List<Threat> _threats = new();

    /// <summary>
    /// INTEGRATION-01/E1 (residual R1 (b) of #32): a threat was let go this step because it went out of sight. With no
    /// hold (holdTime 0) it is not among the threats any more, yet it must not carry the view on either.
    /// </summary>
    private bool _lostFromSight;
    private float _velocity;

    /// <summary>What is kept of a threat once seen: where, and for how long it has been out of sight.</summary>
    private sealed class Seen
    {
        public Vector2 Position;
        public float HiddenFor;
        public bool Visible;
        /// <summary>The largest scale it may still hold while hidden: the view reached when it was lost.</summary>
        public float HeldScale;
    }

    /// <summary>A threat that counts this step: seen now, or seen a moment ago and held.</summary>
    public readonly record struct Threat(Actor Actor, Vector2 Position, bool Visible, float Scale);

    internal ThreatFraming(GameWorld world, ThreatFramingSettings settings, Vector2 restHalfSize)
    {
        _world = world;
        _settings = settings;
        RestHalfSize = restHalfSize;
    }

    /// <summary>
    /// Half the width and height of the view at rest, in world units: the camera of variant A, as drawn. Set by
    /// whoever draws (the window and the pixel-art rounding decide it); tests set it themselves.
    /// </summary>
    public Vector2 RestHalfSize { get; set; }

    /// <summary>Scale of the view now (1: at rest, 2: twice as wide and high).</summary>
    public float Scale { get; private set; } = 1f;

    /// <summary>Scale one step earlier (to draw between two steps).</summary>
    public float PreviousScale { get; private set; } = 1f;

    /// <summary>Scale the view moves to (after the hysteresis).</summary>
    public float Goal { get; private set; } = 1f;

    /// <summary>Scale the threats ask for this step, before the hysteresis (1: none far enough).</summary>
    public float Demand { get; private set; } = 1f;

    /// <summary>Largest scale allowed, from <see cref="ThreatFramingSettings.MaxViewHeight"/>.</summary>
    public float MaxScale => MathF.Max(1f, _settings.MaxViewHeight / MathF.Max(1f, 2f * RestHalfSize.Y));

    /// <summary>Threats that count this step (seen, or held after a short loss of sight).</summary>
    public IReadOnlyList<Threat> Threats => _threats;

    /// <summary>Half the width and height of the view now, in world units.</summary>
    public Vector2 HalfSize => RestHalfSize * Scale;

    /// <summary>
    /// How far the camera centre may stray from the player, per axis, so that every threat (margin included)
    /// stays in a view of <paramref name="halfSize"/>: the lean toward the cursor is kept within these bounds.
    /// Null when no threat counts. When the threats do not fit, both bounds are their middle.
    /// </summary>
    public (Vector2 Min, Vector2 Max)? CentreBounds(Vector2 halfSize)
    {
        if (_threats.Count == 0 || _world.Player is not { } player) return null;
        float margin = _settings.Margin;
        Vector2 low = new(float.PositiveInfinity), high = new(float.NegativeInfinity);
        foreach (Threat threat in _threats)
        {
            Vector2 offset = threat.Position - player.Position;
            low = Vector2.Min(low, offset);
            high = Vector2.Max(high, offset);
        }

        // Centre c is fine when high + margin <= c + half and low - margin >= c - half. When the threats do not
        // fit (view at its widest, or still widening) the centre goes halfway between, on that axis.
        Vector2 min = high + new Vector2(margin) - halfSize;
        Vector2 max = low - new Vector2(margin) + halfSize;
        if (min.X > max.X) min.X = max.X = (min.X + max.X) * 0.5f;
        if (min.Y > max.Y) min.Y = max.Y = (min.Y + max.Y) * 0.5f;
        return (min, max);
    }

    /// <summary>True if <paramref name="actor"/> is a threat that may widen the view, line of sight aside.</summary>
    public bool IsArmedThreat(Actor actor)
    {
        if (actor.IsPlayer || !actor.IsAlive || _world.Player is not { } player || !actor.IsHostileTo(player)) return false;
        return actor.Weapon is { Definition.IsFirearm: true, IsEmpty: false };
    }

    /// <summary>How far <paramref name="actor"/> may stand and still count, centre to centre.</summary>
    public float ReachOf(Actor actor)
    {
        float weapon = actor.Weapon?.Definition.Range ?? 0f;
        float reach = _settings.Reach switch
        {
            ThreatReach.Weapon => weapon,
            ThreatReach.Engagement => actor.Brain is { } brain ? MathF.Min(weapon, brain.VisionRange) : weapon,
            _ => float.PositiveInfinity,
        };
        return reach + (_world.Player?.Radius ?? 0f);
    }

    /// <summary>
    /// True if the player sees the body of <paramref name="actor"/>: its centre or one of its two sides, from the
    /// player's centre, through nothing that blocks vision.
    /// </summary>
    public bool PlayerSees(Actor actor)
    {
        if (_world.Player is not { } player) return false;
        Vector2 from = player.Position, to = actor.Position;
        if (_world.Physics.HasLineOfSight(from, to, Sight)) return true;
        if (!_settings.BodySides) return false;
        Vector2 direction = to - from;
        if (direction.LengthSquared() < 0.0001f) return true;
        Vector2 side = Vector2.Normalize(new Vector2(-direction.Y, direction.X)) * actor.Radius * 0.9f;
        return _world.Physics.HasLineOfSight(from, to + side, Sight)
            || _world.Physics.HasLineOfSight(from, to - side, Sight);
    }

    /// <summary>Scale that shows a body at <paramref name="offset"/> from the player, margin included.</summary>
    public float ScaleFor(Vector2 offset)
    {
        Vector2 half = Vector2.Max(RestHalfSize, new Vector2(1f));
        float margin = _settings.Margin;
        return MathF.Max(1f, MathF.Max((MathF.Abs(offset.X) + margin) / half.X, (MathF.Abs(offset.Y) + margin) / half.Y));
    }

    /// <summary>Advances by <paramref name="dt"/>, after the step: looks for threats, then moves the view.</summary>
    internal void Update(float dt)
    {
        PreviousScale = Scale;
        _threats.Clear();
        _lostFromSight = false;
        if (_world.Player is { IsAlive: true } player) Look(player, dt);
        else _seen.Clear();

        float demand = 1f;
        foreach (Threat threat in _threats) demand = MathF.Max(demand, threat.Scale);
        Demand = MathF.Min(demand, MaxScale);

        // Hysteresis: the goal follows the demand up at once, and down only once it has dropped by more than a band
        // (then all the way), so that small moves near a threshold do not make the view breathe. Without any
        // threat far enough it goes back to rest.
        float band = _settings.Hysteresis / MathF.Max(1f, RestHalfSize.Y);
        if (_threats.Count == 0 || Demand <= 1f || Demand > Goal || Demand < Goal - band) Goal = Demand;
        // A goal the band keeps above the demand never widens the view while a threat is out of sight: the view may
        // keep its width, not grow toward a goal that only a hidden threat explained.
        // The same the step a threat is let go out of sight (at once without a hold): the band never carries the view on
        // toward a goal that only that threat explained.
        else if (_lostFromSight || _threats.Exists(t => !t.Visible)) Goal = MathF.Max(Demand, MathF.Min(Goal, Scale));

        Follow(dt);
    }

    private void Look(Actor player, float dt)
    {
        foreach (Actor actor in _world.Actors)
        {
            if (actor.IsPlayer) continue;
            bool armed = IsArmedThreat(actor) && Vector2.Distance(actor.Position, player.Position) <= ReachOf(actor);
            bool visible = PlayerSees(actor);
            if (armed && visible)
            {
                Seen seen = _seen.TryGetValue(actor, out Seen? known) ? known : _seen[actor] = new Seen();
                seen.Position = actor.Position;
                seen.HiddenFor = 0f;
                seen.Visible = true;
                _threats.Add(new Threat(actor, actor.Position, true, ScaleFor(actor.Position - player.Position)));
                continue;
            }

            if (!_seen.TryGetValue(actor, out Seen? held)) continue;
            // In sight but no longer a threat (dead, disarmed, out of reach): it lets go at once. Out of sight, what
            // was seen holds the view for a moment, at most as wide as it was then, and never widens it.
            if (visible || held.HiddenFor + dt > _settings.HoldTime || _settings.HoldTime <= 0f)
            {
                _forget.Add(actor);
                if (!visible) _lostFromSight = true;
                continue;
            }

            if (held.Visible)
            {
                held.Visible = false;
                held.HeldScale = Scale;
            }

            held.HiddenFor += dt;
            float scale = MathF.Min(ScaleFor(held.Position - player.Position), held.HeldScale);
            _threats.Add(new Threat(actor, held.Position, false, scale));
        }

        foreach (Actor actor in _forget) _seen.Remove(actor);
        _forget.Clear();
    }

    /// <summary>
    /// Moves the scale toward the goal as a critically damped spring, in zoom (1 / scale) so that the image
    /// grows at an even pace: it starts gently, never overshoots, and reaches 98 % of a change (in zoom) in
    /// <see cref="ThreatFramingSettings.WidenTime"/> (wider) or <see cref="ThreatFramingSettings.NarrowTime"/>.
    /// </summary>
    private void Follow(float dt)
    {
        float zoom = 1f / Scale, target = 1f / Goal;
        float time = target < zoom ? _settings.WidenTime : _settings.NarrowTime;
        if (time <= 0f)
        {
            Scale = Goal;
            _velocity = 0f;
            return;
        }

        // x(t) = (1 + w t) e^(-w t) is at 2 % for w t = 5.83.
        float omega = 5.834f / time;
        float offset = zoom - target;
        // A goal that changed under a moving view: the view never carries on away from it (a hidden threat must not
        // widen it a little further), it starts again from rest toward the new goal.
        if (_velocity * offset >= 0f) _velocity = 0f;
        float decay = Geo.Exp(-omega * dt);
        float temp = (_velocity + omega * offset) * dt;
        _velocity = (_velocity - omega * temp) * decay;
        float next = (offset + temp) * decay;
        // Nor does it go past the goal.
        if (next * offset < 0f || (MathF.Abs(next) < 0.0005f && MathF.Abs(_velocity) < 0.01f))
        {
            next = 0f;
            _velocity = 0f;
        }

        offset = next;

        Scale = 1f / (target + offset);
    }
}
