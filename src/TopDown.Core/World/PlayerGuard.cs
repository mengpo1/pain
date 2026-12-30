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

    internal PlayerGuard(GameWorld world) => _world = world;

    public int BlocksLeft { get; private set; } = MaxBlocks;

    /// <summary>Up right now. Any action that leaves <see cref="ActorState.Active"/>, or a weapon in hand, lowers it.</summary>
    public bool IsRaised => _held && !_mustRelease && !_spent && _world.Player is { State: ActorState.Active, Weapon: null };

    /// <summary>Just broken: the player is open.</summary>
    public bool IsBroken => _breakLeft > 0f;

    internal void Update(bool held, float dt)
    {
        _held = held;
        if (!held) _mustRelease = false;
        _breakLeft = _breakLeft - dt <= TimerTolerance ? 0f : _breakLeft - dt;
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
