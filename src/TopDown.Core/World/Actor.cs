using System.Numerics;
using TopDown.Core.Ai;
using TopDown.Core.Definitions;

namespace TopDown.Core.World;

public enum ActorState
{
    /// <summary>Free to move and fight.</summary>
    Active,
    /// <summary>Swinging a melee weapon; can still move.</summary>
    Attacking,
    /// <summary>Dazed on its feet: cannot act for a moment.</summary>
    Stunned,
    /// <summary>On the floor, alive, will get up after a delay.</summary>
    KnockedDown,
    /// <summary>Getting back up; still vulnerable.</summary>
    GettingUp,
    /// <summary>Finishing off a target.</summary>
    Executing,
    /// <summary>Pinned by an executioner: reserved, cannot get up.</summary>
    BeingExecuted,
    /// <summary>Badly hurt on the floor: crawls, never gets up, waits to be finished off.</summary>
    Wounded,
    /// <summary>Leap attack in progress (crouch, jump, landing; see <see cref="Actor.LeapPhase"/>).</summary>
    Leaping,
    /// <summary>Final: never acts or gets up again.</summary>
    Dead,
}

public enum LeapPhase
{
    None,
    /// <summary>Gathering itself: the warning.</summary>
    Crouch,
    /// <summary>In the air, moving fast in a straight line.</summary>
    Airborne,
    /// <summary>Landed: catching its balance, vulnerable.</summary>
    Landing,
}

/// <summary>
/// A character: the player or an enemy. Both share the same rules; only the controller differs
/// (player commands or an <see cref="EnemyBrain"/>). State changes go through methods that keep
/// the state machine consistent (a dead actor cannot attack, a knocked-down one cannot move…).
/// </summary>
public sealed class Actor
{
    internal Actor(int id, ActorDefinition definition, bool isPlayer, Vector2 position, float facing)
    {
        Id = id;
        Definition = definition;
        IsPlayer = isPlayer;
        Position = position;
        PreviousPosition = position;
        Facing = facing;
        PreviousFacing = facing;
        Health = definition.Health;
        Stamina = definition.Stamina?.Max ?? 0f;
    }

    public int Id { get; }
    public ActorDefinition Definition { get; }
    public bool IsPlayer { get; }
    public string Faction => Definition.Faction;

    /// <summary>
    /// ACTION-04/E1: the values the difficulty level of the world changes for this character, resolved once when it
    /// appeared. Null (the definitions read as before) for the player, for any character not hostile to it, and whenever
    /// the level is neutral or absent.
    /// </summary>
    public Difficulty.ActorTuning? Tuning { get; internal set; }

    /// <summary>
    /// ACTION-04/E3a: its floor values with its combat style, before any difficulty (<see cref="Difficulty.CombatStyle"/>).
    /// Null without a style, which is every character until ACTION-05: the settings are read as they are.
    /// </summary>
    public Ground.ActorGroundValues? StyledGround { get; internal set; }

    /// <summary>
    /// ACTION-04/E3b: the effective punch values, individual → style → difficulty (D9), resolved once when it appeared. The
    /// only place the rule reads them from, for every character: it never asks who or what one is. Standard, and never read,
    /// without a <c>punches.json</c>.
    /// </summary>
    public StrikeValues Strike { get; internal set; } = StrikeValues.Standard;

    /// <summary>
    /// ACTION-04/E3b R1: the share of its own speed it keeps when a punch reaches it on its feet
    /// (<see cref="PunchSettings.SpeedKept"/>), resolved once when it appeared. 1: not braked, which is everybody without
    /// that setting, whoever is neither the player nor hostile to it, and the characters no blow floors.
    /// </summary>
    public float PunchSpeedKept { get; internal set; } = 1f;

    /// <summary>
    /// ACTION-04/E3b R3: how long it staggers under a punch it takes standing (<see cref="PunchSettings.StaggerOf"/>), before the
    /// style of who throws it. Never read without a <c>punches.json</c>.
    /// </summary>
    public float PunchStagger { get; internal set; }

    /// <summary>ACTION-04/E3b R3: how long whoever punches it without flooring it holds its next blow (<see cref="PunchSettings.RespiteOf"/>).</summary>
    public float PunchRespite { get; internal set; }

    public float Radius => Definition.Radius;

