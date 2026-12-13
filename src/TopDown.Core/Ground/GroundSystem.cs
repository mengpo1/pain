using System.Numerics;
using TopDown.Core.Definitions;
using TopDown.Core.Geometry;
using TopDown.Core.World;

namespace TopDown.Core.Ground;

/// <summary>
/// Runs the ACTION-03 floor rules of one world (see <see cref="GroundSettings"/>). It only exists
/// when the loaded content brings the settings. Every character goes through the same code: the
/// player's presses come from <see cref="PlayerCommands"/>, the AI's from a press rate, and both are
/// weighed together once per step, so neither the order of the characters nor the frame rate matters.
/// </summary>
public sealed class GroundSystem
{
    private readonly GameWorld _world;
    private readonly List<Struggle> _struggles = new();
    private readonly Dictionary<ExecutionAnimation, string> _positions = new();
    private readonly Random _random;
    private float _playerSwallowUntil = float.NegativeInfinity;

    internal GroundSystem(GameWorld world, GroundSettings settings, int seed)
    {
        _world = world;
        Settings = settings;
        // Its own generator: the irregularity of the AI's presses never shifts the world's random draws.
        _random = new Random(unchecked(seed * 31 + 0x5A17));
        foreach ((string name, string position) in settings.AnimationPositions)
        {
            if (Enum.TryParse(name, ignoreCase: true, out ExecutionAnimation animation)) _positions[animation] = position;
        }
    }

    public GroundSettings Settings { get; }

    /// <summary>
    /// Position preferred from now on instead of the settings' <see cref="StruggleSettings.Prefer"/> (null = the
    /// settings', "" = none). Lets a test session switch between kicks and mounts without reloading.
    /// </summary>
    public string? PreferOverride { get; set; }

    /// <summary>Struggles in progress.</summary>
    public IReadOnlyList<Struggle> Struggles => _struggles;

    public GroundState StateOf(Actor actor) => actor.Ground ??= new GroundState();

    /// <summary>The struggle this character takes part in, as attacker or defender.</summary>
    public Struggle? StruggleOf(Actor actor)
    {
        foreach (Struggle struggle in _struggles)
        {
            if (struggle.Attacker == actor || struggle.Defender == actor) return struggle;
        }

        return null;
    }

    /// <summary>Position name of an execution animation: the settings' table, else astride or beside.</summary>
    public string PositionOf(ExecutionAnimation animation) =>
        _positions.TryGetValue(animation, out string? position) ? position
        : ExecutionPose.IsAstride(animation) ? GroundSettings.Mounted : GroundSettings.Lateral;

    /// <summary>Share of a fresh press that a press of this character weighs now (fatigue).</summary>
    public float PressWeight(Actor actor)
    {
        float floor = Math.Clamp(Settings.Fatigue.Floor, 0f, 1f);
        return floor + (1f - floor) * Math.Clamp(StateOf(actor).Endurance, 0f, 1f);
    }

    /// <summary>How far one press of the attacker moves the gauge now.</summary>
    public float AttackerStep(Struggle struggle)
    {
        ActorGroundValues attacker = Settings.ValuesOf(struggle.Attacker.Definition.Id);
        ActorGroundValues defender = Settings.ValuesOf(struggle.Defender.Definition.Id);
        float weapon = struggle.Attacker.ExecutionWeapon is { } w ? Settings.ForceOf(w.Id) : 1f;
        return Settings.Struggle.AttackerStep * Settings.Position(struggle.Position).Attacker * weapon
            * attacker.Strength / MathF.Max(0.01f, defender.Resistance) * PressWeight(struggle.Attacker);
    }

    /// <summary>How far one press of the defender moves the gauge back now.</summary>
    public float DefenderStep(Struggle struggle)
    {
        ActorGroundValues attacker = Settings.ValuesOf(struggle.Attacker.Definition.Id);
        ActorGroundValues defender = Settings.ValuesOf(struggle.Defender.Definition.Id);
        return Settings.Struggle.DefenderStep * Settings.Position(struggle.Position).Defender
            * defender.Strength / MathF.Max(0.01f, attacker.Resistance) * PressWeight(struggle.Defender);
    }

