using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using TopDown.Content;
using TopDown.Core.Ai;
using TopDown.Core.Definitions;
using TopDown.Core.Fairness;
using TopDown.Core.Geometry;
using TopDown.Core.World;
using TopDown.Desktop.Audio;
using TopDown.Desktop.Graphics;
using TopDown.Desktop.Input;
using TopDown.Desktop.Ui;
using NVector2 = System.Numerics.Vector2;

namespace TopDown.Desktop.Screens;

/// <summary>
/// Runs a level: fixed-step simulation, input → commands, events → sounds and effects,
/// rendering with interpolation, instant restart.
/// </summary>
public sealed class PlayScreen : Screen
{
    /// <summary>Simulation rate. Rendering runs at whatever rate the display allows.</summary>
    private const float Step = 1f / 120f;
    private const float MaxFrameTime = 0.1f;
    private const float LockOnScreenRadius = 90f;

    private readonly IReadOnlyList<LevelDefinition> _playlist;
    private readonly int _levelIndex;
    private readonly ModifierDefinition _modifier;

    /// <summary>ACTION-04/E2: the difficulty this level started at, kept by every restart (null: the profile has none).</summary>
    private readonly TopDown.Core.Difficulty.DifficultyLevel? _difficulty;
    private readonly Camera2D _camera = new();
    private readonly EffectsLayer _effects = new();
    private readonly GoreLayer _gore = new();
    private readonly WorldRenderer _renderer;
    private readonly PostProcessor _post;
    private readonly Hud _hud;
    private readonly GroundHud _groundHud;
    private readonly Autopilot? _autopilot;
    private readonly Dictionary<Actor, bool> _visibility = new();
    private readonly List<WorldLight> _lights = new();
    private readonly Func<Actor, bool> _isVisible;
    private readonly Func<Actor, float> _flashAmount;
    private readonly Dictionary<Actor, float> _flashUntil = new();
    private float _hitstop;
    /// <summary>Seconds left of the backdrop strobe (see <see cref="ImpactFeel.Backdrop"/>), and its full length.</summary>
    private float _backdropFlash, _backdropLength;

    private GameWorld _world = null!;
    private PlayerCommands _pending;
    private float _accumulator;
    private float _time;
    private float _outcomeTime;
    private bool _paused;
    private bool _pauseSent;
    private float _autoResume;
    private int _pauseIndex;
    private int _attempt;
    private Actor? _lockTarget;
    private Vector2 _aimWorld;
    private int _lastLegFrame = -1;

    /// <summary>ACTION-03/E3: the charter of impacts at work (a pack brings impacts.json and the floor rules are on).</summary>
    private TopDown.Core.Presentation.Impacts.ImpactDirector? _director;

    /// <summary>ACTION-03/E3: some accents of the charter are on (it then replaces the E1/E2 placeholders it covers).</summary>
    /// <summary>ACTION-03/E3: the player's stress on the floor (heartbeat, red edges, tremor of the whole image), if the charter asks.</summary>
    private TopDown.Core.Presentation.Impacts.StressMeter? _stress;

    private bool FxOn => _director is { } director && (director.Visual || director.Sound);

    public PlayScreen(GameHost host, IReadOnlyList<LevelDefinition> playlist, int levelIndex, ModifierDefinition modifier, bool autopilot)
        : base(host)
    {
        _playlist = playlist;
        _levelIndex = levelIndex;
        _modifier = modifier;
        _difficulty = host.Difficulty.Active;
        ThemeDefinition theme = Session.Content.Theme;
        _renderer = new WorldRenderer(Session.Assets, theme, Session.Content.Game.Feel);
        _post = new PostProcessor(host.GraphicsDevice, Session.Assets, theme.Post);
        _hud = new Hud(Session.Ui, host.Input.Bindings, Session.Content.Game.Hud.Survival);
        _groundHud = new GroundHud(Session.Ui, _hud);
        _autopilot = autopilot ? new Autopilot(host.MashRate, host.PassiveAutopilot) : null;
        _isVisible = IsVisible;
        _flashAmount = FlashAmount;
        Restart();
    }

    public override bool ShowSystemCursor => _paused;

    private LevelDefinition Level => _playlist[_levelIndex];
    private InputState Input => Host.Input;
    private AudioPlayer Audio => Session.Audio;
    private Localizer T => Session.Texts;
    private GameSounds Sounds => Session.Content.Game.Sounds;

    /// <summary>Instant restart: a new world from the level definition, nothing reloaded from disk.</summary>
    private void Restart()
    {
        _attempt++;
        _world = DifficultySelection.CreateWorld(Level, Session.Content.Definitions, seed: _attempt * 7919, _modifier, _difficulty);
        if (_difficulty is not null) Log.Info($"Level '{Level.Id}', attempt {_attempt}: difficulty {_difficulty.Name}.");
        if (_attempt == 1)
            foreach (string line in DifficultySelection.Describe(_world)) Log.Info($"Difficulty values, {line}.");
        if (_world.Ground is { } ground)
        {
            ground.PreferOverride = Host.Ground.Prefer;
            ground.PreferDuoOverride = Host.Ground.PreferDuo;
            ground.ReversalOverride = Host.Ground.Reversal;
        }

        _rivalSent = false;
        _pauseSent = false;
        _autoResume = 0f;
        _cues.Reset();
        // ACTION-03/E3: a new director for each attempt (same choices of variants again), drawing only.
        _director = Session.Content.Impacts is { Enabled: true } charter && _world.Ground is not null
            ? new TopDown.Core.Presentation.Impacts.ImpactDirector(charter)
            : null;
        _stress = Session.Content.Impacts is { Enabled: true, Stress.Enabled: true } stressed && _world.Ground is not null
            ? new TopDown.Core.Presentation.Impacts.StressMeter(stressed.Stress)
            : null;
        Host.Tremor = Microsoft.Xna.Framework.Vector2.Zero;
        ApplyFxMode();
        _renderer.ImpactFx = _director is { } director ? director.Of : null;
        _groundHud.Impacts = _director is not null;
        _groundHud.Clear();
        _effects.Clear();
        _gore.Clear();
        _nextIdleSound.Clear();
        _hud.Clear();
        _visibility.Clear();
        _flashUntil.Clear();
        _hitstop = 0f;
        _backdropFlash = 0f;
        _accumulator = 0f;
        _outcomeTime = 0f;
        _paused = false;
        _lockTarget = null;
        _pending = default;
        ApplyFairnessChoices();
        Vector2 player = WorldRenderer.ToXna(_world.Player.Position);
        _aimWorld = player + new Vector2(MathF.Cos(_world.Player.Facing), MathF.Sin(_world.Player.Facing)) * 50f;
        UpdateViewport();
        _camera.SnapTo(player);
        Audio.PlayMusic(Level.Music ?? Session.Content.Game.MenuMusic);
        Audio.PlayAmbience(Level.Ambience);
        if (_attempt == 1 && Level.IntroKey is not null) _hud.ShowMessage(T.Get(Level.IntroKey), 4f);
    }