    /// <summary>Name given in the level file (for triggers), if any.</summary>
    public string? LevelId { get; internal set; }
    public string? Tag { get; internal set; }

    public Vector2 Position { get; internal set; }
    public Vector2 PreviousPosition { get; internal set; }
    public Vector2 Velocity { get; internal set; }

    /// <summary>Orientation in radians (0 = +X, clockwise on screen because Y points down).</summary>
    public float Facing { get; internal set; }
    public float PreviousFacing { get; internal set; }

    /// <summary>Wanted movement direction, length ≤ 1, set by the controller each step.</summary>
    public Vector2 MoveIntent { get; internal set; }

    /// <summary>Speed matching <see cref="MoveIntent"/>.</summary>
    public float MoveSpeed { get; internal set; }

    public float SpeedMultiplier { get; internal set; } = 1f;
    public float Health { get; internal set; }

    public ActorState State { get; private set; } = ActorState.Active;

    /// <summary>Time left in the current timed state.</summary>
    public float StateTimer { get; private set; }

    public WeaponInstance? Weapon { get; internal set; }
    public float AttackCooldown { get; internal set; }

    /// <summary>Melee attack in progress, if any.</summary>
    public WeaponDefinition? CurrentAttack { get; private set; }
    public float AttackElapsed { get; private set; }
    public bool AttackResolved { get; internal set; }

    /// <summary>ACTION-04/E3b: what the last punches took from its balance (0 = whole; see <see cref="TakePunch"/>).</summary>
    public float BalanceLost { get; private set; }
    private float _lastPunchTime = float.NegativeInfinity;

    /// <summary>
    /// Dazed by a punch it took standing, and by nothing else: this daze is the reaction to the punch, not an opening: the next
    /// hit does not floor it for that (<see cref="CombatRules.HitOnStunnedKnocksDown"/>), nobody finishes it off standing
    /// (<see cref="ExecutionRules.AllowOnStunned"/>), and a door still floors it.
    /// </summary>
    public bool IsStaggered => State == ActorState.Stunned && _staggered;
    private bool _staggered;

    /// <summary>World time of the last hit that did damage, and its damage type (for animations).</summary>
    public float LastHurtTime { get; internal set; } = float.NegativeInfinity;
    public string? LastDamageType { get; internal set; }

    /// <summary>Was already on the floor when it died (its death is not a fall).</summary>
    public bool DiedOnTheFloor { get; private set; }

    /// <summary>World time of the last attack (for animations).</summary>
    public float LastAttackTime { get; internal set; } = float.NegativeInfinity;

    /// <summary>Time spent in the current state (animations).</summary>
    public float StateElapsed { get; private set; }

    /// <summary>Number of melee attacks started (alternates the swing side).</summary>
    public int AttackCount { get; private set; }

    // --- Execution, executioner side ---
    public Actor? ExecutionTarget { get; private set; }
    public WeaponDefinition? ExecutionWeapon { get; private set; }
    public float ExecutionElapsed { get; private set; }
    public int ExecutionStrikesDone { get; internal set; }
    /// <summary>Blows this execution needs (the weapon's, or its variant against this victim).</summary>
    public int ExecutionStrikesNeeded { get; private set; } = 1;
    public ExecutionAnimation ExecutionAnimation { get; private set; }
    /// <summary>Side of the victim the executioner stands on (+1 its right, -1 its left).</summary>
    public int ExecutionSide { get; private set; } = 1;
    /// <summary>Earliest time (in <see cref="ExecutionElapsed"/>) of the next blow.</summary>
    public float NextStrikeAt { get; internal set; }
    /// <summary>Time (in <see cref="ExecutionElapsed"/>) of the last blow, 0 before the first.</summary>
    public float LastStrikeAt { get; internal set; }
    /// <summary>The player pressed attack during the execution: deliver the next blow.</summary>
    internal bool StrikeRequested { get; set; }
    /// <summary>Final blow delivered; waiting for the recovery to end.</summary>
    public bool ExecutionFinished { get; private set; }
    private float _recoveryLeft;

    /// <summary>
    /// ACTION-04/E3b R4: the press that started this execution carries it through: no struggle, no further press, and the
    /// player may let go before the final blow (<see cref="Ground.GroundSystem.MayExecuteAlone"/>). Decided once, at that press.
    /// </summary>
    public bool ExecutesAlone { get; internal set; }