    /// <summary>
    /// A press of this character for this step (the player's key, or a test standing in for the AI).
    /// It counts in <see cref="Update"/> if the character has something to press for and the cadence
    /// limit allows it. Several calls in one step are one press: holding or repeating gains nothing.
    /// </summary>
    public void Press(Actor actor)
    {
        if (Settings.Enabled) StateOf(actor).Pending = true;
    }

    /// <summary>
    /// A knock-down was just applied by a hit: classify its cause, knock out or not, and (re)start the
    /// effort to get up.
    /// </summary>
    internal void OnKnockedDown(Actor target, in Hit hit)
    {
        if (!Settings.Enabled || target.State != ActorState.KnockedDown) return;
        string key = CauseKey(hit);
        Settings.Causes.TryGetValue(key, out DownCauseSettings? cause);
        cause ??= NoCause;

        float seconds = 0f;
        if (cause.KnockedOut)
        {
            float strength = hit.Source is { } source ? Settings.ValuesOf(source.Definition.Id).Strength : 1f;
            float ratio = strength / MathF.Max(0.01f, Settings.ValuesOf(target.Definition.Id).Resistance);
            if (ratio >= cause.MinForceRatio) seconds = MathF.Max(0f, (cause.Seconds ?? hit.KnockdownDuration) * cause.Scale);
        }

        Floor(target, key, seconds, cause.Effort);
    }

    private void Floor(Actor actor, string cause, float knockedOut, float effortScale)
    {
        GroundState state = StateOf(actor);
        bool wasDown = state.ByEffort;
        state.ByEffort = true;
        state.Cause = cause;
        // A lighter fall never wakes a character already knocked out.
        if (knockedOut > state.KnockedOutLeft)
        {
            state.KnockedOutLeft = knockedOut;
            state.KnockedOutTotal = knockedOut;
        }

        if (!wasDown || Settings.GetUp.ResetOnHit) state.Effort = 0f;
        state.EffortNeeded = MathF.Max(0f, Settings.GetUp.Presses * effortScale);
        state.ConsciousFor = 0f;
        _world.AddEvent(new ActorFloored(actor, cause, !state.Conscious, state.KnockedOutLeft));
    }

    /// <summary>The most specific cause the settings describe: "melee:blunt", then "melee", then "default".</summary>
    public string CauseKey(in Hit hit)
    {
        string method = hit.Method.ToString().ToLowerInvariant();
        string specific = $"{method}:{hit.DamageType}";
        if (Settings.Causes.ContainsKey(specific)) return specific;
        return Settings.Causes.ContainsKey(method) ? method : GroundSettings.DefaultKey;
    }

    private static readonly DownCauseSettings NoCause = new();

    /// <summary>What this character's presses are for now.</summary>
    public GroundRole RoleOf(Actor actor)
    {
        if (!Settings.Enabled || !actor.IsAlive) return GroundRole.None;
        if (actor.State == ActorState.KnockedDown) return actor.Ground is { ByEffort: true } ? GroundRole.Floor : GroundRole.None;
        if (StruggleOf(actor) is not { } struggle) return GroundRole.None;
        return struggle.Attacker == actor ? GroundRole.Attacking : GroundRole.Defending;
    }

    /// <summary>True when a press of this character would count now (cadence aside).</summary>
    public bool CanPress(Actor actor)
    {
        GroundRole role = RoleOf(actor);
        if (role != GroundRole.Floor) return role != GroundRole.None;
        GroundState state = StateOf(actor);
        return state.Conscious && state.ConsciousFor >= Settings.GetUp.Delay;
    }

    /// <summary>A conscious victim resists this execution: the gauge decides, not the count of blows.</summary>
    internal bool Contests(Actor attacker, Actor victim)
    {
        if (!Settings.Enabled || !Settings.Struggle.Enabled) return false;
        if (attacker.ExecutionAnimation == ExecutionAnimation.Shoot && !Settings.Struggle.ContestShots) return false;
        if (victim.IsWounded && !Settings.Struggle.WoundedStruggle) return false;
        return StateOf(victim).Conscious;
    }