    public override void Update(float dt)
    {
        _time += dt;
        UpdateViewport();
        if (Input.Pressed(GameAction.Pause) && _world.Outcome == WorldOutcome.Playing)
        {
            _paused = !_paused;
            _pauseIndex = 0;
            Audio.Play(Sounds.UiSelect, channel: AudioChannel.Interface);
        }

        // ACTION-03/E4 captures: a pause by itself at the time given on the command line, one second long.
        if (!_pauseSent && Host.PauseAt is { } pauseAt && _world.Time >= pauseAt && _world.Outcome == WorldOutcome.Playing)
        {
            _pauseSent = true;
            _paused = true;
            _autoResume = 1f;
        }

        if (_paused)
        {
            // ACTION-04/E3c-E2: no parry window survives a pause.
            _world.Guard?.CancelParry();
            _pending.ParryPressed = false;
            // ACTION-03/E4 (review of #42): the picture stays still while paused (no tremor offset frozen on it).
            Host.Tremor = Microsoft.Xna.Framework.Vector2.Zero;
            if (_autoResume > 0f && (_autoResume -= dt) <= 0f) _paused = false;
            else
            {
                UpdatePauseMenu();
                return;
            }
        }

        // In a survival game the key also reloads: it only restarts after death (or from the pause menu).
        bool canRestart = Session.Content.Game.RestartWhileAlive || !_world.Player.IsAlive || _world.Outcome != WorldOutcome.Playing;
        if (canRestart && Input.Pressed(GameAction.Restart))
        {
            Restart();
            return;
        }

        if (_world.Outcome == WorldOutcome.Victory && _outcomeTime > 0.6f && Input.Pressed(GameAction.Confirm))
        {
            NextLevel();
            return;
        }

        // ACTION-04/E2: the end-of-level screen chooses the difficulty of the next level with the left and right arrow keys
        // (fixed keys, not the A/Q/D letters of the menus). The arrows also walk the player, as before, after the victory;
        // the frame of a change is not simulated. This level, and its restarts, keep the difficulty it started at.
        if (_world.Outcome == WorldOutcome.Victory && _outcomeTime > 0.6f && Host.Difficulty.Offered)
        {
            int step = (Input.KeyPressed(Microsoft.Xna.Framework.Input.Keys.Right) ? 1 : 0) - (Input.KeyPressed(Microsoft.Xna.Framework.Input.Keys.Left) ? 1 : 0);
            if (step != 0 && Host.CycleDifficulty(step))
            {
                Audio.Play(Sounds.UiMove, channel: AudioChannel.Interface);
                return;
            }
        }

        HandleFairnessKeys();
        if (HandleGroundKeys()) return;
        GatherCommands();
        float frame = MathF.Min(dt, MaxFrameTime);
        // Hitstop: the simulation freezes for a few milliseconds on strong impacts. Inputs keep
        // accumulating meanwhile, so nothing pressed during the freeze is lost.
        if (_hitstop > 0f) _hitstop -= frame;
        else _accumulator += frame;
        while (_accumulator >= Step && _hitstop <= 0f)
        {
            _world.Step(Step, _pending);
            _pending.AttackPressed = _pending.PickupOrThrowPressed = _pending.InteractPressed = false;
            _pending.ReloadPressed = _pending.HealPressed = _pending.StrugglePressed = _pending.ParryPressed = false;
            HandleEvents();
            _accumulator -= Step;
        }

        // ACTION-03/E1 captures: the J test key, pressed by itself at the time given on the command line.
        if (!_rivalSent && Host.GroundRivalAt is { } rivalAt && _world.Time >= rivalAt && _world.Ground is not null && _world.Outcome == WorldOutcome.Playing)
        {
            _rivalSent = true;
            SetPairOnRival();
        }

        if (_world.Outcome != WorldOutcome.Playing) _outcomeTime += frame;
        float alpha = _accumulator / Step;
        NVector2 playerPosition = NVector2.Lerp(_world.Player.PreviousPosition, _world.Player.Position, alpha);
        bool lookFar = Input.Held(GameAction.LookFar) && !_world.Player.IsRunning;
        _camera.Update(frame, WorldRenderer.ToXna(playerPosition), _aimWorld, lookFar, Session.Content.Game.Camera, Host.Settings.ScreenShake, ThreatLeanBounds());
        Audio.ListenerPosition = _camera.Position;
        Host.Tremor = _stress is { } shaking && _director?.Visual == true && !_paused
            ? WorldRenderer.ToXna(shaking.Tremor(_world.Time)) * Session.Ui.Scale * Host.Settings.ScreenShake
            : Microsoft.Xna.Framework.Vector2.Zero;
        _effects.Update(frame);
        _backdropFlash = MathF.Max(0f, _backdropFlash - frame);
        foreach (Actor actor in _world.Actors)
        {
            if (actor.State == ActorState.Wounded && _gore.Crawling(actor, _effects, Blood(actor), _time))
                Audio.Play(actor.Definition.Sounds.Hurt, actor.Position, volume: 0.55f);
            PlayIdleSound(actor);
        }

        _hud.Update(frame, _world);
        _groundHud.Update(_world);
        Host.Debug.Update(dt);
        Host.Debug.HandleInput(Input);
        PlayFootsteps();
    }

    private void GatherCommands()
    {
        if (_lockTarget is { } locked && (!locked.IsAlive || locked.IsDown)) _lockTarget = null;
        if (Input.Pressed(GameAction.LockOn)) _lockTarget = _lockTarget is null ? FindLockTarget() : null;

        _aimWorld = _lockTarget is { } target ? WorldRenderer.ToXna(target.Position) : _camera.ScreenToWorld(Input.MousePosition);
        Vector2 move = Input.MoveVector();
        _pending.Move = new NVector2(move.X, move.Y);
        _pending.AimTarget = new NVector2(_aimWorld.X, _aimWorld.Y);
        _pending.AttackHeld = Input.Held(GameAction.Attack);
        _pending.AttackPressed |= Input.Pressed(GameAction.Attack);
        _pending.PickupOrThrowPressed |= Input.Pressed(GameAction.PickupThrow);
        _pending.InteractPressed |= Input.Pressed(GameAction.Interact);
        _pending.Run = Input.Held(GameAction.Run);
        _pending.GuardHeld = Input.Held(GameAction.Guard);
        _pending.ParryPressed |= Input.Pressed(GameAction.Guard);
        _pending.ReloadPressed |= Input.Pressed(GameAction.Reload);
        _pending.HealPressed |= Input.Pressed(GameAction.Heal);
        _pending.StrugglePressed |= Input.Pressed(GameAction.Struggle);
        _autopilot?.Drive(_world, ref _pending, _time);
        if (_autopilot is not null) _aimWorld = WorldRenderer.ToXna(_pending.AimTarget);
    }

    /// <summary>Visible enemy closest to the cursor, within a screen radius.</summary>
    private Actor? FindLockTarget()
    {
        Vector2 mouse = Input.MousePosition;
        Actor? best = null;
        float bestDistance = LockOnScreenRadius;
        foreach (Actor actor in _world.Actors)
        {
            if (!actor.IsAlive || actor.IsDown || !_world.Player.IsHostileTo(actor)) continue;
            float distance = Vector2.Distance(_camera.WorldToScreen(WorldRenderer.ToXna(actor.Position)), mouse);
            if (distance < bestDistance && _world.Physics.HasLineOfSight(_world.Player.Position, actor.Position, Blocking.Vision))
            {
                best = actor;
                bestDistance = distance;
            }
        }

        return best;
    }

    private void NextLevel()
    {
        if (_levelIndex + 1 < _playlist.Count) Host.SetScreen(new PlayScreen(Host, _playlist, _levelIndex + 1, _modifier, _autopilot is not null));
        else Host.SetScreen(new MenuScreen(Host));
    }

