using System.Numerics;
using TopDown.Core.Geometry;

namespace TopDown.Core.World;

/// <summary>
/// ACTION-04/E3c-E1: the bare-handed guard of the player, only with <see cref="Definitions.PunchSettings.Guard"/>. It absorbs
/// ordinary hostile punches coming from the front; the third one breaks it. Its state is separate from the balance.
/// </summary>
public sealed class PlayerGuard
{
    /// <summary>Punches blocked before the one that breaks the guard.</summary>
    public const int MaxBlocks = 2;

    /// <summary>Share of the walking speed kept while guarding.</summary>
    public const float MoveFactor = 0.5f;

    /// <summary>How long the player is open after a break (seconds).</summary>
    public const float BreakDuration = 0.3f;

    /// <summary>Continuous time without guarding or being hit that restores the blocks (seconds).</summary>
    public const float RecoveryDelay = 1f;

    /// <summary>E3c-E2: how long a parried attacker staggers (seconds).</summary>
    public const float ParryStagger = 0.35f;

    /// <summary>E3c-E2: shortest time between the starts of two parry windows, missed ones included (seconds).</summary>
    public const float ParryInterval = 0.5f;

    /// <summary>How long a successful parry is shown (seconds).</summary>
    private const float ParryShown = 0.25f;

    /// <summary>Shove of a blocked punch, as a share of its knockback.</summary>
    private const float Recoil = 0.15f;

    /// <summary>Cosine of the 60 degree half arc.</summary>
    private const float HalfArcCosine = 0.5f;
    private const float ArcTolerance = 1e-4f;
    private const float TimerTolerance = 1e-4f;

    private readonly GameWorld _world;
    private bool _held;
    private bool _mustRelease;
    /// <summary>Broken and not recovered yet: without this, tapping the key would absorb one punch per tap.</summary>
    private bool _spent;
    private float _breakLeft;
    private float _rest;
    private readonly float _parryWindow;
    private float _parryLeft;
    private float _parryCooldown;

    internal PlayerGuard(GameWorld world)
    {
        _world = world;
        _parryWindow = world.Definitions.Punches?.ParryWindow ?? 0f;
    }

    /// <summary>World time of the last successful parry (negative infinity before the first).</summary>
    public float LastParryTime { get; private set; } = float.NegativeInfinity;

    /// <summary>A parry has just succeeded (for the display, whatever the player does next).</summary>
    public bool JustParried => _world.Time - LastParryTime < ParryShown;

    /// <summary>Closes the parry window (pause). The guard itself and the time before the next window are untouched.</summary>
    public void CancelParry() => _parryLeft = 0f;

    private static float Countdown(float timer, float dt) => timer - dt <= TimerTolerance ? 0f : timer - dt;

    public int BlocksLeft { get; private set; } = MaxBlocks;

    /// <summary>Up right now. Any action that leaves <see cref="ActorState.Active"/>, or a weapon in hand, lowers it.</summary>
    public bool IsRaised => _held && !_mustRelease && !_spent && _world.Player is { State: ActorState.Active, Weapon: null };

    /// <summary>Just broken: the player is open.</summary>
    public bool IsBroken => _breakLeft > 0f;

    internal void Update(bool held, bool pressed, float dt)
    {
        // A press only counts after a release, and only on its own step: nothing is kept for later.
        bool freshPress = pressed && held && !_held;
        _held = held;
        if (!held) _mustRelease = false;
        _breakLeft = Countdown(_breakLeft, dt);
        _parryLeft = Countdown(_parryLeft, dt);
        _parryCooldown = Countdown(_parryCooldown, dt);
        if (!IsRaised)
        {
            _parryLeft = 0f;
        }
        else if (freshPress && _parryWindow > 0f && _parryCooldown <= 0f)
        {
            _parryLeft = _parryWindow;
            _parryCooldown = ParryInterval;
        }

        if (IsRaised)
        {
            _rest = 0f;
            return;
        }

        _rest += dt;
        if (_rest < RecoveryDelay - TimerTolerance) return;
        BlocksLeft = MaxBlocks;
        _spent = false;
    }

    /// <summary>True when the guard absorbs this hit entirely. Any hit on the player restarts the recovery.</summary>
    internal bool TryBlock(Actor target, in Hit hit)
    {
        if (!target.IsPlayer) return false;
        _rest = 0f;
        if (!IsRaised || hit is not { Knockdown: true, Method: HitMethod.Melee, DamageType: StrikeValues.PunchType, Source: { Weapon: null } source }) return false;
        if (source.State == ActorState.Leaping || !source.IsHostileTo(target) || !IsInFront(target, source)) return false;

        if (_parryLeft > 0f)
        {
            // One parry per window: a second punch of the same step meets the ordinary guard.
            _parryLeft = 0f;
            LastParryTime = _world.Time;
            source.Stagger(ParryStagger);
            return true;
        }

        target.Velocity += hit.Direction * hit.Knockback * Recoil;
        if (BlocksLeft > 0)
        {
            BlocksLeft--;
            return true;
        }

        _mustRelease = true;
        _spent = true;
        _breakLeft = BreakDuration;
        // The daze of a punch, not an opening for an execution or a direct fall; the balance is untouched.
        target.Stagger(BreakDuration);
        return true;
    }

    private static bool IsInFront(Actor target, Actor source)
    {
        Vector2 toSource = source.Position - target.Position;
        float distance = toSource.Length();
        // Use double precision rounded to float for the guard arc on every platform (see #50).
        var facing = new Vector2((float)Math.Cos(target.Facing), (float)Math.Sin(target.Facing));
        return distance > Geo.Epsilon && Vector2.Dot(facing, toSource) >= (HalfArcCosine - ArcTolerance) * distance;
    }
}