    /// <summary>An attacker that let go or was pushed away waits before engaging again.</summary>
    internal bool MayExecute(Actor actor) =>
        !Settings.Enabled || actor.Ground is null || _world.Time >= actor.Ground.NoExecuteUntil;

    /// <summary>Keeps the animations of the preferred position when the weapon offers some (test scenes).</summary>
    internal List<ExecutionAnimation> Preferred(List<ExecutionAnimation> animations)
    {
        string prefer = PreferOverride ?? Settings.Struggle.Prefer;
        if (!Settings.Enabled || prefer.Length == 0) return animations;
        var kept = animations.Where(a => string.Equals(PositionOf(a), prefer, StringComparison.OrdinalIgnoreCase)).ToList();
        return kept.Count > 0 ? kept : animations;
    }

    /// <summary>
    /// The player's presses for this step. Returns true when they belong to the floor rules: the same
    /// key must then not also attack or interact (it is shared with those actions by default).
    /// <paramref name="letGo"/>: the player just released a struggle on purpose.
    /// </summary>
    internal bool TakePlayerInput(Actor player, in PlayerCommands commands, out bool letGo)
    {
        letGo = false;
        if (!Settings.Enabled) return false;
        GroundState state = StateOf(player);
        Struggle? struggle = StruggleOf(player);

        if (struggle is not null && struggle.Attacker == player)
        {
            bool moving = commands.Move != Vector2.Zero;
            if (!moving) struggle.MoveReleased = true;
            letGo = Settings.Struggle.LetGo switch
            {
                LetGoInput.Throw => commands.PickupOrThrowPressed,
                LetGoInput.Move => moving && struggle.MoveReleased,
                _ => false,
            };
            if (letGo)
            {
                LetGo(struggle);
            }
            else if (commands.StrugglePressed || commands.AttackPressed)
            {
                state.Pending = true;
            }

            _playerSwallowUntil = _world.Time + Settings.Presses.SwallowAfter;
            return true;
        }

        if (player.State == ActorState.Executing)
        {
            // Not contested (the victim is knocked out, or the attacker is still getting into position):
            // the struggle key delivers the blows like the attack button does.
            if (commands.StrugglePressed && !player.ExecutionFinished) player.StrikeRequested = true;
            return false;
        }

        bool onFloor = player.State == ActorState.BeingExecuted || (player.State == ActorState.KnockedDown && state.ByEffort);
        if (onFloor)
        {
            if (commands.StrugglePressed) state.Pending = true;
            _playerSwallowUntil = _world.Time + Settings.Presses.SwallowAfter;
            return true;
        }

        // Just after the effort ended: the shared key does not attack or interact yet.
        return commands.StrugglePressed && _world.Time < _playerSwallowUntil;
    }

    /// <summary>One step: consciousness, fatigue, the AI's presses, then every press weighed at once.</summary>
    internal void Update(float dt)
    {
        if (!Settings.Enabled)
        {
            // Rules switched off: everybody gets up by itself again, nobody struggles.
            foreach (Actor actor in _world.Actors)
            {
                if (actor.Ground is { } state) state.ByEffort = state.Pending = false;
            }

            _struggles.Clear();
            return;
        }

        _step = dt;
        foreach (Actor actor in _world.Actors) Tick(actor, dt);
        SyncStruggles();
        foreach (Actor actor in _world.Actors) SchedulePress(actor);
        foreach (Actor actor in _world.Actors) GetUpPress(actor);
        for (int i = _struggles.Count - 1; i >= 0; i--) Exchange(_struggles[i]);
        foreach (Actor actor in _world.Actors)
        {
            if (actor.Ground is { } state) state.Pending = false;
        }
    }