    private void UpdatePauseMenu()
    {
        string[] items = ["pause.resume", "pause.restart", "pause.quit"];
        if (Input.Pressed(GameAction.MenuDown)) _pauseIndex = (_pauseIndex + 1) % items.Length;
        if (Input.Pressed(GameAction.MenuUp)) _pauseIndex = (_pauseIndex + items.Length - 1) % items.Length;
        if (!Input.Pressed(GameAction.Confirm) && !Input.LeftClicked) return;
        Audio.Play(Sounds.UiSelect, channel: AudioChannel.Interface);
        switch (_pauseIndex)
        {
            case 0: _paused = false; break;
            case 1: Restart(); break;
            default: Host.SetScreen(new MenuScreen(Host)); break;
        }
    }

    /// <summary>
    /// ACTION-03 prototype pack only: G switches between its floor rules and the base rules, N goes to the next
    /// preset of ground.json (both restart the level), B changes the preferred execution position (kicks or mount).
    /// </summary>
    private bool HandleGroundKeys()
    {
        if (Session.Content.Ground is not { } catalog) return false;
        GroundChoice choice = Host.Ground;
        // Test falls of the player, through the real hit code: K as a thrown object would (conscious under the
        // prototype's rules), L as a door would (knocked out). With the base rules both get up by themselves.
        bool thrown = Input.KeyPressed(Microsoft.Xna.Framework.Input.Keys.K), door = Input.KeyPressed(Microsoft.Xna.Framework.Input.Keys.L);
        if ((thrown || door) && _world.Player.CanAct && _world.Outcome == WorldOutcome.Playing)
        {
            NVector2 back = -Geo.FromAngle(_world.Player.Facing);
            _world.Combat.ApplyHit(_world.Player, thrown
                ? new Hit(0f, "thrown", true, 2f, back, 120f, null, HitMethod.Thrown)
                : new Hit(0f, "door", true, 2.6f, back, 120f, null, HitMethod.Door));
        }

        // ACTION-03/E1: V changes the configuration a pair prefers; J has the two enemies nearest to a character of
        // another side floor it and finish it off (an AI attacked by a pair, in the scene that has one).
        if (Input.KeyPressed(Microsoft.Xna.Framework.Input.Keys.V) && _world.Ground is { Settings.Duo.Enabled: true } pairs)
        {
            // ACTION-03/E2: only the configurations the settings allow (no double hold in E2).
            string[] order = TopDown.Core.Ground.DuoSettings.Known.Where(pairs.Settings.Duo.IsAllowed).ToArray();
            int index = choice.PreferDuo is null ? -1 : Array.IndexOf(order, choice.PreferDuo);
            choice.PreferDuo = index + 1 < order.Length ? order[index + 1] : null;
            pairs.PreferDuoOverride = choice.PreferDuo;
            return false;
        }

        // ACTION-03/E2: T goes through the reversal modes (settings' → off → contextual → explicit → settings').
        if (Input.KeyPressed(Microsoft.Xna.Framework.Input.Keys.T) && _world.Ground is { Settings.Counters.Enabled: true } reversals)
        {
            string[] modes = TopDown.Core.Ground.ReversalSettings.Modes;
            int index = choice.Reversal is null ? -1 : Array.IndexOf(modes, choice.Reversal);
            choice.Reversal = index + 1 < modes.Length ? modes[index + 1] : null;
            reversals.ReversalOverride = choice.Reversal;
            return false;
        }

        // ACTION-03/E3: Y goes through the accents of the charter of impacts (all → visual → sound → off), no restart.
        if (Input.KeyPressed(Microsoft.Xna.Framework.Input.Keys.Y) && _director is not null)
        {
            int index = Array.IndexOf(GroundChoice.FxModes, choice.Fx ?? GroundChoice.FxModes[0]);
            choice.Fx = GroundChoice.FxModes[(index + 1) % GroundChoice.FxModes.Length];
            ApplyFxMode();
            return false;
        }

        if (Input.KeyPressed(Microsoft.Xna.Framework.Input.Keys.J) && _world.Ground is not null && _world.Outcome == WorldOutcome.Playing)
            SetPairOnRival();

        if (Input.KeyPressed(Microsoft.Xna.Framework.Input.Keys.B) && _world.Ground is { } ground)
        {
            choice.Prefer = choice.Prefer switch
            {
                null => TopDown.Core.Ground.GroundSettings.Lateral,
                TopDown.Core.Ground.GroundSettings.Lateral => TopDown.Core.Ground.GroundSettings.Mounted,
                _ => null,
            };
            ground.PreferOverride = choice.Prefer;
            return false;
        }

        bool rules = Input.KeyPressed(Microsoft.Xna.Framework.Input.Keys.G);
        bool preset = Input.KeyPressed(Microsoft.Xna.Framework.Input.Keys.N) && choice.Enabled && catalog.Presets.Count > 0;
        if (!rules && !preset) return false;
        if (rules)
        {
            choice.Enabled = !choice.Enabled;
        }
        else
        {
            choice.NextPreset(catalog);
        }

        Host.ApplyGroundChoice();
        Restart();
        return true;
    }

    /// <summary>
    /// ACTION-03/E1 test key: the character nearest to the player that is not of the enemies' side falls (conscious, as
    /// from a thrown object) and the two nearest enemies are sent after it. They finish it off by the same rules as the
    /// player's attackers, and it defends itself by the same rules as the player.
    /// </summary>
    private bool _rivalSent;

    private void SetPairOnRival()
    {
        Actor? rival = _world.Actors.Where(a => !a.IsPlayer && a.IsAlive && a.Faction != "enemy" && a.CanAct)
            .OrderBy(a => NVector2.Distance(a.Position, _world.Player.Position)).FirstOrDefault();
        if (rival is null) return;
        foreach (Actor enemy in _world.Actors.Where(a => a.IsAlive && a.Faction == "enemy" && a.Brain is not null && a.IsHostileTo(rival))
                     .OrderBy(a => NVector2.Distance(a.Position, rival.Position)).Take(2))
            enemy.Brain!.AlertTo(rival);
        _world.Combat.ApplyHit(rival, new Hit(0f, "thrown", true, 2f, -Geo.FromAngle(rival.Facing), 60f, null, HitMethod.Thrown));
    }

    private void HandleEvents()
    {
        foreach (GameEvent gameEvent in _world.Events)
        {
            Host.Debug.Record(gameEvent);
            _director?.Observe(_world, gameEvent);
            HandleEvent(gameEvent);
        }

        if (_director is { } director)
        {
            director.Update(_world);
            PlayFx(director);
        }

        if (_stress is { } stress)
        {
            stress.Update(_world, Step);
            var heart = stress.Settings.Heartbeat;
            if (stress.Beat && _director?.Sound == true && heart.Count > 0)
                Audio.Play(heart[(stress.Beats - 1) % heart.Count], _world.Player.Position, volume: stress.Settings.Volume * (0.6f + 0.4f * stress.Level));
        }

        // ACTION-04/E3c-E2: called once per step, so a parry sounds once (audio only, no noise of the simulation).
        if (_world.Guard is { } guard && guard.LastParryTime == _world.Time)
            Audio.Play(Sounds.Bounce, _world.Player.Position, volume: 0.7f);

        _world.ClearEvents();
    }

