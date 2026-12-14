using System.Numerics;
using TopDown.Core.Ground;
using TopDown.Core.World;

namespace TopDown.Core.Presentation.Impacts;

/// <summary>
/// ACTION-03/E3: the player's stress on the floor (<see cref="StressSettings"/>), a presentation level read from the
/// world after each step. It never writes to the game and draws nothing at random: the same game gives the same
/// level, heartbeat and tremor. The screen plays <see cref="Beat"/>, draws the red edges with <see cref="Vignette"/>
/// and moves the whole image by <see cref="Tremor"/> (the aim stays where the game puts it).
/// </summary>
public sealed class StressMeter
{
    private readonly StressSettings _settings;
    private float _nextBeat = float.NaN;
    private float _lastBeat = float.NegativeInfinity;
    private float _kick;
    private Vector2 _kickDirection;
    private float _kickAt = float.NegativeInfinity;
    private int _beats;

    public StressMeter(StressSettings settings) => _settings = settings;

    public StressSettings Settings => _settings;

    /// <summary>0 (calm) to 1 (under the final blow).</summary>
    public float Level { get; private set; }

    /// <summary>What the game situation asks for now (the level follows it at <see cref="StressSettings.Rise"/>/<see cref="StressSettings.Fall"/>).</summary>
    public float Target { get; private set; }

    /// <summary>
    /// ACTION-03/E4: the danger, 0 to 1 (<see cref="StressSettings.DangerFrom"/>…): how close the pinned player is to losing
    /// the struggle. It drives the red that grows toward a faint; it follows its target at a limited speed both ways.
    /// </summary>
    public float Danger { get; private set; }

    /// <summary>What the struggle asks of the danger now.</summary>
    public float DangerTarget { get; private set; }

    /// <summary>True at the step a heartbeat sounds (then cleared at the next update).</summary>
    public bool Beat { get; private set; }

    /// <summary>Heartbeats so far (alternates the variants without random draws).</summary>
    public int Beats => _beats;

    public void Reset()
    {
        Level = Target = 0f;
        Danger = DangerTarget = 0f;
        Beat = false;
        _nextBeat = float.NaN;
        _lastBeat = float.NegativeInfinity;
        _kick = 0f;
        _kickAt = float.NegativeInfinity;
        _beats = 0;
    }

    /// <summary>Reads the world after a step of <paramref name="dt"/> seconds.</summary>
    public void Update(GameWorld world, float dt)
    {
        Beat = false;
        if (!_settings.Enabled) return;
        Target = TargetOf(world);
        float rate = Target > Level ? _settings.Rise : _settings.Fall;
        Level = Target > Level ? MathF.Min(Target, Level + rate * dt) : MathF.Max(Target, Level - rate * dt);
        DangerTarget = DangerOf(world);
        Danger = DangerTarget > Danger
            ? MathF.Min(DangerTarget, Danger + _settings.DangerRise * dt)
            : MathF.Max(DangerTarget, Danger - _settings.DangerFall * dt);

        float now = world.Time;
        if (Level < _settings.Threshold || !world.Player.IsAlive)
        {
            _nextBeat = float.NaN;
            return;
        }

        float u = Math.Clamp((Level - _settings.Threshold) / MathF.Max(1e-3f, 1f - _settings.Threshold), 0f, 1f);
        float interval = _settings.SlowBeat + (_settings.FastBeat - _settings.SlowBeat) * u;
        if (float.IsNaN(_nextBeat)) _nextBeat = now;
        // A quicker heart takes effect at once (never waits a slow interval out).
        _nextBeat = MathF.Min(_nextBeat, _lastBeat + interval);
        if (now + 1e-5f < _nextBeat) return;
        Beat = true;
        _beats++;
        _lastBeat = now;
        _nextBeat = now + interval;
    }

    /// <summary>A blow the player takes or gives: the whole image kicks along <paramref name="direction"/>.</summary>
    public void Kick(Vector2 direction, float amount, float now)
    {
        if (!_settings.Enabled) return;
        _kick = MathF.Max(_kick * Decay(now), Math.Clamp(amount, 0f, 1f) * _settings.Kick);
        _kickDirection = direction.LengthSquared() > 1e-6f ? Vector2.Normalize(direction) : Vector2.UnitX;
        _kickAt = now;
    }