    private void Tick(Actor actor, float dt)
    {
        GroundState? state = actor.Ground;
        if (!actor.IsAlive || actor.IsWounded)
        {
            if (state is not null) state.ByEffort = false;
            return;
        }

        // A fall that did not come from a hit (freed from an interrupted execution): conscious, by effort too.
        if (actor.State == ActorState.KnockedDown && state is not { ByEffort: true })
            Floor(actor, GroundSettings.ReleaseCause, 0f, ReleaseEffort);
        state = actor.Ground;
        if (state is null) return;

        bool down = actor.State is ActorState.KnockedDown or ActorState.BeingExecuted;
        if (!down)
        {
            state.ByEffort = false;
            state.KnockedOutLeft = 0f;
        }
        else if (state.KnockedOutLeft > 0f)
        {
            state.KnockedOutLeft = state.KnockedOutLeft - dt <= TimerTolerance ? 0f : state.KnockedOutLeft - dt;
            if (state.KnockedOutLeft <= 0f)
            {
                state.ConsciousFor = 0f;
                _world.AddEvent(new ActorCameTo(actor));
            }
        }
        else
        {
            state.ConsciousFor += dt;
        }

        // Rest restores endurance.
        FatigueSettings fatigue = Settings.Fatigue;
        if (state.Endurance < 1f && _world.Time - state.LastPressTime >= fatigue.RestDelay)
        {
            float rate = fatigue.Recovery * Settings.ValuesOf(actor.Definition.Id).Endurance;
            state.Endurance = MathF.Min(1f, state.Endurance + rate * dt);
        }
    }

    private float ReleaseEffort =>
        Settings.Causes.TryGetValue(GroundSettings.ReleaseCause, out DownCauseSettings? cause) ? cause.Effort : 1f;

    private const float TimerTolerance = 1e-4f;

    /// <summary>Length of the step being simulated (to tell a press that is due from one that is long overdue).</summary>
    private float _step;

    /// <summary>Ends the struggles whose execution is over, starts those whose attacker is now in position.</summary>
    private void SyncStruggles()
    {
        for (int i = _struggles.Count - 1; i >= 0; i--)
        {
            Struggle struggle = _struggles[i];
            Actor attacker = struggle.Attacker, defender = struggle.Defender;
            bool holds = attacker.State == ActorState.Executing && !attacker.ExecutionFinished && attacker.ExecutionTarget == defender
                && defender.State == ActorState.BeingExecuted && defender.Executioner == attacker;
            if (holds && Contests(attacker, defender)) continue;
            _struggles.RemoveAt(i);
            _world.AddEvent(new StruggleEnded(attacker, defender, StruggleOutcome.Interrupted, struggle.Gauge));
        }

        foreach (Actor attacker in _world.Actors)
        {
            if (attacker.State != ActorState.Executing || attacker.ExecutionFinished || attacker.ExecutionTarget is not { } victim) continue;
            if (victim.State != ActorState.BeingExecuted || victim.Executioner != attacker || !Contests(attacker, victim)) continue;
            if (attacker.ExecutionElapsed < _world.Combat.ExecutionWindUp(attacker) || StruggleOf(attacker) is not null) continue;

            string position = PositionOf(attacker.ExecutionAnimation);
            float start = Math.Clamp(Settings.Position(position).Start, 0.01f, 0.99f);
            // Blows already landed while the victim was out count as ground gained.
            float done = Math.Clamp(attacker.ExecutionStrikesDone / (float)Math.Max(1, attacker.ExecutionStrikesNeeded), 0f, 1f);
            float gauge = MathF.Min(0.99f, start + (1f - start) * done);
            _struggles.Add(new Struggle(attacker, victim, position, gauge, _world.Time));
            _world.AddEvent(new StruggleStarted(attacker, victim, position, gauge));
        }
    }