    /// <summary>
    /// ACTION-03/E1: the other attacker of a two-person execution (both ways), if any. The one the victim names
    /// as its <see cref="Executioner"/> leads; the other one assists. Only the floor rules of a pack set it.
    /// </summary>
    public Actor? ExecutionPartner { get; private set; }

    /// <summary>Assists the execution of <see cref="ExecutionPartner"/> (does not hold the reservation).</summary>
    public bool IsAssistingExecution => State == ActorState.Executing && ExecutionTarget is { } target && target.Executioner != this
        && ExecutionPartner is { } partner && target.Executioner == partner;

    // --- Execution, victim side ---
    /// <summary>Who is executing this character (the reservation), if anyone.</summary>
    public Actor? Executioner { get; private set; }
    private float _downTimeBeforeExecution;

    // --- Running (player) ---
    public float Stamina { get; internal set; }
    public bool IsRunning { get; internal set; }
    /// <summary>Ran out of stamina: cannot run again before recovering a bit.</summary>
    public bool Exhausted { get; internal set; }
    internal float StaminaRestTimer { get; set; }
    internal float RunNoiseTimer { get; set; }

    // --- Reloading ---
    /// <summary>Time left to finish reloading (0 = not reloading).</summary>
    public float ReloadTimer { get; internal set; }
    public bool IsReloading => ReloadTimer > 0f;
    internal WeaponInstance? ReloadingWeapon { get; set; }

    // --- Leap ---
    public LeapPhase LeapPhase { get; private set; }
    public Vector2 LeapDirection { get; private set; }
    public Actor? LeapTarget { get; private set; }
    internal bool LeapHit { get; set; }
    public float LeapCooldown { get; internal set; }
    private float _leapPhaseStart;

    /// <summary>Time spent in the current leap phase.</summary>
    public float LeapPhaseElapsed => StateElapsed - _leapPhaseStart;

    public EnemyBrain? Brain { get; internal set; }

    /// <summary>
    /// Floor state under the experimental ACTION-03 rules (<see cref="Ground.GroundSystem"/>); null as
    /// long as those rules never applied to this character.
    /// </summary>
    public Ground.GroundState? Ground { get; internal set; }

    /// <summary>Distance travelled, used to animate legs.</summary>
    public float DistanceWalked { get; internal set; }

    public bool IsAlive => State != ActorState.Dead;
    /// <summary>On the floor (alive): knocked down, getting up or being executed.</summary>
    public bool IsDown => State is ActorState.KnockedDown or ActorState.GettingUp or ActorState.BeingExecuted or ActorState.Wounded;

    /// <summary>Wounded, or pinned while wounded: will never get up again.</summary>
    public bool IsWounded => State == ActorState.Wounded || (State == ActorState.BeingExecuted && _woundedBeforeExecution);

    /// <summary>The hit that wounded this character (credited if it bleeds out).</summary>
    internal Hit? WoundingHit { get; private set; }
    private bool _woundedBeforeExecution;
    public bool CanAct => State is ActorState.Active or ActorState.Attacking;
    public bool CanMove => CanAct;

    public bool IsHostileTo(Actor other) => other != this && other.Faction != Faction;

    internal bool BeginMeleeAttack(WeaponDefinition weapon, float time)
    {
        if (State != ActorState.Active) return false;
        SetState(ActorState.Attacking);
        CurrentAttack = weapon;
        AttackElapsed = 0f;
        AttackResolved = false;
        AttackCount++;
        StateTimer = MathF.Max(weapon.AttackDuration, weapon.HitDelay);
        LastAttackTime = time;
        return true;
    }

    /// <summary>
    /// On its feet and in command of itself, the preparation and the landing of a leap included (R2). In the air, the leap
    /// goes by the usual rules: a punch floors, and its speed is not a run to break.
    /// </summary>
    private bool TakesPunchesStanding => CanAct || State == ActorState.Executing || (State == ActorState.Leaping && LeapPhase != LeapPhase.Airborne);