    /// <summary>
    /// The red edges' opacity at <paramref name="time"/>: the level, swelling just after each beat (E3), plus, with E4, a
    /// steady deepening with the danger, scaled by <paramref name="red"/> (the player's "stress red" setting, 0 to 1).
    /// </summary>
    public float Vignette(float time, float red = 1f)
    {
        if (!_settings.Enabled) return 0f;
        float since = time - _lastBeat;
        float pulse = since >= 0f && since < 0.35f ? 1f - since / 0.35f : 0f;
        return Math.Clamp(_settings.Vignette * Level * (0.6f + 0.4f * pulse) + _settings.Deepen * Danger * Red(red), 0f, 1f);
    }

    /// <summary>ACTION-03/E4: how much of the clear middle the red edges take now (0 = E3's edges; the stress off, the danger stays 0).</summary>
    public float Spread(float red = 1f) => Math.Clamp(_settings.Spread * Danger * Red(red), 0f, 0.7f);

    /// <summary>ACTION-03/E4: opacity of the dark red veil over the whole picture now (none below <see cref="StressSettings.VeilFrom"/>).</summary>
    public float Veil(float red = 1f)
    {
        float u = Math.Clamp((Danger - _settings.VeilFrom) / MathF.Max(1e-3f, 1f - _settings.VeilFrom), 0f, 1f);
        // Smooth start: the veil comes in without a visible threshold.
        return Math.Clamp(_settings.Veil * u * u * (3f - 2f * u) * Red(red), 0f, 0.6f);
    }

    private static float Red(float red) => Math.Clamp(red, 0f, 1f);

    /// <summary>How far to move the whole image at <paramref name="time"/> (screen pixels): a tremor with the level, plus the kick.</summary>
    public Vector2 Tremor(float time)
    {
        float amount = _settings.Tremor * Level * Level;
        Vector2 tremor = new Vector2(MathF.Sin(time * 71f) + 0.5f * MathF.Sin(time * 133f + 1.1f),
                                     MathF.Cos(time * 63f + 0.4f) + 0.5f * MathF.Sin(time * 117f)) * (amount / 1.5f);
        float kick = _kick * Decay(time);
        if (kick > 0.05f) tremor += _kickDirection * (kick * MathF.Cos((time - _kickAt) * 60f));
        return tremor;
    }

    private float Decay(float time) => time < _kickAt ? 1f : MathF.Exp(-_settings.KickDecay * (time - _kickAt));

    private float DangerOf(GameWorld world)
    {
        // Dead, the player is in no struggle and under no blow: the danger goes back to 0.
        Actor player = world.Player;
        Struggle? struggle = world.Ground?.StruggleOf(player);
        if (player.State == ActorState.BeingExecuted && struggle is null) return _settings.DangerExecuted;
        if (struggle is null || struggle.Defender != player) return 0f;
        float gauge = Math.Clamp(struggle.Gauge, 0f, 1f);
        float share = Math.Clamp((gauge - _settings.DangerFrom) / MathF.Max(1e-3f, 1f - _settings.DangerFrom), 0f, 1f);
        return Math.Clamp(share + (struggle.Assistant is not null ? _settings.DangerPair * gauge : 0f), 0f, 1f);
    }

    private float TargetOf(GameWorld world)
    {
        Actor player = world.Player;
        if (!player.IsAlive) return 0f;
        float target = 0f;
        if (player.State == ActorState.BeingExecuted && world.Ground?.StruggleOf(player) is null) target = _settings.Executed;
        else if (world.Ground?.StruggleOf(player) is { } struggle && struggle.Defender == player)
            target = _settings.Pinned + _settings.Gauge * Math.Clamp(struggle.Gauge, 0f, 1f) + (struggle.Assistant is not null ? _settings.Pair : 0f);
        else if (player.IsDown) target = _settings.Down;

        float max = MathF.Max(1f, player.Definition.Health);
        float health = Math.Clamp(player.Health / max, 0f, 1f);
        if (health < 0.5f) target += _settings.Hurt * (1f - health / 0.5f);
        return Math.Clamp(target, 0f, 1f);
    }
}