    /// <summary>The AI presses at its own rate, after its reaction time, like a person would.</summary>
    private void SchedulePress(Actor actor)
    {
        GroundState? state = actor.Ground;
        GroundRole role = RoleOf(actor);
        if (state is null)
        {
            if (role == GroundRole.None) return;
            state = StateOf(actor);
        }

        bool ready = CanPress(actor);
        bool changed = role != state.Role || ready != state.AiReady;
        state.Role = role;
        state.AiReady = ready;
        // A press never waits across a change of situation (knocked out, freed, standing): it was for the previous one.
        if (changed || !ready) state.Held = false;
        if (!ready) return;

        // The waiting press takes the first instant the cadence limit allows, unless a new press takes it.
        if (state.Held && !state.Pending && CadenceAllows(state))
        {
            state.Held = false;
            state.Pending = true;
        }

        if (actor.IsPlayer) return;
        ActorGroundValues values = Settings.ValuesOf(actor.Definition.Id);
        if (changed)
        {
            state.NextAiPress = _world.Time + values.Reaction;
            return;
        }

        if (values.PressRate <= 0f || _world.Time < state.NextAiPress - TimerTolerance) return;
        state.Pending = true;
        float rate = Settings.Presses.MaxPerSecond > 0f ? MathF.Min(values.PressRate, Settings.Presses.MaxPerSecond) : values.PressRate;
        float jitter = Math.Clamp(Settings.Ai.Jitter, 0f, 0.9f);
        float factor = jitter > 0f ? 1f + jitter * ((float)_random.NextDouble() * 2f - 1f) : 1f;
        // From the instant the press was due, not from the step that carried it: the rate does not depend on the step length.
        float due = _world.Time - state.NextAiPress <= _step + TimerTolerance ? state.NextAiPress : _world.Time;
        state.NextAiPress = due + factor / rate;
    }

    private bool CadenceAllows(GroundState state)
    {
        float max = Settings.Presses.MaxPerSecond;
        return max <= 0f || _world.Time - state.LastPressTime >= 1f / max - TimerTolerance;
    }

    /// <summary>
    /// Takes the pending press if the cadence limit allows it. Otherwise it waits for its turn (one at most)
    /// or is lost, as <see cref="PressSettings.Early"/> says.
    /// </summary>
    private bool Accept(Actor actor, GroundState state)
    {
        if (!state.Pending) return false;
        if (!CadenceAllows(state))
        {
            if (Settings.Presses.Early == EarlyPress.Held && !state.Held) state.Held = true;
            else state.Lost++;
            return false;
        }

        state.LastPressTime = _world.Time;
        state.Counted++;
        return true;
    }

    private void Tire(Actor actor, GroundState state)
    {
        float cost = Settings.Fatigue.PerPress / MathF.Max(0.01f, Settings.ValuesOf(actor.Definition.Id).Endurance);
        state.Endurance = MathF.Max(0f, state.Endurance - cost);
    }

    private void GetUpPress(Actor actor)
    {
        if (actor.Ground is not { Pending: true } state || RoleOf(actor) != GroundRole.Floor) return;
        if (!CanPress(actor))
        {
            // Knocked out (or still falling): nothing counts.
            state.Lost++;
            _world.AddEvent(new GetUpPress(actor, state.Effort, state.EffortNeeded, Counted: false));
            return;
        }

        if (!Accept(actor, state))
        {
            _world.AddEvent(new GetUpPress(actor, state.Effort, state.EffortNeeded, Counted: false));
            return;
        }

        float weight = 1f;
        if (Settings.GetUp.UsesEndurance)
        {
            weight = PressWeight(actor);
            Tire(actor, state);
        }

        state.Effort += weight;
        _world.AddEvent(new GetUpPress(actor, state.Effort, state.EffortNeeded, Counted: true));
        if (state.Effort < state.EffortNeeded - EffortTolerance) return;
        state.ByEffort = false;
        state.Effort = 0f;
        actor.Rise();
        _world.AddEvent(new ActorRose(actor));
    }

    private const float EffortTolerance = 1e-3f;