    /// <summary>
    /// ACTION-04/E3b R1: a punch breaks the run of a character on its feet; what it keeps of its own speed is not the shove of
    /// the punch, added after. Dazed already, it no longer runs: what is left of its speed, mostly the shove of the last hit, stays
    /// whole. On the floor or in the air, nothing changes.
    /// </summary>
    internal void BrakeUnderPunch()
    {
        if (PunchSpeedKept < 1f && TakesPunchesStanding) Velocity *= PunchSpeedKept;
    }

    /// <summary>
    /// ACTION-04/E3b: takes a punch on its balance. False when it falls by the usual rules: a balance of 1 or less, a balance
    /// used up, or a character that is not standing free (on the floor, getting up, dazed by something else, in the air).
    /// </summary>
    internal bool TakePunch(float impact, float recovery, float time)
    {
        float balance = Strike.Balance;
        if (balance <= 1f || !(TakesPunchesStanding || IsStaggered)) return false;
        if (time - _lastPunchTime > recovery + TimerTolerance) BalanceLost = 0f;
        _lastPunchTime = time;
        BalanceLost += impact;
        return BalanceLost < balance - BalanceTolerance;
    }

    /// <summary>A sum of impacts that misses the balance by float noise (ten times 0.1 against 1) reaches it.</summary>
    private const float BalanceTolerance = 1e-4f;

    /// <summary>The daze of a punch <see cref="TakePunch"/> let it take standing. Anything else that dazes it ends the exemption.</summary>
    internal void Stagger(float duration)
    {
        // A leap on the ground is given up like any other action. Any other daze leaves it alone, as always.
        if (State == ActorState.Leaping) EndLeap(Definition.Ai.Leap?.Cooldown ?? 0f);
        Stun(duration);
        _staggered = State == ActorState.Stunned;
    }

    internal void KnockDown(float duration)
    {
        if (!IsAlive || IsWounded) return;
        if (State == ActorState.BeingExecuted)
        {
            // Already pinned: the executioner decides when it ends.
            _downTimeBeforeExecution = MathF.Max(_downTimeBeforeExecution, duration);
            return;
        }

        CancelActions();
        SetState(ActorState.KnockedDown);
        StateTimer = duration;
    }

    internal void Stun(float duration)
    {
        if (duration <= 0f) return;
        _staggered = false;
        if (State == ActorState.Stunned)
        {
            StateTimer = MathF.Max(StateTimer, duration);
            return;
        }

        if (!CanAct && State != ActorState.Executing) return;
        CancelActions();
        SetState(ActorState.Stunned);
        StateTimer = duration;
    }

    internal bool BeginLeap(Actor target)
    {
        if (State != ActorState.Active || !IsAlive) return false;
        SetState(ActorState.Leaping);
        LeapPhase = LeapPhase.Crouch;
        _leapPhaseStart = 0f;
        LeapTarget = target;
        LeapHit = false;
        MoveIntent = Vector2.Zero;
        return true;
    }

    internal void LaunchLeap(Vector2 direction)
    {
        if (State != ActorState.Leaping) return;
        LeapPhase = LeapPhase.Airborne;
        LeapDirection = direction;
        _leapPhaseStart = StateElapsed;
    }

    internal void LandLeap()
    {
        if (State != ActorState.Leaping) return;
        LeapPhase = LeapPhase.Landing;
        _leapPhaseStart = StateElapsed;
    }

    internal void EndLeap(float cooldown)
    {
        if (State != ActorState.Leaping) return;
        ResetLeap();
        LeapCooldown = cooldown;
        SetState(ActorState.Active);
    }

    private void ResetLeap()
    {
        LeapPhase = LeapPhase.None;
        LeapTarget = null;
        LeapHit = false;
    }

    /// <summary>On the floor for good, crawling. Any further damage kills.</summary>
    internal void Wound(in Hit hit)
    {
        if (!IsAlive || IsWounded) return;
        CancelActions();
        Executioner = null;
        WoundingHit = hit;
        Health = 1f;
        SetState(ActorState.Wounded);
        StateTimer = 0f;
    }

    internal void Kill()
    {
        DiedOnTheFloor = IsDown;
        CancelActions();
        Executioner = null;
        SetState(ActorState.Dead);
        StateTimer = 0f;
        Health = MathF.Min(Health, 0f);
        MoveIntent = Vector2.Zero;
    }