    private void HandleEvent(GameEvent gameEvent)
    {
        ThemeColors colors = _renderer.Colors;
        switch (gameEvent)
        {
            case ShotFired shot:
                Audio.Play(shot.Weapon.Sounds.Attack, shot.Muzzle);
                _effects.MuzzleFlash(WorldRenderer.ToXna(shot.Muzzle), shot.Angle, colors.Fx, 160f * _post.Settings.MuzzleFlashLight);
                _effects.Smoke(WorldRenderer.ToXna(shot.Muzzle), colors.Fx * 0.4f, 1);
                if (shot.Shooter.IsPlayer) _camera.Shake(shot.Weapon.Recoil * 0.06f);
                break;
            case BulletTrace trace:
                _effects.Tracer(WorldRenderer.ToXna(trace.From), WorldRenderer.ToXna(trace.To), colors.Fx);
                break;
            case BulletImpact impact:
                _effects.Sparks(WorldRenderer.ToXna(impact.Position), WorldRenderer.ToXna(impact.Normal), colors.Fx);
                Audio.Play(Sounds.Impact, impact.Position, volume: 0.5f);
                break;
            case MeleeSwing swing:
                Audio.Play(swing.Weapon.Sounds.Attack, swing.Attacker.Position);
                break;
            case ActorHit hit:
                Audio.Play(hit.Weapon?.Sounds.Hit, hit.Target.Position);
                Flash(hit.Target);
                if (hit.Damage > 0f)
                    _effects.BloodSpray(WorldRenderer.ToXna(hit.Target.Position), WorldRenderer.ToXna(hit.Direction), 10, Blood(hit.Target));
                if ((hit.Method == HitMethod.Melee || hit.Method == HitMethod.Thrown) && !LocalAccent(hit.Target)) Impact(Feel.Hit, hit.Source, hit.Target, hit.Direction);
                break;
            case ActorWounded wounded:
                Audio.Play(wounded.Target.Definition.Sounds.Hurt ?? wounded.Target.Definition.Sounds.Death, wounded.Target.Position);
                _gore.Wounded(wounded, _effects, Blood(wounded.Target), _time);
                if (!LocalAccent(wounded.Target)) Impact(Feel.Kill, wounded.Source, wounded.Target, wounded.Direction);
                if (wounded.Target == _lockTarget) _lockTarget = null;
                break;
            case LootReceived loot:
                Audio.Play(Sounds.Pickup, loot.Position);
                _hud.ShowLoot(loot.Loot);
                break;
            case TransmissionRequested transmission:
                Audio.Play(transmission.Sound ?? Sounds.Transmission, channel: AudioChannel.Interface);
                _hud.ShowTransmission(T.Get(transmission.TextKey), transmission.Duration);
                break;
            case ReloadStarted reload:
                Audio.Play(Sounds.Reload, reload.Actor.Position);
                break;
            case Healed healed:
                Audio.Play(Sounds.Heal, healed.Actor.Position);
                break;
            case LeapStarted leap:
                Audio.Play(leap.Actor.Definition.Sounds.Leap ?? leap.Actor.Definition.Sounds.Alert, leap.Actor.Position);
                break;
            case LeapLanded landed:
                _effects.Smoke(WorldRenderer.ToXna(landed.Actor.Position), colors.Fx * 0.25f, 2);
                break;
            case ActorKnockedDown down:
                _effects.Smoke(WorldRenderer.ToXna(down.Target.Position), colors.Fx * 0.25f, 2);
                if (!LocalAccent(down.Target)) Impact(Feel.Knockdown, down.Source, down.Target, down.Source is { } source ? FromTo(source, down.Target) : NVector2.Zero);
                break;
            case PointsScored points:
                _hud.ShowPoints(points.Position, points.Points);
                break;
            case ComboEnded combo:
                _hud.ShowComboSummary(combo.Count, combo.Points);
                break;
            case ActorKilled killed:
                Audio.Play(killed.Victim.Definition.Sounds.Death, killed.Victim.Position);
                _effects.BloodSpray(WorldRenderer.ToXna(killed.Victim.Position), WorldRenderer.ToXna(killed.Direction), 18, Blood(killed.Victim));
                _effects.BloodPool(WorldRenderer.ToXna(killed.Victim.Position + killed.Direction * 8f), Blood(killed.Victim), killed.Victim.Radius / 11f);
                if (_gore.Killed(killed, _effects, Session.Assets, Blood(killed.Victim), colors.Actor)) Audio.Play(Sounds.Tear, killed.Victim.Position);
                if (killed.Method != HitMethod.Execution) Impact(Feel.Kill, killed.Killer, killed.Victim, killed.Direction);
                if (killed.Victim == _lockTarget) _lockTarget = null;
                break;
            case ExecutionStrike strike:
                if (!strike.Shot) Audio.Play(strike.Weapon.Sounds.Hit ?? Sounds.Impact, strike.Victim.Position);
                Flash(strike.Victim);
                GoreSound gore = _gore.Strike(strike, _effects, Session.Assets, Blood(strike.Victim), colors.Actor);
                if (gore == GoreSound.Crush) Audio.Play(Sounds.Crush, strike.Victim.Position);
                else if (gore == GoreSound.Tear) Audio.Play(Sounds.Tear, strike.Victim.Position);
                Impact(strike.Final ? Feel.ExecutionFinish : Feel.ExecutionStrike, strike.Executioner, strike.Victim,
                    ExecutionPose.HeadOf(strike.Victim) - strike.Executioner.Position);
                break;
            // --- ACTION-03 floor rules: plain feedback with existing sounds, to be replaced by real assets ---
            // ACTION-03/E3: the rhythm of the charter replaces these placeholders of each press.
            case StruggleExchange when FxOn:
                break;
            case StruggleExchange exchange:
                if (exchange.AttackerPressed)
                {
                    Audio.Play(exchange.Attacker.ExecutionWeapon?.Sounds.Hit ?? Sounds.Impact, exchange.Defender.Position, volume: 0.45f);
                    Flash(exchange.Defender);
                }

                if (exchange.DefenderPressed)
                {
                    Audio.Play(Sounds.Bounce, exchange.Defender.Position, volume: 0.5f);
                    Flash(exchange.Attacker);
                }

                if (exchange.Attacker.IsPlayer || exchange.Defender.IsPlayer) _camera.Shake(0.12f);
                break;
            case StruggleEnded { Outcome: TopDown.Core.Ground.StruggleOutcome.DefenderBrokeFree } ended:
                _effects.Smoke(WorldRenderer.ToXna(ended.Attacker.Position), colors.Fx * 0.3f, 3);
                if (FxOn) break;
                Audio.Play(Sounds.Throw, ended.Attacker.Position);
                _camera.Shake(0.45f);
                break;
            // ACTION-03/E1: a pair forms, a counter-attack lands (existing sounds and effects, placeholders too).
            case DuoFormed formed:
                Audio.Play(Sounds.Footstep, formed.Assistant.Position, volume: 0.8f);
                Flash(formed.Assistant);
                break;
            case CounterAttack counter:
                // ACTION-03/E2: a cue of ground.json's "feedback" replaces the E1 sound (audio only, never a noise the AI hears).
                if (!PlayCue($"counter.{counter.Kind}", counter.Target.Position, recover: false) && _director?.Covers($"counter.{counter.Kind}") != true)
                    Audio.Play(counter.Kind == TopDown.Core.Ground.CounterSettings.SecondName ? Sounds.Bounce : Sounds.Impact, counter.Target.Position);
                _effects.Smoke(WorldRenderer.ToXna(counter.Target.Position), colors.Fx * 0.3f, counter.Kind == TopDown.Core.Ground.CounterSettings.SecondName ? 1 : 3);
                if (counter.Defender.IsPlayer && !FxOn) _camera.Shake(0.35f);
                break;
            case CounterRecovered recovered:
                PlayCue($"counter.{recovered.Kind}", recovered.Actor.Position, recover: true);
                break;
            case Reversed reversed:
                _effects.Smoke(WorldRenderer.ToXna(reversed.NewDefender.Position), colors.Fx * 0.3f, 2);
                Flash(reversed.NewAttacker);
                if ((reversed.NewAttacker.IsPlayer || reversed.NewDefender.IsPlayer) && !FxOn) _camera.Shake(0.4f);
                break;
            case GetUpPress { Counted: true } press:
                Audio.Play(Sounds.Footstep, press.Actor.Position, volume: 0.6f);
                break;
            case ActorCameTo awake:
                Flash(awake.Actor);
                break;
            case ActorRose rose:
                _effects.Smoke(WorldRenderer.ToXna(rose.Actor.Position), colors.Fx * 0.2f, 1);
                break;
            case PlayerDied:
                _hud.Clear();
                break;
            case WeaponPickedUp pickedUp:
                Audio.Play(pickedUp.Weapon.Sounds.Pickup ?? Sounds.Pickup, pickedUp.Actor.Position);
                break;
            case WeaponThrown thrown:
                Audio.Play(Sounds.Throw, thrown.Actor.Position);
                break;
            case ThrownWeaponBounced bounced:
                Audio.Play(Sounds.Bounce, bounced.Position, volume: 0.7f);
                break;
            case WeaponEmpty empty:
                Audio.Play(empty.Weapon.Sounds.Empty, empty.Owner.Position);
                if (empty.Owner.IsPlayer) _hud.ShowMessage(T.Get("hud.outOfAmmo"), 1.2f);
                break;
            case DoorHit doorHit:
                Audio.Play(doorHit.Door.Definition.HitSound, doorHit.Door.Hinge);
                _camera.Shake(0.15f);
                break;
            case DoorPushed pushed:
                Audio.Play(pushed.Door.Definition.HitSound, pushed.Door.Hinge, volume: 0.35f);
                break;
            case TileBroken broken:
                Audio.Play(broken.Tile.BreakSound, broken.Position);
                _effects.GlassShards(WorldRenderer.ToXna(broken.Position), colors.Fx);
                break;
            case EnemyAlerted alerted:
                Audio.Play(alerted.Enemy.Definition.Sounds.Alert, alerted.Enemy.Position, volume: 0.6f);
                break;
            case AimStarted aim when _world.Fairness is { } fairness:
                Audio.Play(fairness.Settings.Cues.AimSound, aim.Enemy.Position, volume: fairness.Settings.Cues.AimSoundVolume);
                break;
            case AimSteadied steadied when _world.Fairness is { } fairness:
                Audio.Play(fairness.Settings.Cues.SteadySound, steadied.Enemy.Position, volume: fairness.Settings.Cues.SteadySoundVolume);
                break;
            case ItemCollected collected:
                // Boxes of ammunition and medkits are announced by their loot.
                if (collected.Item.Definition.Loot.Count > 0) break;
                Audio.Play(Sounds.Pickup, collected.Item.Position);
                _hud.ShowMessage(T.Format("hud.collected", ("item", T.Get(collected.Item.Definition.NameKey))), 2.5f);
                break;
            case Activated activated:
                Audio.Play(Sounds.UiSelect, activated.Interactable.Position);
                break;
            case ObjectiveCompleted:
                Audio.Play(Sounds.ObjectiveComplete, channel: AudioChannel.Interface);
                if (_world.Objectives.Current is { } next) _hud.ShowMessage(T.Get(next.TextKey), 3f);
                break;
            case LevelCompleted:
                Audio.Play(Sounds.LevelComplete, channel: AudioChannel.Interface);
                break;
            case MessageRequested message:
                _hud.ShowMessage(T.Get(message.TextKey), message.Duration);
                break;
            case SoundRequested sound:
                Audio.Play(sound.SoundId, sound.Position);
                break;
        }
    }