    /// <summary>
    /// Both sides' presses of this step move the gauge together: the result does not depend on who
    /// is updated first. Then the gauge decides, never a clock.
    /// </summary>
    private void Exchange(Struggle struggle)
    {
        Actor attacker = struggle.Attacker, defender = struggle.Defender;
        GroundState attackerState = StateOf(attacker), defenderState = StateOf(defender);

        // An AI that is spent and not winning lets go by itself (the player decides for itself).
        float giveUp = Settings.Ai.LetGoBelowEndurance;
        if (!attacker.IsPlayer && giveUp > 0f && attackerState.Endurance < giveUp && struggle.Gauge <= struggle.StartGauge)
        {
            LetGo(struggle);
            return;
        }

        // Weights are read before anybody tires: a simultaneous press is weighed in the same state for both.
        float push = AttackerStep(struggle), pull = DefenderStep(struggle);
        bool attackerPressed = Accept(attacker, attackerState);
        bool defenderPressed = Accept(defender, defenderState);
        if (!attackerPressed && !defenderPressed) return;

        float change = 0f;
        if (attackerPressed)
        {
            change += push;
            struggle.AttackerPresses++;
            struggle.LastAttackerPress = _world.Time;
            Tire(attacker, attackerState);
            _world.Combat.ContestedBlow(attacker);
        }

        if (defenderPressed)
        {
            change -= pull;
            struggle.DefenderPresses++;
            struggle.LastDefenderPress = _world.Time;
            Tire(defender, defenderState);
        }

        struggle.Gauge = Math.Clamp(struggle.Gauge + change, 0f, 1f);
        _world.AddEvent(new StruggleExchange(attacker, defender, attackerPressed, defenderPressed, struggle.Gauge));

        if (struggle.Gauge >= 1f - GaugeTolerance)
        {
            _struggles.Remove(struggle);
            _world.AddEvent(new StruggleEnded(attacker, defender, StruggleOutcome.AttackerWon, 1f));
            _world.Combat.FinishContested(attacker);
        }
        else if (struggle.Gauge <= GaugeTolerance)
        {
            BreakFree(struggle);
        }
    }

    private const float GaugeTolerance = 1e-4f;

    /// <summary>The defender pushes the attacker away. It is free but still on the floor: getting up remains an effort.</summary>
    private void BreakFree(Struggle struggle)
    {
        Actor attacker = struggle.Attacker, defender = struggle.Defender;
        PositionSettings position = Settings.Position(struggle.Position);
        _struggles.Remove(struggle);

        Vector2 away = PushDirection(attacker, defender);
        attacker.EndExecution();
        attacker.Velocity = away * position.PushSpeed;
        attacker.Stun(position.Stagger);
        StateOf(attacker).NoExecuteUntil = _world.Time + position.Stagger + Settings.Struggle.RetryDelay;

        Release(defender, Settings.GetUp.CreditAfterEscape);
        _world.AddEvent(new StruggleEnded(attacker, defender, StruggleOutcome.DefenderBrokeFree, 0f));
    }

    private void LetGo(Struggle struggle)
    {
        Actor attacker = struggle.Attacker, defender = struggle.Defender;
        _struggles.Remove(struggle);
        attacker.EndExecution();
        float rest = attacker.IsPlayer ? 0f : RestToRecover(attacker);
        StateOf(attacker).NoExecuteUntil = _world.Time + Settings.Struggle.RetryDelay + rest;
        Release(defender, 0f);
        _world.AddEvent(new StruggleEnded(attacker, defender, StruggleOutcome.AttackerLetGo, struggle.Gauge));
    }

    /// <summary>Seconds an AI that let go needs to get half of its endurance back.</summary>
    private float RestToRecover(Actor actor)
    {
        float rate = Settings.Fatigue.Recovery * Settings.ValuesOf(actor.Definition.Id).Endurance;
        if (rate <= 0f) return 0f;
        return Settings.Fatigue.RestDelay + MathF.Max(0f, 0.5f - StateOf(actor).Endurance) / rate;
    }

    /// <summary>The freed victim lies conscious on the floor, under the effort rule, with its effort so far.</summary>
    private void Release(Actor defender, float credit)
    {
        if (defender.State != ActorState.KnockedDown) return;
        GroundState state = StateOf(defender);
        state.ByEffort = true;
        state.Cause = GroundSettings.ReleaseCause;
        state.Effort = MathF.Max(0f, credit);
        state.EffortNeeded = MathF.Max(0f, Settings.GetUp.Presses * ReleaseEffort);
        state.ConsciousFor = Settings.GetUp.Delay;
    }

    /// <summary>Away from the body when standing beside it, to its side when sitting on it.</summary>
    private static Vector2 PushDirection(Actor attacker, Actor defender)
    {
        Vector2 offset = attacker.Position - defender.Position;
        if (!ExecutionPose.IsAstride(attacker.ExecutionAnimation) && offset.LengthSquared() > 1f) return Vector2.Normalize(offset);
        Vector2 right = Geo.Perpendicular(Geo.FromAngle(defender.Facing));
        return right * attacker.ExecutionSide;
    }
}