    /// <summary>True when a new action can start (also during the recovery of a finished swing).</summary>
    internal bool IsFreeToAct => State == ActorState.Active || (State == ActorState.Attacking && AttackResolved);

    /// <summary>
    /// Starts finishing off <paramref name="target"/>. The target becomes <see cref="ActorState.BeingExecuted"/>,
    /// which reserves it: nobody else can execute it until this execution ends.
    /// </summary>
    internal bool BeginExecution(Actor target, WeaponDefinition weapon, float windUp,
        ExecutionAnimation animation = ExecutionAnimation.Smash, int strikes = 1, int side = 1)
    {
        if (!IsFreeToAct || target == this || !target.BecomeExecuted(this)) return false;
        CurrentAttack = null;
        AttackResolved = true;
        SetState(ActorState.Executing);
        ExecutionTarget = target;
        ExecutionWeapon = weapon;
        ExecutionAnimation = animation;
        ExecutionStrikesNeeded = Math.Max(1, strikes);
        ExecutionSide = side < 0 ? -1 : 1;
        ExecutionElapsed = 0f;
        ExecutionStrikesDone = 0;
        NextStrikeAt = windUp;
        LastStrikeAt = 0f;
        StrikeRequested = false;
        ExecutionFinished = false;
        MoveIntent = Vector2.Zero;
        return true;
    }

    /// <summary>
    /// ACTION-03/E1: joins the execution <paramref name="leader"/> is carrying out, as its second (the victim stays
    /// reserved by the leader). Returns false if either is not in a state to do it.
    /// </summary>
    internal bool JoinExecution(Actor leader, WeaponDefinition weapon, ExecutionAnimation animation, int strikes, int side)
    {
        if (!IsFreeToAct || leader == this || leader.State != ActorState.Executing || leader.ExecutionFinished) return false;
        if (leader.ExecutionPartner is not null || ExecutionPartner is not null) return false;
        if (leader.ExecutionTarget is not { } victim || victim.Executioner != leader || victim == this) return false;
        CurrentAttack = null;
        AttackResolved = true;
        SetState(ActorState.Executing);
        ExecutionTarget = victim;
        ExecutionWeapon = weapon;
        ExecutionAnimation = animation;
        ExecutionStrikesNeeded = Math.Max(1, strikes);
        ExecutionSide = side < 0 ? -1 : 1;
        ExecutionElapsed = 0f;
        ExecutionStrikesDone = 0;
        NextStrikeAt = 0f;
        LastStrikeAt = 0f;
        StrikeRequested = false;
        ExecutionFinished = false;
        MoveIntent = Vector2.Zero;
        ExecutionPartner = leader;
        leader.ExecutionPartner = this;
        return true;
    }

    /// <summary>The final blow landed: stay committed for a short recovery, then act again.</summary>
    internal void FinishExecution(float recovery)
    {
        if (State != ActorState.Executing) return;
        ExecutionFinished = true;
        ExecutionTarget = null;
        _recoveryLeft = recovery;
        if (recovery <= 0f) EndExecution();
    }

    /// <summary>Ends (or cancels) the execution and frees the target if it is still pinned.</summary>
    internal void EndExecution()
    {
        if (State != ActorState.Executing) return;
        ReleaseTarget();
        ExecutionWeapon = null;
        ExecutionFinished = false;
        ExecutesAlone = false;
        SetState(ActorState.Active);
    }

    private bool BecomeExecuted(Actor executioner)
    {
        if (!IsAlive || Executioner is not null) return false;
        if (State is not (ActorState.KnockedDown or ActorState.GettingUp or ActorState.Stunned or ActorState.Wounded)) return false;
        // A getting-up or dazed target ends on the floor for a while if the execution is interrupted.
        _downTimeBeforeExecution = State == ActorState.KnockedDown ? StateTimer : 0f;
        _woundedBeforeExecution = State == ActorState.Wounded;
        Executioner = executioner;
        CancelActions();
        SetState(ActorState.BeingExecuted);
        return true;
    }

    /// <summary>Execution interrupted: back on the floor (never straight back up).</summary>
    private void ReleaseFromExecution()
    {
        if (State != ActorState.BeingExecuted) return;
        Executioner = null;
        if (_woundedBeforeExecution)
        {
            SetState(ActorState.Wounded);
            return;
        }

        SetState(ActorState.KnockedDown);
        StateTimer = MathF.Max(_downTimeBeforeExecution, MinimumDownTimeAfterRelease);
    }