    private FeelSettings Feel => Session.Content.Game.Feel;

    /// <summary>
    /// ACTION-03/E3: a counter-attack or a reversal of this very step hit this character: the charter shows its accent on
    /// the bodies themselves, so the whole game is not frozen for it (no hitstop: the simulation, the inputs and the
    /// AI go on).
    /// </summary>
    private bool LocalAccent(Actor target) =>
        FxOn && _director!.Visual && target.Ground is { } state && state.CounterAt == _world.Time && state.Counter is not null;

    /// <summary>ACTION-03/E3: what the charter asks for now: sounds, jolts of the drawn view (player involved), dust, flashes.</summary>
    private void PlayFx(TopDown.Core.Presentation.Impacts.ImpactDirector director)
    {
        foreach (TopDown.Core.Presentation.Impacts.FxCue cue in director.Drain())
        {
            switch (cue.Kind)
            {
                case TopDown.Core.Presentation.Impacts.FxKind.Sound:
                    Audio.Play(cue.Sound, cue.Position, volume: cue.Amount, pitchVariation: 0.04f);
                    break;
                case TopDown.Core.Presentation.Impacts.FxKind.Shake when cue.Player:
                    _camera.Jolt(WorldRenderer.ToXna(cue.Direction), cue.Amount);
                    // The whole image kicks too (stress on), harder for heavier blows (a shake of 4 is a full kick).
                    _stress?.Kick(cue.Direction, cue.Amount / 4f, _world.Time);
                    break;
                case TopDown.Core.Presentation.Impacts.FxKind.Dust:
                    _effects.Smoke(WorldRenderer.ToXna(cue.Position), _renderer.Colors.Fx * 0.3f, Math.Max(1, (int)cue.Amount));
                    break;
                case TopDown.Core.Presentation.Impacts.FxKind.Flash:
                    Flash(cue.Actor);
                    break;
            }
        }
    }

    /// <summary>ACTION-03/E3: the accents chosen with Y or --ground-fx (all, visual, sound, off).</summary>
    private void ApplyFxMode()
    {
        if (_director is null) return;
        string mode = Host.Ground.Fx ?? GroundChoice.FxModes[0];
        _director.Visual = mode is "all" or "visual";
        _director.Sound = mode is "all" or "sound";
    }

    /// <summary>
    /// A creature lying in wait gives itself away now and then (breathing, clicking), only when the
    /// player is close enough to hear it.
    /// </summary>
    private void PlayIdleSound(Actor actor)
    {
        if (actor.Definition.Sounds.Idle is not { } sound || actor.Brain is not { State: AiState.Ambush or AiState.Dormant or AiState.Idle }) return;
        if (NVector2.Distance(actor.Position, _world.Player.Position) > IdleSoundDistance) return;
        if (_nextIdleSound.TryGetValue(actor, out float next) && _time < next) return;
        if (_nextIdleSound.ContainsKey(actor)) Audio.Play(sound, actor.Position, volume: 0.7f);
        _nextIdleSound[actor] = _time + 2.8f + (actor.Id % 4) * 0.45f;
    }

    private readonly Dictionary<Actor, float> _nextIdleSound = new();
    private const float IdleSoundDistance = 300f;

