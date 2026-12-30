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
    private readonly List<Duo> _duos = new();
    private readonly Dictionary<ExecutionAnimation, string> _positions = new();
    private readonly Random _random;
    private float _playerSwallowUntil = float.NegativeInfinity;

    /// <summary>R4: until then, the key that starts executions waits, so that nobody chains on a neighbour by mashing it.</summary>
    private float _executeSwallowUntil = float.NegativeInfinity;

    /// <summary>R4: no movement asked since the player's execution began (a key held down from before does not let go).</summary>
    private bool _moveReleased;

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
    /// ACTION-04/E1: the floor values of one character IN A STRUGGLE, every layer applied (D9): those its difficulty
    /// tuning resolved when it appeared (a hostile of the player under a non-neutral level), else
    /// <see cref="OwnValuesOf"/>. Never the shared entry with a coefficient applied: the coefficient lives on the
    /// instance (R1, § 3.6).
    /// </summary>
    public ActorGroundValues ValuesOf(Actor actor) => actor.Tuning?.Ground ?? OwnValuesOf(actor);

    /// <summary>
    /// ACTION-04/E3a (E3-1, E3-2): the floor values of one character WITHOUT the difficulty layer, for what the level must
    /// not change: getting up and the knock-out condition. Those of its definition id completed by "default", with its
    /// combat style if it has one (ACTION-05, none yet).
    /// </summary>
    public ActorGroundValues OwnValuesOf(Actor actor) => actor.StyledGround ?? Settings.ValuesOf(actor.Definition.Id);

    /// <summary>
    /// Position preferred from now on instead of the settings' <see cref="StruggleSettings.Prefer"/> (null = the
    /// settings', "" = none). Lets a test session switch between kicks and mounts without reloading.
    /// </summary>
    public string? PreferOverride { get; set; }

    /// <summary>Struggles in progress.</summary>
    public IReadOnlyList<Struggle> Struggles => _struggles;

    /// <summary>ACTION-03/E1: pairs of attackers on one victim.</summary>
    public IReadOnlyList<Duo> Duos => _duos;

    /// <summary>
    /// ACTION-03/E1: configuration preferred from now on instead of the settings' <see cref="DuoSettings.Prefer"/>
    /// (null = the settings', "" = none). For test scenes.
    /// </summary>
    public string? PreferDuoOverride { get; set; }

    /// <summary>ACTION-03/E2: reversal mode from now on instead of the settings' (null = the settings'). For test sessions.</summary>
    public string? ReversalOverride { get; set; }

    /// <summary>ACTION-03/E2: reversal mode in force here: the override, the level's, then the settings'.</summary>
    public string ReversalMode
    {
        get
        {
            ReversalSettings reversal = Settings.Counters.Reversal;
            string mode = ReversalOverride ?? (reversal.ModeByLevel.TryGetValue(_world.Level.Id, out string? scene) ? scene : reversal.Mode);
            return Settings.Counters.Enabled && ReversalSettings.Modes.Contains(mode) ? mode : ReversalSettings.Off;
        }
    }

    /// <summary>The pair this character belongs to, as attacker or as victim.</summary>
    public Duo? DuoOf(Actor actor)
    {
        foreach (Duo duo in _duos)
        {
            if (duo.Leader == actor || duo.Assistant == actor || duo.Victim == actor) return duo;
        }

        return null;
    }

    public GroundState StateOf(Actor actor) => actor.Ground ??= new GroundState();

    /// <summary>The struggle this character takes part in, as attacker or defender.</summary>
    public Struggle? StruggleOf(Actor actor)
    {
        foreach (Struggle struggle in _struggles)
        {
            if (struggle.Attacker == actor || struggle.Defender == actor || struggle.Assistant == actor) return struggle;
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

    /// <summary>How far one press of the attacker (the leader of a pair) moves the gauge now.</summary>
    public float AttackerStep(Struggle struggle) => AttackerStep(struggle, struggle.Attacker);

    /// <summary>
    /// How far one press of this attacker moves the gauge now. In a pair, each press weighs (1 + bonus) / 2 of a lone
    /// attacker's: two attackers pressing like one push the bonus harder than one alone, never twice as hard.
    /// </summary>
    public float AttackerStep(Struggle struggle, Actor attacker)
    {
        ActorGroundValues values = ValuesOf(attacker);
        ActorGroundValues defender = ValuesOf(struggle.Defender);
        float weapon = attacker.ExecutionWeapon is { } w ? Settings.ForceOf(w.Id) : 1f;
        float pair = struggle.Assistant is null ? 1f : (1f + Settings.Duo.CollectiveBonus) / 2f;
        return Settings.Struggle.AttackerStep * Settings.Position(struggle.Position).Attacker * weapon * pair
            * values.Attack / MathF.Max(0.01f, defender.Resistance) * PressWeight(attacker);
    }

    /// <summary>
    /// How far one press of the defender moves the gauge back now. Against a pair: the pair's coefficient, and the
    /// mean resistance of its two members.
    /// </summary>
    public float DefenderStep(Struggle struggle)
    {
        ActorGroundValues attacker = ValuesOf(struggle.Attacker);
        ActorGroundValues defender = ValuesOf(struggle.Defender);
        float resistance = attacker.Resistance, coefficient = Settings.Position(struggle.Position).Defender;
        if (struggle.Assistant is { } assistant)
        {
            resistance = (resistance + ValuesOf(assistant).Resistance) / 2f;
            coefficient = Settings.Duo.Defender;
        }

        return Settings.Struggle.DefenderStep * coefficient * defender.Escape / MathF.Max(0.01f, resistance) * PressWeight(struggle.Defender);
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
        if (_forcedFall is { } forced)
        {
            // A counter-attack's projection: knocked out for the counter's own time, whatever the causes say.
            Floor(target, CounterCause, forced, 1f);
            return;
        }

        string key = CauseKey(hit);
        Settings.Causes.TryGetValue(key, out DownCauseSettings? cause);
        cause ??= NoCause;

        float seconds = 0f;
        if (cause.KnockedOut)
        {
            // E3-2: the difficulty never changes who is knocked out.
            float strength = hit.Source is { } source ? OwnValuesOf(source).Strength : 1f;
            float ratio = strength / MathF.Max(0.01f, OwnValuesOf(target).Resistance);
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

    /// <summary>Cause of a fall from a counter-attack (projection), for <see cref="GroundState.Cause"/>.</summary>
    public const string CounterCause = "counter";

    /// <summary>Seconds knocked out of the fall being applied by a counter-attack, if any.</summary>
    private float? _forcedFall;

    /// <summary>What this character's presses are for now.</summary>
    public GroundRole RoleOf(Actor actor)
    {
        if (!Settings.Enabled || !actor.IsAlive) return GroundRole.None;
        if (actor.State == ActorState.KnockedDown) return actor.Ground is { ByEffort: true } ? GroundRole.Floor : GroundRole.None;
        if (StruggleOf(actor) is not { } struggle) return GroundRole.None;
        return struggle.IsAttacker(actor) ? GroundRole.Attacking : GroundRole.Defending;
    }

    /// <summary>True when a press of this character would count now (cadence aside).</summary>
    public bool CanPress(Actor actor)
    {
        GroundRole role = RoleOf(actor);
        if (role != GroundRole.Floor) return role != GroundRole.None;
        GroundState state = StateOf(actor);
        return state.Conscious && state.ConsciousFor >= Settings.GetUp.Delay;
    }

    /// <summary>
    /// The victim resists this execution: the gauge decides, not the count of blows. A conscious one, or (ACTION-04/E3a,
    /// E3-3) a knocked-out enemy of the player in Hard and Extreme, which stays knocked out all along. The start, the
    /// upkeep and the automatic blows all read this one answer.
    /// </summary>
    internal bool Contests(Actor attacker, Actor victim)
    {
        if (!Settings.Enabled || !Settings.Struggle.Enabled || DiesUnder(attacker, victim) || attacker.ExecutesAlone) return false;
        if (attacker.ExecutionAnimation == ExecutionAnimation.Shoot && !Settings.Struggle.ContestShots) return false;
        if (victim.IsWounded && !Settings.Struggle.WoundedStruggle) return false;
        return StateOf(victim).Conscious || victim.Tuning is { ContestsKnockedOut: true };
    }

    /// <summary>
    /// ACTION-04/E3b R2: this victim dies the moment this attacker is in place on it
    /// (<see cref="ActorGroundSettings.DiesWhenMounted"/>): astride only. The execution code asks it at the end of the
    /// wind-up, where a struggle would start.
    /// </summary>
    public bool DiesUnder(Actor attacker, Actor victim) =>
        Settings.Enabled && Settings.DiesWhenMounted(victim.Definition.Id) && PositionOf(attacker.ExecutionAnimation) == GroundSettings.Mounted;

    /// <summary>
    /// ACTION-04/E3b R4: one press is enough for this execution (<see cref="StruggleSettings.SinglePress"/>): the player on an
    /// enemy of a listed anatomy, conscious or not, by blows. Not a shot, a wounded victim, nor one that dies when mounted:
    /// they never needed more. The AI, whoever it holds, is not concerned.
    /// </summary>
    public bool MayExecuteAlone(Actor attacker, Actor victim) =>
        attacker.IsPlayer && !victim.IsPlayer
        && Settings.Struggle.SinglePress.Contains(_world.Difficulty?.Name ?? Difficulty.DifficultyKeys.Normal)
        && Settings.Struggle.SinglePressAnatomies.Contains(victim.Definition.Anatomy)
        && attacker.ExecutionAnimation != ExecutionAnimation.Shoot && !victim.IsWounded && !DiesUnder(attacker, victim);

    /// <summary>
    /// An execution was just started by a press (or by the AI's decision). Not called for a reversal: there the player was
    /// defending itself and asked for no execution, so the struggle goes on.
    /// </summary>
    internal void OnExecutionStarted(Actor attacker, Actor victim)
    {
        if (!MayExecuteAlone(attacker, victim)) return;
        attacker.ExecutesAlone = true;
        _moveReleased = false;
    }

    /// <summary>An attacker that let go or was pushed away waits before engaging again.</summary>
    internal bool MayExecute(Actor actor) =>
        !Settings.Enabled || actor.Ground is null || _world.Time >= actor.Ground.NoExecuteUntil;

    /// <summary>Keeps the animations of the preferred position when the weapon offers some (test scenes).</summary>
    internal List<ExecutionAnimation> Preferred(List<ExecutionAnimation> animations)
    {
        string prefer = PreferOverride ?? (Settings.Struggle.PreferByLevel.TryGetValue(_world.Level.Id, out string? scene) ? scene : Settings.Struggle.Prefer);
        if (!Settings.Enabled || prefer.Length == 0) return animations;
        var kept = animations.Where(a => string.Equals(PositionOf(a), prefer, StringComparison.OrdinalIgnoreCase)).ToList();
        return kept.Count > 0 ? kept : animations;
    }

    /// <summary>
    /// The player's presses for this step. Returns true when they belong to the floor rules: the same
    /// key must then not also attack or interact (it is shared with those actions by default).
    /// <paramref name="letGo"/>: the player just released a struggle on purpose, or (E2) used the throw key to ask for a
    /// reversal: either way that key press must not also pick up or throw.
    /// </summary>
    internal bool TakePlayerInput(Actor player, in PlayerCommands commands, out bool letGo)
    {
        letGo = false;
        if (!Settings.Enabled) return false;
        GroundState state = StateOf(player);
        Struggle? struggle = StruggleOf(player);

        if (struggle is not null && struggle.IsAttacker(player))
        {
            bool released = struggle.MoveReleased;
            letGo = AsksToLetGo(commands, ref released);
            struggle.MoveReleased = released;
            // ACTION-03/E2: just after a reversal, the key the defender was using does not let go of the new victim.
            if (letGo && _world.Time < state.LetGoGuardUntil) letGo = false;
            if (letGo)
            {
                LetGo(struggle, player);
            }
            else if (commands.StrugglePressed || commands.AttackPressed)
            {
                state.Pending = true;
            }

            _playerSwallowUntil = _world.Time + Settings.Presses.SwallowAfter;
            return true;
        }

        if (player.ExecutesAlone)
        {
            // R4. After the final blow, the execution key waits, as long as after a struggle, and a let-go pressed just too late
            // does not throw the weapon; a click attacks as usual.
            if (player.ExecutionFinished)
            {
                letGo = Settings.Struggle.LetGo == LetGoInput.Throw && commands.PickupOrThrowPressed;
                return letGo || commands.InteractPressed;
            }

            _executeSwallowUntil = _world.Time + Settings.Presses.SwallowAfter;
            letGo = AsksToLetGo(commands, ref _moveReleased);
            if (letGo)
            {
                LetGo(player);
                _playerSwallowUntil = _world.Time + Settings.Presses.SwallowAfter;
            }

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
            // ACTION-03/E2, explicit reversal: the throw key (free while held down) asks for it, or no longer.
            if (player.State == ActorState.BeingExecuted && commands.PickupOrThrowPressed && ReversalMode == ReversalSettings.Explicit)
            {
                state.ReversalIntent = !state.ReversalIntent;
                letGo = true;
            }
            _playerSwallowUntil = _world.Time + Settings.Presses.SwallowAfter;
            return true;
        }

        // Just after the effort ended: the shared key does not attack or interact yet.
        return (commands.StrugglePressed && _world.Time < _playerSwallowUntil) || (commands.InteractPressed && _world.Time < _executeSwallowUntil);
    }

    /// <summary>The let-go input of the settings, for a struggle and for an execution of one press alike.</summary>
    private bool AsksToLetGo(in PlayerCommands commands, ref bool moveReleased)
    {
        bool moving = commands.Move != Vector2.Zero;
        if (!moving) moveReleased = true;
        return Settings.Struggle.LetGo switch
        {
            LetGoInput.Throw => commands.PickupOrThrowPressed,
            LetGoInput.Move => moving && moveReleased,
            _ => false,
        };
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
            _duos.Clear();
            return;
        }

        _step = dt;
        foreach (Actor actor in _world.Actors) Tick(actor, dt);
        SyncDuos(leash: true);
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
        if (!actor.IsAlive)
        {
            if (state is not null) state.ByEffort = false;
            return;
        }

        // A fall that did not come from a hit (freed from an interrupted execution): conscious, by effort too.
        if (actor.State == ActorState.KnockedDown && state is not { ByEffort: true })
            Floor(actor, GroundSettings.ReleaseCause, 0f, ReleaseEffort);
        state = actor.Ground;
        if (state is null) return;

        // ACTION-03/E2: the end of a counter-attack's effect is announced once (recovery sound and pose).
        if (state.Counter is { } counter && !state.CounterEndSent && counter != CounterSettings.ReversalName
            && !float.IsInfinity(state.CounterSeconds) && _world.Time - state.CounterAt >= state.CounterSeconds - TimerTolerance)
        {
            state.CounterEndSent = true;
            _world.AddEvent(new CounterRecovered(actor, counter));
        }

        if (actor.State != ActorState.BeingExecuted) state.ReversalIntent = false;
        if (actor.State != ActorState.Executing) state.FromReversal = false;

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
            float rate = fatigue.Recovery * ValuesOf(actor).Endurance;
            state.Endurance = MathF.Min(1f, state.Endurance + rate * dt);
        }
    }

    private float ReleaseEffort =>
        Settings.Causes.TryGetValue(GroundSettings.ReleaseCause, out DownCauseSettings? cause) ? cause.Effort : 1f;

    private const float TimerTolerance = 1e-4f;

    /// <summary>Length of the step being simulated (to tell a press that is due from one that is long overdue).</summary>
    private float _step;

    /// <summary>
    /// End of a step: pairs and struggles follow what the step did to their members (a hit, a death, a release, a
    /// second taking the victim over), so that no pair or struggle names somebody who left it. Starts nothing.
    /// </summary>
    internal void Settle()
    {
        if (!Settings.Enabled) return;
        SyncDuos(leash: false);
        EndStruggles();
    }

    /// <summary>Ends the struggles whose execution is over, starts those whose attacker is now in position.</summary>
    private void SyncStruggles()
    {
        EndStruggles();
        StartStruggles();
    }

    private void EndStruggles()
    {
        for (int i = _struggles.Count - 1; i >= 0; i--)
        {
            Struggle struggle = _struggles[i];
            // ACTION-03/E1: the leader of a pair left and its second took the victim over: the struggle goes on, one against one.
            if (struggle.Defender is { State: ActorState.BeingExecuted, Executioner: { } lead } && lead != struggle.Attacker && lead == struggle.Assistant)
            {
                struggle.Attacker = lead;
                struggle.Assistant = null;
                struggle.Position = PositionOf(lead.ExecutionAnimation);
            }

            SyncPair(struggle);
            Actor attacker = struggle.Attacker, defender = struggle.Defender;
            bool holds = attacker.State == ActorState.Executing && !attacker.ExecutionFinished && attacker.ExecutionTarget == defender
                && defender.State == ActorState.BeingExecuted && defender.Executioner == attacker;
            if (holds && Contests(attacker, defender)) continue;
            _struggles.RemoveAt(i);
            _world.AddEvent(new StruggleEnded(attacker, defender, StruggleOutcome.Interrupted, struggle.Gauge));
        }
    }

    private void StartStruggles()
    {
        foreach (Actor attacker in _world.Actors)
        {
            if (attacker.State != ActorState.Executing || attacker.ExecutionFinished || attacker.ExecutionTarget is not { } victim) continue;
            if (victim.State != ActorState.BeingExecuted || victim.Executioner != attacker || !Contests(attacker, victim)) continue;
            if (attacker.ExecutionElapsed < _world.Combat.ExecutionWindUp(attacker) || StruggleOf(attacker) is not null) continue;

            string position = PositionOf(attacker.ExecutionAnimation);
            bool pair = DuoOf(victim) is not null;
            float start = Math.Clamp(pair ? Settings.Duo.Start : Settings.Position(position).Start, 0.01f, 0.99f);
            // ACTION-03/E2: the struggle that follows a reversal starts at the reversal's gauge, if set.
            GroundState attackerState = StateOf(attacker);
            if (attackerState.FromReversal && !pair && Settings.Counters.Reversal.Start > 0f)
                start = Math.Clamp(Settings.Counters.Reversal.Start, 0.01f, 0.99f);
            attackerState.FromReversal = false;
            // ACTION-03/E2, explicit reversal: an AI defender decides now whether it will ask for it (the player toggles).
            if (!victim.IsPlayer && !pair && ReversalMode == ReversalSettings.Explicit)
                StateOf(victim).ReversalIntent = _random.NextDouble() < Settings.Counters.Reversal.AiChance;
            // Blows already landed while the victim was out count as ground gained.
            float done = Math.Clamp(attacker.ExecutionStrikesDone / (float)Math.Max(1, attacker.ExecutionStrikesNeeded), 0f, 1f);
            float gauge = MathF.Min(0.99f, start + (1f - start) * done);
            var started = new Struggle(attacker, victim, position, gauge, _world.Time);
            if (DuoOf(victim) is { } duo)
            {
                started.Assistant = duo.Assistant;
                started.Configuration = duo.Configuration;
            }

            _struggles.Add(started);
            _world.AddEvent(new StruggleStarted(attacker, victim, position, gauge));
        }
    }

    // --- ACTION-03/E1: two attackers on one victim ---

    /// <summary>
    /// True when <paramref name="joiner"/> could join the execution of <paramref name="victim"/> as its second, distance
    /// aside: pairs allowed, the leader alone and of the joiner's side, both humans (by default), the victim too, the
    /// joiner free and not carrying a loaded gun (it shoots instead), and some configuration has free places.
    /// </summary>
    public bool CouldJoin(Actor joiner, Actor victim)
    {
        DuoSettings duo = Settings.Duo;
        if (!Settings.Enabled || !duo.Enabled || !joiner.IsAlive || !joiner.IsFreeToAct || !MayExecute(joiner)) return false;
        if (victim.State != ActorState.BeingExecuted || victim.Executioner is not { } leader || leader == joiner || !joiner.IsHostileTo(victim)) return false;
        if (joiner.IsHostileTo(leader) || leader.State != ActorState.Executing || leader.ExecutionFinished || leader.ExecutionPartner is not null) return false;
        if (leader.ExecutionAnimation == ExecutionAnimation.Shoot || DuoOf(victim) is not null) return false;
        if (!duo.Anatomies.Contains(victim.Definition.Anatomy) || !duo.Anatomies.Contains(joiner.Definition.Anatomy)
            || !duo.Anatomies.Contains(leader.Definition.Anatomy)) return false;
        WeaponDefinition weapon = _world.Combat.CurrentWeapon(joiner);
        if (weapon.Execution.Mode == ExecutionMode.Shot && joiner.Weapon is { Definition.IsFirearm: true, IsEmpty: false }) return false;
        return Plan(leader, joiner, victim) is not null;
    }

    /// <summary>Joins the nearest execution this character could join, in reach and in clear view. True if it did.</summary>
    public bool TryJoin(Actor joiner)
    {
        if (!Settings.Enabled || !Settings.Duo.Enabled) return false;
        Actor? best = null;
        float bestGap = float.MaxValue;
        foreach (Actor victim in _world.Actors)
        {
            if (victim.State != ActorState.BeingExecuted || !CouldJoin(joiner, victim)) continue;
            float gap = Vector2.Distance(joiner.Position, victim.Position) - joiner.Radius - victim.Radius;
            if (gap > Settings.Duo.JoinRange || !_world.Physics.HasLineOfSight(joiner.Position, victim.Position, Blocking.Movement)) continue;
            if (gap < bestGap || (gap == bestGap && best is not null && victim.Id < best.Id))
            {
                best = victim;
                bestGap = gap;
            }
        }

        if (best is null || best.Executioner is not { } leader || Plan(leader, joiner, best) is not { } plan) return false;
        WeaponDefinition weapon = _world.Combat.CurrentWeapon(joiner);
        ExecutionDefinition execution = weapon.Execution;
        int strikes = execution.Against.GetValueOrDefault(best.Definition.Anatomy)?.Strikes ?? execution.Strikes;
        if (!joiner.JoinExecution(leader, weapon, plan.AssistantAnimation, strikes, plan.AssistantSide)) return false;
        joiner.Velocity = Vector2.Zero;
        var duo = new Duo(best, leader, joiner, plan.Configuration, plan.LeaderRole, plan.AssistantRole, plan.LeaderSide, plan.AssistantSide, _world.Time);
        _duos.Add(duo);
        _world.AddEvent(new DuoFormed(leader, joiner, best, plan.Configuration));
        return true;
    }

    /// <summary>Roles, sides and animation of a pair, before it forms.</summary>
    private readonly record struct DuoPlan(string Configuration, DuoRole LeaderRole, int LeaderSide, DuoRole AssistantRole, int AssistantSide,
        ExecutionAnimation AssistantAnimation);

    /// <summary>
    /// The first configuration, in the order the settings give for the leader's position (the preferred one first),
    /// whose places are free: no wall between the body and them. None: the second does not join.
    /// </summary>
    private DuoPlan? Plan(Actor leader, Actor joiner, Actor victim)
    {
        DuoSettings duo = Settings.Duo;
        string position = PositionOf(leader.ExecutionAnimation);
        bool astride = ExecutionPose.IsAstride(leader.ExecutionAnimation);
        var order = new List<string>();
        string prefer = PreferDuoOverride ?? (duo.PreferByLevel.TryGetValue(_world.Level.Id, out string? scene) ? scene : duo.Prefer);
        if (prefer.Length > 0) order.Add(prefer);
        if (duo.Configurations.TryGetValue(position, out List<string>? listed) || duo.Configurations.TryGetValue(GroundSettings.DefaultKey, out listed))
            order.AddRange(listed);
        else
            order.AddRange(DuoSettings.Known);

        WeaponDefinition weapon = _world.Combat.CurrentWeapon(joiner);
        ExecutionAnimation strike = StrikeAnimation(weapon);
        int side = leader.ExecutionSide, opposite = -leader.ExecutionSide;
        // ACTION-03/E2: a configuration that is not allowed is skipped wherever it comes from.
        foreach (string configuration in order.Distinct().Where(duo.IsAllowed))
        {
            switch (configuration)
            {
                case DuoSettings.LateralPair when !astride:
                    if (Free(victim, joiner, StrikerPlace(joiner, victim, strike, opposite).Position))
                        return new DuoPlan(configuration, DuoRole.Striker, side, DuoRole.Striker, opposite, strike);
                    break;
                case DuoSettings.HoldAndStrike when astride:
                    // The leader holds astride; the second strikes from whichever side is free.
                    foreach (int s in new[] { side, opposite })
                    {
                        if (Free(victim, joiner, StrikerPlace(joiner, victim, strike, s).Position))
                            return new DuoPlan(configuration, DuoRole.Holder, side, DuoRole.Striker, s, strike);
                    }

                    break;
                case DuoSettings.HoldAndStrike:
                    // The leader strikes from the side; the second sits astride and holds.
                    return new DuoPlan(configuration, DuoRole.Striker, side, DuoRole.Holder, side, ExecutionAnimation.HeadBash);
                case DuoSettings.DoubleHold:
                    if (Free(victim, leader, KneelPlace(leader, victim, side).Position) && Free(victim, joiner, KneelPlace(joiner, victim, opposite).Position))
                        return new DuoPlan(configuration, DuoRole.Holder, side, DuoRole.Holder, opposite, strike);
                    break;
            }
        }

        return null;
    }

    /// <summary>A standing blow of the weapon (the side position), to strike from beside the body.</summary>
    private ExecutionAnimation StrikeAnimation(WeaponDefinition weapon)
    {
        foreach (ExecutionAnimation animation in weapon.Execution.Animations)
        {
            if (animation != ExecutionAnimation.Shoot && !ExecutionPose.IsAstride(animation) && PositionOf(animation) == GroundSettings.Lateral) return animation;
        }

        return weapon.Execution.Animations.Count == 0 && weapon.Id == "unarmed" ? ExecutionAnimation.Stomp : ExecutionAnimation.Smash;
    }

    /// <summary>No wall between the body and a place, for a body of this size.</summary>
    private bool Free(Actor victim, Actor who, Vector2 place)
    {
        Vector2 offset = place - victim.Position;
        if (offset.LengthSquared() < 1f) return true;
        Vector2 beyond = place + Vector2.Normalize(offset) * (who.Radius * 0.5f);
        return _world.Physics.CanWalkStraight(victim.Position, beyond, who.Radius * 0.75f);
    }

    private static (Vector2 Position, float Facing) StrikerPlace(Actor who, Actor victim, ExecutionAnimation animation, int side) =>
        ExecutionPose.For(who, victim, animation, side);

    /// <summary>Kneeling beside the chest, facing the body, holding it down.</summary>
    private static (Vector2 Position, float Facing) KneelPlace(Actor who, Actor victim, int side)
    {
        Vector2 forward = Geo.FromAngle(victim.Facing);
        Vector2 right = Geo.Perpendicular(forward);
        Vector2 place = victim.Position + forward * (victim.Radius * 0.15f) + right * (side * (victim.Radius * 0.5f + who.Radius * 0.85f));
        return (place, Geo.ToAngle(victim.Position - place));
    }

    /// <summary>
    /// Where a member of a pair stays on the body and which way it faces; null for anybody else (its execution's
    /// usual place). Used by the execution code to put each one in place.
    /// </summary>
    public (Vector2 Position, float Facing)? PlaceOf(Actor actor, Actor victim)
    {
        if (DuoOf(actor) is not { } duo || duo.Victim != victim || duo.Victim == actor) return null;
        DuoRole role = duo.RoleOf(actor);
        int side = duo.SideOf(actor);
        if (role == DuoRole.Striker) return StrikerPlace(actor, victim, actor.ExecutionAnimation, side);
        if (duo.Configuration == DuoSettings.DoubleHold) return KneelPlace(actor, victim, side);
        return ExecutionPose.For(actor, victim, ExecutionPose.IsAstride(actor.ExecutionAnimation) ? actor.ExecutionAnimation : ExecutionAnimation.HeadBash, side);
    }

    /// <summary>Position name of a member of a pair: astride → mounted, kneeling beside → lateralHold, striking → lateral.</summary>
    private string PositionOf(Duo duo, Actor member) => duo.RoleOf(member) == DuoRole.Striker ? GroundSettings.Lateral
        : duo.Configuration == DuoSettings.DoubleHold ? GroundSettings.LateralHold : GroundSettings.Mounted;

    /// <summary>
    /// Pairs stay whole only while both are on the body: a member that was hit, floored, killed, stunned, or moved
    /// away from its place (after it had time to reach it) has left, and the other one goes on alone.
    /// </summary>
    private void SyncDuos(bool leash)
    {
        for (int i = _duos.Count - 1; i >= 0; i--)
        {
            Duo duo = _duos[i];
            Actor victim = duo.Victim, leader = duo.Leader, assistant = duo.Assistant;
            bool settled = leash && _world.Time - duo.FormedAt >= SettleTime;
            Actor? strayed = settled ? Strayed(leader, victim) ?? Strayed(assistant, victim) : null;
            if (strayed is not null) strayed.EndExecution();

            bool whole = victim.State == ActorState.BeingExecuted && victim.Executioner == leader && leader.ExecutionPartner == assistant
                && assistant.ExecutionPartner == leader && leader.State == ActorState.Executing && !leader.ExecutionFinished
                && assistant.State == ActorState.Executing && assistant.ExecutionTarget == victim;
            if (whole) continue;
            _duos.RemoveAt(i);
            if (!victim.IsAlive || victim.State != ActorState.BeingExecuted || leader.ExecutionFinished) continue;
            // Somebody left while the victim is still held: whoever remains goes on alone.
            Actor left = victim.Executioner == assistant ? leader : assistant;
            _world.AddEvent(new DuoBroken(duo.Other(left), left, victim));
        }
    }

    /// <summary>A member that is farther from its place than the leash allows.</summary>
    private Actor? Strayed(Actor member, Actor victim)
    {
        if (member.State != ActorState.Executing || PlaceOf(member, victim) is not { } place) return null;
        return Vector2.Distance(member.Position, place.Position) > Settings.Duo.Leash ? member : null;
    }

    /// <summary>Time a new pair has to get into place before the leash applies.</summary>
    private const float SettleTime = 0.5f;

    /// <summary>
    /// Keeps a struggle's second in step with the pair: a second that joins moves the gauge towards the attackers
    /// (the gap between the pair's start and the leader's, capped); a second that leaves changes nothing on the gauge.
    /// </summary>
    private void SyncPair(Struggle struggle)
    {
        Duo? duo = DuoOf(struggle.Defender);
        Actor? assistant = duo is not null && duo.Leader == struggle.Attacker ? duo.Assistant : null;
        if (assistant == struggle.Assistant) return;
        bool joined = assistant is not null && struggle.Assistant is null;
        struggle.Assistant = assistant;
        struggle.Configuration = duo?.Configuration;
        if (!joined) return;
        float shift = MathF.Max(0f, Settings.Duo.Start - Settings.Position(struggle.Position).Start);
        float cap = MathF.Max(struggle.Gauge, Math.Clamp(Settings.Duo.JoinCap, 0f, 0.99f));
        struggle.Gauge = MathF.Min(struggle.Gauge + shift, cap);
    }

    /// <summary>
    /// Pose keys the settings give for what this character is doing on the floor (a pair member's role, a struggle,
    /// a counter-attack it undergoes); null for none. The pose shows the first key the animation set defines.
    /// </summary>
    public IReadOnlyList<string>? PoseKeys(Actor actor)
    {
        if (Settings.Animations.Count == 0) return null;
        string? key = null;
        if (actor.State == ActorState.Executing && DuoOf(actor) is { } duo && duo.Victim != actor)
            key = duo.RoleOf(actor) == DuoRole.Holder ? "duo.holder" : "duo.striker";
        else if (actor.State == ActorState.Executing && StruggleOf(actor) is not null)
            key = "struggle.attacker";
        else if (actor.State == ActorState.BeingExecuted && StruggleOf(actor) is not null)
            key = "struggle.defender";
        else if (actor.Ground is { } state && state.UnderCounter(_world.Time) && state.Counter is { } counter)
        {
            key = $"counter.{counter}";
            // ACTION-03/E2: the last moments on its knees show it getting back up, if the settings map that pose.
            if (Recovering(actor) && Settings.Animations.ContainsKey(RecoverKey)) key = RecoverKey;
        }

        return key is not null && Settings.Animations.TryGetValue(key, out List<string>? keys) && keys.Count > 0 ? keys : null;
    }

    /// <summary>Pose key of the end of the kneeling counter (ACTION-03/E2).</summary>
    public const string RecoverKey = "counter.kneel.recover";

    /// <summary>ACTION-03/E2: in the recovery phase of the kneeling counter (presentation: pose and sound).</summary>
    public bool Recovering(Actor actor)
    {
        float recover = Settings.Counters.Kneel.RecoverSeconds;
        return recover > 0f && actor.Ground is { Counter: CounterSettings.KneelName } state && state.UnderCounter(_world.Time)
            && _world.Time - state.CounterAt >= state.CounterSeconds - recover;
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
        // E3-1: getting up keeps the character's own rate at every level; only a struggle reads the tuned one.
        ActorGroundValues values = role == GroundRole.Floor ? OwnValuesOf(actor) : ValuesOf(actor);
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
        float cost = Settings.Fatigue.PerPress / MathF.Max(0.01f, ValuesOf(actor).Endurance);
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
        Actor? assistant = struggle.Assistant;
        GroundState attackerState = StateOf(attacker), defenderState = StateOf(defender);

        // An AI that is spent and not winning lets go by itself (the player decides for itself). In a pair, the
        // other one may go on.
        float giveUp = Settings.Ai.LetGoBelowEndurance;
        if (giveUp > 0f && struggle.Gauge <= struggle.StartGauge)
        {
            if (assistant is { IsPlayer: false } && StateOf(assistant).Endurance < giveUp)
            {
                LetGo(struggle, assistant);
                return;
            }

            if (!attacker.IsPlayer && attackerState.Endurance < giveUp)
            {
                LetGo(struggle, attacker);
                return;
            }
        }

        // Weights are read before anybody tires: a simultaneous press is weighed in the same state for all.
        float push = AttackerStep(struggle), pull = DefenderStep(struggle);
        float second = assistant is null ? 0f : AttackerStep(struggle, assistant);
        bool attackerPressed = Accept(attacker, attackerState);
        bool assistantPressed = assistant is not null && Accept(assistant, StateOf(assistant));
        bool defenderPressed = Accept(defender, defenderState);
        if (!attackerPressed && !assistantPressed && !defenderPressed) return;

        float change = 0f;
        if (attackerPressed)
        {
            change += push;
            AttackerPressed(struggle, attacker, attackerState);
        }

        if (assistantPressed)
        {
            change += second;
            AttackerPressed(struggle, assistant!, StateOf(assistant!));
        }

        if (defenderPressed)
        {
            change -= pull;
            struggle.DefenderPresses++;
            struggle.LastDefenderPress = _world.Time;
            Tire(defender, defenderState);
        }

        struggle.Gauge = Math.Clamp(struggle.Gauge + change, 0f, 1f);
        _world.AddEvent(new StruggleExchange(attacker, defender, attackerPressed || assistantPressed, defenderPressed, struggle.Gauge));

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

    /// <summary>A counted press of one attacker: tires it, and shows as a parried blow unless it holds the body.</summary>
    private void AttackerPressed(Struggle struggle, Actor actor, GroundState state)
    {
        struggle.AttackerPresses++;
        struggle.LastAttackerPress = _world.Time;
        Tire(actor, state);
        if (DuoOf(actor) is { } duo && duo.RoleOf(actor) == DuoRole.Holder) return;
        _world.Combat.ContestedBlow(actor);
    }

    private const float GaugeTolerance = 1e-4f;

    /// <summary>
    /// The defender wins: the E0 push, or (E1) a counter-attack on the attacker it throws off and a shove on the other
    /// one of a pair. The defender is free but still on the floor: getting up remains an effort (E1: one press).
    /// </summary>
    private void BreakFree(Struggle struggle)
    {
        Actor attacker = struggle.Attacker, defender = struggle.Defender;
        Actor? assistant = struggle.Assistant;
        Duo? duo = DuoOf(defender);
        // ACTION-03/E2: a duel won against an attacker astride may end in a reversal instead of a counter.
        if (WantsReversal(defender) && TryReverse(struggle)) return;
        _struggles.Remove(struggle);

        // The one in contact takes the counter: the holder of a pair, else the leader.
        Actor primary = duo is not null && duo.AssistantRole == DuoRole.Holder && duo.LeaderRole != DuoRole.Holder ? duo.Assistant : attacker;
        Actor? other = assistant is null ? null : primary == attacker ? assistant : attacker;
        string primaryPosition = duo is null ? struggle.Position : PositionOf(duo, primary);
        Vector2 primaryAway = PushDirection(primary, defender), otherAway = other is null ? Vector2.Zero : PushDirection(other, defender);

        // Ends the second first, so that the leader leaving frees the victim instead of handing it over.
        if (other is not null) other.EndExecution();
        primary.EndExecution();
        if (duo is not null) _duos.Remove(duo);

        string kind = Settings.Counters.Enabled ? ChooseCounter(primary, primaryPosition, primaryAway) : CounterSettings.PushName;
        Counter(primary, defender, kind, primaryAway, struggle.Position);
        if (other is not null) Counter(other, defender, CounterSettings.SecondName, otherAway, struggle.Position);

        Release(defender, Settings.GetUp.CreditAfterEscape, won: true);
        _world.AddEvent(new StruggleEnded(attacker, defender, StruggleOutcome.DefenderBrokeFree, 0f));
    }

    /// <summary>
    /// The first counter-attack the attacker can undergo, in the order its position lists: kneeling needs an anatomy
    /// that kneels, a projection needs a character that can be knocked down and room behind it; the push always works.
    /// Rarer, by chance: a leg hurt for good, when the character can be wounded.
    /// </summary>
    private string ChooseCounter(Actor target, string position, Vector2 away)
    {
        CounterSettings counters = Settings.Counters;
        if (counters.Leg.Chance > 0f && counters.Leg.Positions.Contains(position) && target.Definition.Wound is not null
            && _random.NextDouble() < counters.Leg.Chance)
            return CounterSettings.LegName;

        if (!counters.ByPosition.TryGetValue(position, out List<string>? order)) counters.ByPosition.TryGetValue(GroundSettings.DefaultKey, out order);
        foreach (string kind in order ?? [])
        {
            if (kind == CounterSettings.KneelName && counters.Kneel.Anatomies.Contains(target.Definition.Anatomy)) return kind;
            if (kind == CounterSettings.ProjectionName && !target.Definition.KnockdownImmune
                && _world.Physics.CanWalkStraight(target.Position, target.Position + away * counters.Projection.Room, target.Radius * 0.8f))
                return kind;
            if (kind == CounterSettings.PushName) return kind;
        }

        return CounterSettings.PushName;
    }

    /// <summary>Applies one counter-attack to one attacker (already out of its execution).</summary>
    private void Counter(Actor target, Actor defender, string kind, Vector2 away, string position)
    {
        CounterSettings counters = Settings.Counters;
        GroundState state = StateOf(target);
        float seconds;
        switch (kind)
        {
            case CounterSettings.KneelName:
                seconds = counters.Kneel.Seconds;
                target.Velocity = away * counters.Kneel.PushSpeed;
                target.Stun(seconds);
                break;
            case CounterSettings.ProjectionName:
                seconds = counters.Projection.Seconds;
                _forcedFall = seconds;
                try
                {
                    _world.Combat.ApplyHit(target, new Hit(0f, CounterCause, true, MathF.Max(seconds, 0.01f), away, counters.Projection.Speed, defender, HitMethod.Melee));
                }
                finally
                {
                    _forcedFall = null;
                }

                break;
            case CounterSettings.LegName:
                seconds = float.PositiveInfinity;
                if (!_world.Combat.WoundBy(target, new Hit(0f, CounterCause, false, 0f, away, 140f, defender, HitMethod.Melee)))
                {
                    // Cannot be wounded after all: thrown off instead.
                    Counter(target, defender, CounterSettings.ProjectionName, away, position);
                    return;
                }

                break;
            case CounterSettings.SecondName:
                seconds = counters.Second.Seconds;
                target.Velocity = away * counters.Second.PushSpeed;
                target.Stun(seconds);
                break;
            default:
                PositionSettings push = Settings.Position(position);
                seconds = push.Stagger;
                target.Velocity = away * push.PushSpeed;
                target.Stun(seconds);
                break;
        }

        if (!float.IsInfinity(seconds)) state.NoExecuteUntil = _world.Time + seconds + Settings.Struggle.RetryDelay;
        state.Counter = kind;
        state.CounterAt = _world.Time;
        state.CounterSeconds = seconds;
        state.CounterEndSent = false;
        _world.AddEvent(new CounterAttack(defender, target, kind));
    }

    /// <summary>One attacker lets go on purpose (or spent). The second of a pair keeps the victim if it is still there.</summary>
    private void LetGo(Struggle struggle, Actor attacker)
    {
        Actor defender = struggle.Defender;
        bool alone = struggle.Assistant is null;
        if (alone) _struggles.Remove(struggle);
        if (DuoOf(defender) is { } duo)
        {
            _duos.Remove(duo);
            _world.AddEvent(new DuoBroken(duo.Other(attacker), attacker, defender));
        }

        attacker.EndExecution();
        if (struggle.Assistant == attacker) struggle.Assistant = null;
        float rest = attacker.IsPlayer ? 0f : RestToRecover(attacker);
        StateOf(attacker).NoExecuteUntil = _world.Time + Settings.Struggle.RetryDelay + rest;
        if (!alone) return;
        Release(defender, 0f, won: false);
        _world.AddEvent(new StruggleEnded(attacker, defender, StruggleOutcome.AttackerLetGo, struggle.Gauge));
    }

    /// <summary>R4: the player gives up an execution of one press, before its final blow. Same consequences as leaving a struggle.</summary>
    private void LetGo(Actor player)
    {
        Actor? victim = player.ExecutionTarget;
        player.EndExecution();
        StateOf(player).NoExecuteUntil = _world.Time + Settings.Struggle.RetryDelay;
        if (victim is not null) Release(victim, 0f, won: false);
    }

    /// <summary>Seconds an AI that let go needs to get half of its endurance back.</summary>
    private float RestToRecover(Actor actor)
    {
        float rate = Settings.Fatigue.Recovery * ValuesOf(actor).Endurance;
        if (rate <= 0f) return 0f;
        return Settings.Fatigue.RestDelay + MathF.Max(0f, 0.5f - StateOf(actor).Endurance) / rate;
    }

    /// <summary>
    /// The freed victim lies conscious on the floor, under the effort rule. After a won struggle (E1), it needs only
    /// <see cref="GetUpSettings.PressesAfterEscape"/> presses when that is set.
    /// </summary>
    private void Release(Actor defender, float credit, bool won)
    {
        if (defender.State != ActorState.KnockedDown) return;
        GroundState state = StateOf(defender);
        state.ByEffort = true;
        state.Cause = GroundSettings.ReleaseCause;
        float after = Settings.GetUp.PressesAfterEscape;
        if (won && after > 0f)
        {
            state.Effort = 0f;
            state.EffortNeeded = after;
        }
        else
        {
            state.Effort = MathF.Max(0f, credit);
            state.EffortNeeded = MathF.Max(0f, Settings.GetUp.Presses * ReleaseEffort);
        }

        state.ConsciousFor = Settings.GetUp.Delay;
    }

    // --- ACTION-03/E2: rolling the attacker over ---

    /// <summary>The defender wants a reversal if it wins: always in "contextual" mode, on its own request in "explicit".</summary>
    public bool WantsReversal(Actor defender) => ReversalMode switch
    {
        ReversalSettings.Contextual => true,
        ReversalSettings.Explicit => StateOf(defender).ReversalIntent,
        _ => false,
    };

    /// <summary>Reasons a wanted reversal falls back to the E1 counter (<see cref="ReversalDeclined"/>).</summary>
    public const string BlockPair = "pair", BlockPosition = "position", BlockAnatomy = "anatomy", BlockWound = "wound",
        BlockUnconscious = "unconscious", BlockWeapon = "weapon", BlockThirdParty = "thirdParty", BlockRoom = "room", BlockChain = "chain";

    /// <summary>
    /// Why this defender could not roll this attacker over now, or null if it could: a duel only (no pair), from a
    /// listed position, both of a listed anatomy and the attacker not immune to falls, the defender neither wounded nor
    /// knocked out, a weapon that can be used astride, no free hostile near, room for the new places, and the chain of
    /// reversals between the two not too long. Same rules for the player and the AI.
    /// Room: the place astride is free and there is <see cref="ReversalSettings.Room"/> beside the body on one side.
    /// </summary>
    public string? ReversalBlock(Struggle struggle)
    {
        ReversalSettings reversal = Settings.Counters.Reversal;
        Actor attacker = struggle.Attacker, defender = struggle.Defender;
        if (struggle.Assistant is not null || DuoOf(defender) is not null) return BlockPair;
        if (!reversal.Positions.Contains(struggle.Position)) return BlockPosition;
        if (!reversal.Anatomies.Contains(attacker.Definition.Anatomy) || !reversal.Anatomies.Contains(defender.Definition.Anatomy)
            || attacker.Definition.KnockdownImmune) return BlockAnatomy;
        if (defender.IsWounded || attacker.IsWounded) return BlockWound;
        if (!StateOf(defender).Conscious) return BlockUnconscious;
        if (_world.Combat.AstrideAnimations(defender, attacker).Count == 0) return BlockWeapon;
        foreach (Actor other in _world.Actors)
        {
            if (other == attacker || other == defender || !other.IsAlive || other.IsDown || !other.IsHostileTo(defender)) continue;
            float gap = Vector2.Distance(other.Position, defender.Position) - other.Radius - defender.Radius;
            if (gap <= reversal.ThirdPartyRange) return BlockThirdParty;
        }

        // The old attacker lies where the defender lay; the defender takes the place astride, which must be reachable.
        ExecutionAnimation animation = _world.Combat.AstrideAnimations(defender, attacker)[0];
        Vector2 place = ExecutionPose.For(defender, defender, animation, attacker.ExecutionSide).Position;
        // Rolling over needs room beside the body, towards the attacker's side or the other one.
        Vector2 right = Geo.Perpendicular(Geo.FromAngle(defender.Facing));
        bool Rolls(int side) => _world.Physics.CanWalkStraight(defender.Position, defender.Position + right * (side * reversal.Room), defender.Radius * 0.75f);
        if (!Free(defender, defender, place) || !_world.Physics.CanWalkStraight(defender.Position, attacker.Position, attacker.Radius * 0.75f)
            || (!Rolls(attacker.ExecutionSide) && !Rolls(-attacker.ExecutionSide)))
            return BlockRoom;
        if (reversal.MaxChain > 0 && ChainOf(defender, attacker) > reversal.MaxChain) return BlockChain;
        return null;
    }

    /// <summary>Rank of a reversal of <paramref name="attacker"/> by <paramref name="defender"/> now in their chain (1 = the first).</summary>
    public int ChainOf(Actor defender, Actor attacker)
    {
        GroundState last = StateOf(attacker);
        bool follows = last.ReversalPartner == defender && _world.Time - last.LastReversalAt <= Settings.Counters.Reversal.ChainWindow;
        return follows ? last.ReversalChain + 1 : 1;
    }

    /// <summary>
    /// Rolls the attacker over: it lies where the defender lay, conscious and on the floor (it drops its weapon by the
    /// usual rule of a fall), and the defender comes up astride it at once; a new struggle starts there once the
    /// defender is in place, at <see cref="ReversalSettings.Start"/>. False (nothing done) when it cannot.
    /// </summary>
    private bool TryReverse(Struggle struggle)
    {
        Actor attacker = struggle.Attacker, defender = struggle.Defender;
        if (ReversalBlock(struggle) is { } reason)
        {
            _world.AddEvent(new ReversalDeclined(defender, attacker, reason));
            return false;
        }

        int chain = ChainOf(defender, attacker);
        ExecutionAnimation animation = _world.Combat.AstrideAnimations(defender, attacker)[0];
        int side = attacker.ExecutionSide;
        Vector2 floor = defender.Position, top = attacker.Position;
        float facing = defender.Facing;
        Vector2 away = PushDirection(attacker, defender);
        _struggles.Remove(struggle);

        attacker.EndExecution();
        _forcedFall = 0f;
        try
        {
            _world.Combat.ApplyHit(attacker, new Hit(0f, CounterCause, true, 0.01f, away, 0f, defender, HitMethod.Melee));
        }
        finally
        {
            _forcedFall = null;
        }

        if (attacker.State != ActorState.KnockedDown || defender.State != ActorState.KnockedDown)
        {
            // Something else got in the way (it cannot fall after all): the E1 counter on what is left.
            _world.AddEvent(new ReversalDeclined(defender, attacker, BlockAnatomy));
            if (attacker.State != ActorState.KnockedDown) Counter(attacker, defender, CounterSettings.PushName, away, struggle.Position);
            Release(defender, Settings.GetUp.CreditAfterEscape, won: true);
            _world.AddEvent(new StruggleEnded(attacker, defender, StruggleOutcome.DefenderBrokeFree, 0f));
            return true;
        }

        // Anchors swap: the old attacker lies where the body was, the defender starts from where the attacker sat.
        attacker.Position = floor;
        attacker.Facing = facing;
        attacker.Velocity = Vector2.Zero;
        defender.Position = top;
        defender.Velocity = Vector2.Zero;
        if (!_world.Combat.BeginReversal(defender, attacker, animation, side))
        {
            Release(defender, Settings.GetUp.CreditAfterEscape, won: true);
            _world.AddEvent(new StruggleEnded(attacker, defender, StruggleOutcome.DefenderBrokeFree, 0f));
            return true;
        }

        GroundState winner = StateOf(defender), loser = StateOf(attacker);
        // No press carries over from one role to the other: both roles change, so SchedulePress drops any waiting press
        // (as for any change of situation) and the new struggle only counts the presses made once it has begun.
        winner.ReversalIntent = loser.ReversalIntent = false;
        winner.FromReversal = true;
        winner.ByEffort = false;
        winner.Effort = 0f;
        winner.LetGoGuardUntil = _world.Time + Settings.Counters.Reversal.LetGoGuard;
        winner.ReversalPartner = attacker;
        loser.ReversalPartner = defender;
        winner.ReversalChain = loser.ReversalChain = chain;
        winner.LastReversalAt = loser.LastReversalAt = _world.Time;
        loser.Counter = CounterSettings.ReversalName;
        loser.CounterAt = _world.Time;
        loser.CounterSeconds = ReversalMarker;
        loser.CounterEndSent = true;

        _world.AddEvent(new CounterAttack(defender, attacker, CounterSettings.ReversalName));
        _world.AddEvent(new Reversed(defender, attacker, chain));
        _world.AddEvent(new StruggleEnded(attacker, defender, StruggleOutcome.DefenderReversed, 0f));
        return true;
    }

    /// <summary>Seconds the "reversed" marker shows over the one rolled over (presentation only).</summary>
    private const float ReversalMarker = 1.2f;

    /// <summary>Away from the body when standing beside it, to its side when sitting on it.</summary>
    private static Vector2 PushDirection(Actor attacker, Actor defender)
    {
        Vector2 offset = attacker.Position - defender.Position;
        if (!ExecutionPose.IsAstride(attacker.ExecutionAnimation) && offset.LengthSquared() > 1f) return Vector2.Normalize(offset);
        Vector2 right = Geo.Perpendicular(Geo.FromAngle(defender.Facing));
        return right * attacker.ExecutionSide;
    }
}