    private void ReleaseTarget()
    {
        Actor? partner = ExecutionPartner;
        ExecutionPartner = null;
        if (partner is not null && partner.ExecutionPartner == this) partner.ExecutionPartner = null;
        if (ExecutionTarget is { } target && target.Executioner == this)
        {
            // ACTION-03/E1: the second of a pair still on the body takes the victim over; nobody else frees it.
            if (partner is { State: ActorState.Executing, ExecutionFinished: false } && partner.ExecutionTarget == target && target.State == ActorState.BeingExecuted)
                target.Executioner = partner;
            else
                target.ReleaseFromExecution();
        }

        ExecutionTarget = null;
    }

    /// <summary>
    /// Counts a timer down to zero. A remainder below <see cref="TimerTolerance"/> is float noise: a
    /// cooldown of exactly n steps (1/15 s = 8 steps at 120 Hz) must end on its n-th step, not the next.
    /// </summary>
    private static float Countdown(float timer, float dt) => timer - dt <= TimerTolerance ? 0f : timer - dt;

    private const float TimerTolerance = 1e-4f;

    /// <summary>Advances timers and timed states.</summary>
    internal void TickState(float dt)
    {
        AttackCooldown = Countdown(AttackCooldown, dt);
        LeapCooldown = Countdown(LeapCooldown, dt);
        StateElapsed += dt;
        switch (State)
        {
            case ActorState.Attacking:
                AttackElapsed += dt;
                StateTimer -= dt;
                if (StateTimer <= 0f && AttackResolved)
                {
                    CurrentAttack = null;
                    SetState(ActorState.Active);
                }
                break;
            case ActorState.Stunned:
                StateTimer -= dt;
                if (StateTimer <= 0f) SetState(ActorState.Active);
                break;
            case ActorState.KnockedDown:
                StateTimer -= dt;
                if (StateTimer <= 0f)
                {
                    if (Ground is { ByEffort: true })
                    {
                        // ACTION-03 rules: nobody gets up by itself, see Rise.
                        StateTimer = 0f;
                        break;
                    }

                    SetState(ActorState.GettingUp);
                    StateTimer = Definition.GetUpDuration;
                }
                break;
            case ActorState.GettingUp:
                StateTimer -= dt;
                if (StateTimer <= 0f) SetState(ActorState.Active);
                break;
            case ActorState.Executing:
                ExecutionElapsed += dt;
                if (ExecutionFinished)
                {
                    _recoveryLeft -= dt;
                    if (_recoveryLeft <= 0f) EndExecution();
                }
                break;
        }
    }

    /// <summary>Leaves the floor now: the effort to get up is complete (ACTION-03 rules).</summary>
    internal void Rise()
    {
        if (State != ActorState.KnockedDown) return;
        SetState(ActorState.GettingUp);
        StateTimer = Definition.GetUpDuration;
    }

    /// <summary>
    /// ACTION-03/E2: a defender that rolls its attacker over comes up astride it in the same movement: from the
    /// floor straight to acting, without the usual getting-up time. Only from <see cref="ActorState.KnockedDown"/>.
    /// </summary>
    internal bool RollOver()
    {
        if (State != ActorState.KnockedDown || !IsAlive) return false;
        SetState(ActorState.Active);
        StateTimer = 0f;
        return true;
    }

    /// <summary>Shortest time on the floor after an interrupted execution.</summary>
    private const float MinimumDownTimeAfterRelease = 0.6f;

    private void SetState(ActorState state)
    {
        State = state;
        StateElapsed = 0f;
        // Whoever gets up again does so with its whole balance.
        if (state == ActorState.KnockedDown) BalanceLost = 0f;
    }

    private void CancelActions()
    {
        if (State == ActorState.Leaping) ResetLeap();
        ReloadTimer = 0f;
        ReloadingWeapon = null;
        IsRunning = false;
        CurrentAttack = null;
        AttackResolved = true;
        ReleaseTarget();
        ExecutionWeapon = null;
        ExecutionFinished = false;
        ExecutesAlone = false;
        MoveIntent = Vector2.Zero;
    }
}