    /// <summary>Hitstop and camera shake, only for impacts the player takes part in.</summary>
    private void Impact(ImpactFeel feel, Actor? source, Actor target, NVector2 direction)
    {
        bool playerHurt = target.IsPlayer;
        if (!playerHurt && source is not { IsPlayer: true }) return;
        ImpactFeel applied = playerHurt ? Feel.PlayerHurt : feel;
        _hitstop = MathF.Min(Feel.MaxHitstop, MathF.Max(_hitstop, applied.Hitstop));
        _camera.Shake(applied.Shake);
        _camera.Punch(WorldRenderer.ToXna(direction), applied.Punch);
        // A strobing backdrop is a flashing effect: the player can turn those off in the settings.
        if (applied.Backdrop > 0f && Host.Settings.Flashes && applied.Backdrop > _backdropFlash)
            _backdropFlash = _backdropLength = applied.Backdrop;
    }

    /// <summary>The theme background, or its flash colour every other 1/30 s while a strobe runs (lit from the first frame).</summary>
    private Color Backdrop() =>
        _backdropFlash > 0f && _renderer.Colors.BackdropFlash is { } flash && (int)((_backdropLength - _backdropFlash) * BackdropStrobeRate) % 2 == 0
            ? flash
            : _renderer.Colors.Background;

    private const float BackdropStrobeRate = 30f;

    private void Flash(Actor actor) => _flashUntil[actor] = _time + Feel.HitFlash;

    /// <summary>ACTION-03/E2: sound variants of the floor feedback cues, without immediate repetition.</summary>
    private readonly TopDown.Core.Presentation.CuePicker _cues = new();

    /// <summary>
    /// ACTION-03/E2: plays a feedback cue of ground.json at the event (impact and voice) or at its end (recovery), once.
    /// False when the settings have no such cue (the caller keeps the E1 sound). Audio only: no noise of the simulation.
    /// </summary>
    private bool PlayCue(string cue, NVector2 position, bool recover)
    {
        if (_world.Ground is not { } ground || !ground.Settings.Feedback.TryGetValue(cue, out TopDown.Core.Ground.FeedbackCueSettings? settings)) return false;
        // A cue without any sound (preset "e1", "coup-bas-son-e1") leaves the E1 sound.
        if ((recover ? settings.Recover.Count : settings.Impact.Count + settings.Voice.Count) == 0) return false;
        foreach (string id in _cues.Pick(cue, settings, recover, _world.Time)) Audio.Play(id, position, volume: settings.Volume, pitchVariation: 0.04f);
        return true;
    }

    private float FlashAmount(Actor actor) =>
        Feel.HitFlash > 0f && _flashUntil.TryGetValue(actor, out float until) ? Math.Clamp((until - _time) / Feel.HitFlash, 0f, 1f) : 0f;

    private static NVector2 FromTo(Actor from, Actor to)
    {
        NVector2 delta = to.Position - from.Position;
        return delta.LengthSquared() > 0.0001f ? NVector2.Normalize(delta) : NVector2.UnitX;
    }

    private Color Blood(Actor actor) =>
        ColorParser.Parse(actor.Definition.Sprites.BloodTint, Color.White).MultiplyBy(_renderer.Colors.Blood);

    /// <summary>Footsteps follow the legs animation events of the player.</summary>
    private void PlayFootsteps()
    {
        Actor player = _world.Player;
        if (Sounds.Footstep is null || player.Definition.Sprites.Legs is not { } legs || !player.IsAlive) return;
        if (!Session.Content.Assets.Animations.TryGetValue(legs, out AnimationDefinition? animation) || animation.Events.Count == 0) return;
        int frames = Session.Assets.FrameCount(legs);
        int frame = (int)(WorldRenderer.LegAnimationTime(player) / MathF.Max(0.01f, animation.FrameDuration)) % Math.Max(1, frames);
        if (frame != _lastLegFrame && animation.Events.TryGetValue(frame.ToString(System.Globalization.CultureInfo.InvariantCulture), out string? name) && name == "footstep")
            Audio.Play(Sounds.Footstep, player.Position, volume: 0.35f);
        _lastLegFrame = frame;
    }

    private bool IsVisible(Actor actor)
    {
        if (!_post.Settings.HideUnseenActors || actor.IsPlayer) return true;
        return _visibility.TryGetValue(actor, out bool visible) && visible;
    }

    private void UpdateVisibility()
    {
        if (!_post.Settings.HideUnseenActors) return;
        Actor player = _world.Player;
        foreach (Actor actor in _world.Actors)
        {
            if (actor.IsPlayer) continue;
            bool near = NVector2.Distance(actor.Position, player.Position) < 44f;
            _visibility[actor] = near || _world.Physics.HasLineOfSight(player.Position, actor.Position, Blocking.Vision);
        }
    }

    private void UpdateViewport()
    {
        Rectangle bounds = Host.GraphicsDevice.Viewport.Bounds;
        if (_world.Fairness is { ThreatFramingActive: true } threatened)
        {
            // Variant D: the view at rest is the one of A, as drawn on this screen; the threats widen it.
            CameraSettings camera = Session.Content.Game.Camera;
            float rest = Camera2D.RestZoom(bounds.Height, camera, Host.Settings.Zoom, _post.Settings.PixelArt);
            ThreatFraming threats = threatened.Threats;
            threats.RestHalfSize = new NVector2(bounds.Width, bounds.Height) * 0.5f / MathF.Max(0.0001f, rest);
            float scale = MathHelper.Lerp(threats.PreviousScale, threats.Scale, Math.Clamp(_accumulator / Step, 0f, 1f));
            _camera.SetViewportScaled(bounds.Width, bounds.Height, camera, Host.Settings.Zoom, _post.Settings.PixelArt, scale,
                Host.Fairness.PixelZoom ?? threatened.Settings.Framing.PixelZoom);
            return;
        }

        if (_world.Fairness is { FramingActive: true } fairness)
        {
            // The framing is simulation state: the camera only draws it, between two steps.
            FramingDirector director = fairness.Director;
            float viewHeight = MathHelper.Lerp(director.PreviousViewHeight, director.ViewHeight, Math.Clamp(_accumulator / Step, 0f, 1f));
            _camera.SetViewport(bounds.Width, bounds.Height, Session.Content.Game.Camera, Host.Settings.Zoom, _post.Settings.PixelArt,
                viewHeight, Host.Fairness.PixelZoom ?? fairness.Settings.Framing.PixelZoom);
            return;
        }

        _camera.SetViewport(bounds.Width, bounds.Height, Session.Content.Game.Camera, Host.Settings.Zoom, _post.Settings.PixelArt);
    }

    // ------------------------------------------------------------------ framing experiment (ACTION-02)

    /// <summary>Variant D: how far the camera may lean toward the cursor and still show every threat.</summary>
    private (Vector2 Min, Vector2 Max)? ThreatLeanBounds()
    {
        if (_world.Fairness is not { ThreatFramingActive: true } fairness || !fairness.Settings.Threats.KeepThreatsInView) return null;
        NVector2 half = new NVector2(_camera.ViewportSize.X, _camera.ViewportSize.Y) * 0.5f / MathF.Max(0.0001f, _camera.Zoom);
        if (fairness.Threats.CentreBounds(half) is not { } bounds) return null;
        return (WorldRenderer.ToXna(bounds.Min), WorldRenderer.ToXna(bounds.Max));
    }

    /// <summary>Gives the new world the preset and the variant chosen so far.</summary>
    private void ApplyFairnessChoices()
    {
        if (_world.Fairness is not { } fairness || Session.Content.Fairness is not { } catalog) return;
        FairnessChoices choices = Host.Fairness;
        if (choices.Preset >= catalog.Presets.Count) choices.Preset = -1;
        FairnessSettings settings = choices.Preset >= 0 ? catalog.Presets[choices.Preset].Settings : catalog.Settings;
        if (!ReferenceEquals(settings, fairness.Settings)) fairness.Apply(settings);
        fairness.Variant = choices.Variant ?? settings.Variant;
    }

    /// <summary>1, 2, 3, 4: variant A, B, C, D. 5: next preset. 6: next pixel zoom. 0: label on or off.</summary>
    private void HandleFairnessKeys()
    {
        if (_world.Fairness is not { } fairness || Session.Content.Fairness is not { } catalog) return;
        FairnessChoices choices = Host.Fairness;
        if (Input.KeyPressed(Microsoft.Xna.Framework.Input.Keys.D1)) choices.Variant = FairnessVariant.A;
        if (Input.KeyPressed(Microsoft.Xna.Framework.Input.Keys.D2)) choices.Variant = FairnessVariant.B;
        if (Input.KeyPressed(Microsoft.Xna.Framework.Input.Keys.D3)) choices.Variant = FairnessVariant.C;
        if (Input.KeyPressed(Microsoft.Xna.Framework.Input.Keys.D4)) choices.Variant = FairnessVariant.D;
        if (Input.KeyPressed(Microsoft.Xna.Framework.Input.Keys.D0)) choices.ShowLabel = !choices.ShowLabel;
        if (Input.KeyPressed(Microsoft.Xna.Framework.Input.Keys.D6))
        {
            PixelZoomMode[] modes = Enum.GetValues<PixelZoomMode>();
            PixelZoomMode current = choices.PixelZoom ?? fairness.Settings.Framing.PixelZoom;
            choices.PixelZoom = modes[(Array.IndexOf(modes, current) + 1) % modes.Length];
        }

        if (Input.KeyPressed(Microsoft.Xna.Framework.Input.Keys.D5) && catalog.Presets.Count > 0)
        {
            choices.Preset = choices.Preset + 1 >= catalog.Presets.Count ? -1 : choices.Preset + 1;
            // A preset may come with its own variant: it applies unless one was chosen by hand.
        }

        FairnessVariant before = fairness.Variant;
        ApplyFairnessChoices();
        if (fairness.Variant != before) Log.Info($"Fairness variant {fairness.Variant} at {_world.Time:0.00} s.");
    }

    /// <summary>What is being compared, in one line at the top of the screen.</summary>
    /// <inheritdoc/>
    public override string? CaptureNote => FormattableString.Invariant(
        $"level {Level.Id}; zoom x{_camera.Zoom:0.000} {_camera.PixelZoom.ToString().ToLowerInvariant()}; threat scale {_world.Fairness?.Threats.Scale ?? 1f:0.000}; struggle {(_world.Ground?.StruggleOf(_world.Player) is not null ? "yes" : "no")}; stress {_stress?.Level ?? 0f:0.00} danger {_stress?.Danger ?? 0f:0.00}; paused {(_paused ? "yes" : "no")}; executing {(_world.Player.State == ActorState.Executing ? "yes" : "no")}");

    private void DrawFairnessLabel(SpriteBatch batch, Rectangle screen)
    {
        if (_world.Fairness is not { } fairness || Session.Content.Fairness is not { } catalog) return;
        if (!Host.Fairness.ShowLabel || !fairness.Settings.ShowLabel) return;
        string preset = Host.Fairness.Preset >= 0 ? catalog.Presets[Host.Fairness.Preset].Name : "base";
        float viewHeight = fairness.FramingActive ? fairness.Director.ViewHeight
            : fairness.ThreatFramingActive ? fairness.Threats.HalfSize.Y * 2f : Session.Content.Game.Camera.ViewHeight;
        string text = FormattableString.Invariant(
            $"ACTION-02  {fairness.Variant}  [{preset}]  {_camera.PixelZoom.ToString().ToLowerInvariant()} x{_camera.Zoom:0.00}  {viewHeight:0}");
        // INTEGRATION-01/E1, S3: under the floor rules' banner when a floor pack draws one (same condition as Draw).
        float top = DiagnosticBanners.FairnessTop(Session.Ui.Scale, groundBanner: Session.Content.Ground is not null);
        Session.Ui.Text(batch, text, new Vector2(screen.Width * 0.5f, top), DiagnosticBanners.TextSize, Color.White * 0.8f, Align.Center, shadow: 1f);
    }

    /// <summary>
    /// The aim preparation of the enemies, drawn in the world: a short line from the weapon that grows with the
    /// preparation and a glint on it, both brighter once the aim has steadied.
    /// </summary>
    private void DrawAimCues(SpriteBatch batch, float alpha)
    {
        if (_world.Fairness is not { EngagementActive: true } fairness) return;
        AimCueSettings cues = fairness.Settings.Cues;
        if (cues.AimLineLength <= 0f && !cues.Glint) return;
        Color color = ColorParser.Parse(cues.Color, Color.White);
        bool begun = false;
        foreach (Actor actor in _world.Actors)
        {
            if (actor.Brain is not { IsAiming: true } brain || !actor.IsAlive || !IsVisible(actor)) continue;
            if (!begun)
            {
                batch.Begin(SpriteSortMode.Deferred, BlendState.Additive, SamplerState.PointClamp, null, RasterizerState.CullNone, null, _camera.SceneTransform);
                begun = true;
            }

            Vector2 position = WorldRenderer.ToXna(NVector2.Lerp(actor.PreviousPosition, actor.Position, alpha));
            var direction = new Vector2(MathF.Cos(actor.Facing), MathF.Sin(actor.Facing));
            Vector2 muzzle = position + direction * (actor.Weapon?.Definition.MuzzleDistance ?? actor.Radius);
            float progress = brain.AimProgress;
            float strength = brain.IsAimSteady ? 1f : 0.3f + 0.5f * progress;
            if (cues.AimLineLength > 0f)
                Primitives.Line(batch, Session.Assets.Pixel, muzzle, muzzle + direction * cues.AimLineLength * (0.35f + 0.65f * progress), color * strength, brain.IsAimSteady ? 2f : 1f);
            if (cues.Glint)
            {
                float size = brain.IsAimSteady ? 5f : 2f + 2f * progress;
                Primitives.FillRect(batch, Session.Assets.Pixel, muzzle - new Vector2(size, 0.5f), new Vector2(size * 2f, 1f), color * strength);
                Primitives.FillRect(batch, Session.Assets.Pixel, muzzle - new Vector2(0.5f, size), new Vector2(1f, size * 2f), color * strength);
            }
        }

        if (begun) batch.End();
    }

    public override void Draw(SpriteBatch batch, float dt)
    {
        float alpha = _paused ? 1f : _accumulator / Step;
        UpdateVisibility();
        _post.BeginScene(Backdrop(), _camera);
        _renderer.Draw(batch, _world, _camera, _effects, _gore, alpha, _time, _isVisible, _flashAmount);
        DrawAimCues(batch, alpha);
        _post.EndScene(batch, _camera, CollectLights(), _paused ? 0f : dt);
        DrawStress(batch);

        Host.Debug.DrawWorld(batch, Session.Assets.Pixel, _world, _camera, _aimWorld);

        Rectangle screen = Host.GraphicsDevice.Viewport.Bounds;
        batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp);
        string levelName = T.Get(Level.NameKey);
        _hud.DrawMarkers(batch, _world, _camera, screen, _isVisible, _time);
        _hud.Draw(batch, _world, screen, _time, levelName);
        if (Session.Content.Ground is not null)
        {
            _groundHud.Draw(batch, _world, _camera, screen, _isVisible);
            _groundHud.DrawBanner(batch, screen, Host.Ground, _world);
        }
        if (_world.Outcome == WorldOutcome.Defeat) _hud.DrawDeath(batch, screen, _outcomeTime);
        if (_world.Outcome == WorldOutcome.Victory)
        {
            _hud.DrawVictory(batch, screen, _world, _time, _levelIndex + 1 < _playlist.Count);
            DrawDifficultyChoice(batch, screen);
        }
        if (_paused) DrawPause(batch, screen);
        DrawFairnessLabel(batch, screen);
        Host.Debug.DrawPanel(batch, Session.Ui, _world, _camera);
        if (!_paused) DrawCrosshair(batch);
        batch.End();
    }

    private IEnumerable<WorldLight> CollectLights()
    {
        _lights.Clear();
        PostEffects post = _post.Settings;
        if (post.Darkness <= 0f) return _lights;

        foreach (LevelLight light in Level.Lights)
        {
            float flicker = light.Flicker > 0f ? 1f - light.Flicker * (0.5f + 0.5f * MathF.Sin(_time * 23f + light.Position.X)) * (float)Random.Shared.NextDouble() : 1f;
            _lights.Add(new WorldLight(WorldRenderer.ToXna(Level.ToWorld(light.Position)), light.Radius * Level.TileSize,
                ColorParser.Parse(light.Color, Color.White), light.Intensity * flicker));
        }

        if (post.PlayerLightRadius > 0f)
        {
            // The light stays on the body after death (dimmer) so the scene does not go black.
            float intensity = post.PlayerLightIntensity * (_world.Player.IsAlive ? 1f : 0.6f);
            _lights.Add(new WorldLight(WorldRenderer.ToXna(_world.Player.Position), post.PlayerLightRadius, Color.White, intensity));
        }

        foreach (TransientLight flash in _effects.Lights)
            _lights.Add(new WorldLight(flash.Position, flash.Radius, flash.Color, flash.Intensity));
        return _lights;
    }

    private void DrawCrosshair(SpriteBatch batch)
    {
        SpriteFrame frame = Session.Assets.Sprite(EffectSprites.Crosshair);
        Vector2 position = _lockTarget is not null || _autopilot is not null ? _camera.WorldToScreen(_aimWorld) : Input.MousePosition;
        float scale = 2f * Session.Ui.Scale;
        Color color = _lockTarget is not null ? _renderer.Colors.Accent : Color.White;
        batch.Draw(frame.Texture, position, frame.Source, color, _lockTarget is not null ? _time * 3f : 0f, frame.Origin, scale, SpriteEffects.None, 0f);
    }

    /// <summary>ACTION-04/E2: the difficulty line of the end-of-level screen (only where the profile has a catalog).</summary>
    private void DrawDifficultyChoice(SpriteBatch batch, Rectangle screen)
    {
        if (Host.Difficulty.Active is not { } chosen) return;
        UiContext ui = Session.Ui;
        bool hasNext = _levelIndex + 1 < _playlist.Count;
        string line = DifficultySelection.Text(T, hasNext ? "difficulty.nextLevel" : "difficulty.nextGame",
            hasNext ? "Difficulty of the next level: {level}" : "Difficulty of the next game: {level}", ("level", DifficultySelection.Label(T, chosen)));
        if (Host.Difficulty.Catalog!.Levels.Count > 1) line = $"< {line} >";
        ui.Text(batch, line, new Vector2(screen.Width * 0.5f, screen.Height * 0.8f), 22f, ui.Colors.Text, Align.Center);
        if (Host.Difficulty.Catalog.Levels.Count > 1)
            ui.Text(batch, DifficultySelection.Text(T, "difficulty.endHint", "Left / right arrows: change"),
                new Vector2(screen.Width * 0.5f, screen.Height * 0.8f + 30f * ui.Scale), 16f, ui.Colors.Text * 0.7f, Align.Center);
    }

    private void DrawPause(SpriteBatch batch, Rectangle screen)
    {
        UiContext ui = Session.Ui;
        batch.Draw(Session.Assets.Pixel, screen, ui.Colors.Shadow * 0.6f);
        ui.Title(batch, T.Get("pause.title"), new Vector2(screen.Width * 0.5f, screen.Height * 0.28f), 56f, ui.Colors.Accent, _time);
        string[] items = ["pause.resume", "pause.restart", "pause.quit"];
        for (int i = 0; i < items.Length; i++)
        {
            Color color = i == _pauseIndex ? ui.Colors.Secondary : ui.Colors.Text;
            var position = new Vector2(screen.Width * 0.5f, screen.Height * 0.45f + i * 46f * ui.Scale);
            Vector2 size = ui.Measure(T.Get(items[i]), 30f);
            var area = new Rectangle((int)(position.X - size.X / 2 - 10), (int)position.Y - 4, (int)size.X + 20, (int)size.Y + 8);
            if (Input.MouseMoved && area.Contains(Input.MousePosition)) _pauseIndex = i;
            ui.Text(batch, (i == _pauseIndex ? "> " : "") + T.Get(items[i]), position, 30f, color, Align.Center);
        }
    }

    /// <summary>ACTION-03/E3: red edges that pulse with the heartbeat while the player is under pressure on the floor.</summary>
    private void DrawStress(SpriteBatch batch)
    {
        if (_stress is not { } stress || _director?.Visual != true) return;
        float red = Host.StressRed;
        float alpha = stress.Vignette(_world.Time, red), veil = stress.Veil(red);
        if (alpha <= 0.002f && veil <= 0.002f) return;
        Rectangle screen = Host.GraphicsDevice.Viewport.Bounds;
        batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp);
        // ACTION-03/E4: under the edges, a dark red veil over the whole picture at high danger (none in E3).
        if (veil > 0.002f)
            batch.Draw(Session.Assets.Pixel, screen, ColorParser.Parse(stress.Settings.VeilColor, new Color(42, 0, 0)) * veil);
        if (alpha > 0.002f)
        {
            Color color = ColorParser.Parse(stress.Settings.VignetteColor, new Color(138, 0, 0)) * alpha;
            // ACTION-03/E4: the edges creep toward the middle: the vignette is drawn in a smaller rectangle and the bands
            // around it are filled with its outer colour (its border is fully opaque, so there is no seam). Spread 0 = E3.
            float spread = stress.Spread(red);
            int dx = (int)MathF.Round(screen.Width * spread / 2f), dy = (int)MathF.Round(screen.Height * spread / 2f);
            Rectangle inner = new(screen.X + dx, screen.Y + dy, screen.Width - 2 * dx, screen.Height - 2 * dy);
            batch.Draw(Session.Assets.Vignette, inner, color);
            if (dx > 0 || dy > 0)
            {
                batch.Draw(Session.Assets.Pixel, new Rectangle(screen.X, screen.Y, screen.Width, dy), color);
                batch.Draw(Session.Assets.Pixel, new Rectangle(screen.X, inner.Bottom, screen.Width, screen.Bottom - inner.Bottom), color);
                batch.Draw(Session.Assets.Pixel, new Rectangle(screen.X, inner.Y, dx, inner.Height), color);
                batch.Draw(Session.Assets.Pixel, new Rectangle(inner.Right, inner.Y, screen.Right - inner.Right, inner.Height), color);
            }
        }

        batch.End();
    }

    public override void Dispose()
    {
        Host.Tremor = Microsoft.Xna.Framework.Vector2.Zero;
        _post.Dispose();
    }
}
