using System.Numerics;
using TopDown.Core.Definitions;
using TopDown.Core.Ground;
using TopDown.Core.World;
using static TopDown.Tests.Action03Support;
using static TopDown.Tests.TestContent;

namespace TopDown.Tests;

/// <summary>
/// ACTION-03/E0, the behaviour before the prototype (mengpo1/pain#27): a floored character gets up by itself
/// after a timer that any new knock-down overwrites. These tests describe what exists and must keep passing
/// wherever the experimental floor rules are not loaded (shipped action, noct and signal).
/// </summary>
public class Action03BaseBehaviourTests
{
    private static (GameWorld World, Actor Target) Scene(DefinitionSet? definitions = null)
    {
        GameWorld world = Arena(definitions ?? TestContent.Definitions(), actors: Enemy("dummy", 5f, 3));
        return (world, world.Actors[1]);
    }

    /// <summary>Seconds until the character leaves <see cref="ActorState.KnockedDown"/>, then until it is active.</summary>
    private static (float Down, float Up) TimeToRise(GameWorld world, Actor target, float limit = 20f)
    {
        float start = world.Time, down = -1f;
        while (world.Time - start < limit)
        {
            world.Step(Dt, default);
            if (down < 0f && target.State != ActorState.KnockedDown) down = world.Time - start;
            if (target.State == ActorState.Active) return (down, world.Time - start);
        }

        return (down, -1f);
    }

    [Theory]
    [InlineData(HitMethod.Melee, "unarmed", 2.2f)]
    [InlineData(HitMethod.Thrown, "thrown", 2.5f)]
    [InlineData(HitMethod.Door, "door", 2.6f)]
    [InlineData(HitMethod.Melee, "blunt", 3f)]
    public void Without_the_rules_a_floored_character_gets_up_by_itself_whatever_the_cause(HitMethod method, string damageType, float duration)
    {
        (GameWorld world, Actor target) = Scene();
        Floor(world, target, method, damageType, duration);
        Assert.Equal(ActorState.KnockedDown, target.State);
        Assert.Null(target.Ground);

        (float down, float up) = TimeToRise(world, target);

        Assert.InRange(down, duration - Dt, duration + 2 * Dt);
        Assert.InRange(up - down, target.Definition.GetUpDuration - Dt, target.Definition.GetUpDuration + 2 * Dt);
    }

    [Theory]
    [InlineData(3f, 1.5f)]
    [InlineData(1.5f, 3f)]
    public void Without_the_rules_a_new_knock_down_overwrites_the_timer_shorter_or_longer(float first, float second)
    {
        (GameWorld world, Actor target) = Scene();
        Floor(world, target, HitMethod.Melee, "unarmed", first);
        Run(world, 1f);
        Floor(world, target, HitMethod.Melee, "unarmed", second);

        (float down, _) = TimeToRise(world, target);

        // Counted from the second hit: the first timer is forgotten, not added and not kept when longer.
        Assert.InRange(down, second - Dt, second + 2 * Dt);
    }

    [Fact]
    public void Without_the_rules_a_knock_down_is_never_shorter_than_the_minimum()
    {
        (GameWorld world, Actor target) = Scene();
        Floor(world, target, HitMethod.Melee, "unarmed", 0.2f);

        (float down, _) = TimeToRise(world, target);

        Assert.InRange(down, 1.2f - Dt, 1.2f + 2 * Dt);
    }

    [Fact]
    public void Without_the_rules_an_interrupted_execution_leaves_the_victim_down_for_a_moment_then_it_gets_up()
    {
        (GameWorld world, Actor target) = Scene();
        Floor(world, target, HitMethod.Thrown, "thrown", 0.3f);
        world.Player.Position = target.Position - new Vector2(22f, 0f);
        Run(world, 1.15f);
        Engage(world);
        Assert.Equal(ActorState.BeingExecuted, target.State);
        // The executioner is staggered: its victim goes back to the floor, never straight back up.
        world.Player.Stun(0.5f);
        Assert.Equal(ActorState.KnockedDown, target.State);

        (float down, _) = TimeToRise(world, target);

        Assert.InRange(down, 0.6f - Dt, 0.6f + 2 * Dt);
    }

    [Fact]
    public void Without_the_rules_the_victim_of_an_execution_can_do_nothing()
    {
        (GameWorld world, Actor target) = Scene();
        Floor(world, target, HitMethod.Thrown, "thrown", 5f);
        world.Player.Position = target.Position - new Vector2(22f, 0f);
        Engage(world);

        // No press of anybody changes anything: three blows, the last one kills.
        Mash(world, 3f, playerRate: 0f);

        Assert.False(target.IsAlive);
        Assert.Null(world.Ground);
        Assert.Empty(Events<StruggleStarted>(world));
    }

    /// <summary>The same scripted fight with no settings, and with settings that are switched off: the same world.</summary>
    [Fact]
    public void Settings_that_are_switched_off_change_nothing()
    {
        string Trace(DefinitionSet definitions)
        {
            GameWorld world = Arena(definitions, actors: [Enemy("brawler", 6f, 3), Enemy("thug", 10f, 3, weapon: "none")]);
            var trace = new System.Text.StringBuilder();
            for (int i = 0; i < 1200; i++)
            {
                var commands = new PlayerCommands
                {
                    AimTarget = world.Actors[1].Position, AttackPressed = i % 40 == 0, InteractPressed = i % 55 == 7,
                    StrugglePressed = i % 9 == 0, Move = i < 200 ? Vector2.UnitX : Vector2.Zero,
                };
                world.Step(Dt, commands);
                if (i % 20 == 0)
                {
                    foreach (Actor actor in world.Actors)
                        trace.Append(System.Globalization.CultureInfo.InvariantCulture, $"{actor.State}:{actor.Position.X:F3},{actor.Position.Y:F3},{actor.Health:F0};");
                    trace.Append('|');
                }
            }

            return trace.ToString();
        }

        string reference = Trace(Action03Support.Definitions(ground: false));
        string off = Trace(Action03Support.Definitions(s => s.Enabled = false));
        string on = Trace(Action03Support.Definitions());

        Assert.Equal(reference, off);
        Assert.Contains("BeingExecuted", reference);
        // The scene is a real test of the rules: switched on, the fight goes differently.
        Assert.NotEqual(reference, on);
    }

    [Fact]
    public void A_world_without_settings_has_no_floor_rules_at_all()
    {
        (GameWorld world, Actor target) = Scene();
        Floor(world, target, HitMethod.Door, "door", 2f);
        Mash(world, 1f, playerRate: 10f);

        Assert.Null(world.Ground);
        Assert.Null(target.Ground);
        Assert.Null(world.Player.Ground);
        Assert.DoesNotContain(world.Events, e => e is ActorFloored or GetUpPress or ActorRose or ActorCameTo or StruggleStarted or StruggleExchange or StruggleEnded);
    }
}

/// <summary>
/// ACTION-03 prototype, on the floor: what floored a character decides whether it is knocked out, and getting up
/// is an effort of distinct presses, for the player and the AI alike.
/// </summary>
public class Action03FloorTests
{
    private static (GameWorld World, Actor Player, Actor Target) Scene(Action<GroundSettings>? configure = null, string enemy = "dummy", string? playerWeapon = null)
    {
        GameWorld world = Arena(Action03Support.Definitions(configure), playerWeapon, Enemy(enemy, 5f, 3));
        return (world, world.Player, world.Actors[1]);
    }

    // --- Causes and consciousness ---

    [Fact]
    public void A_door_knocks_out_for_its_own_duration()
    {
        (GameWorld world, _, Actor target) = Scene();
        Floor(world, target, HitMethod.Door, "door", 2.6f);

        GroundState state = target.Ground!;
        Assert.Equal("door", state.Cause);
        Assert.False(state.Conscious);
        Assert.Equal(2.6f, state.KnockedOutLeft, 3);
        ActorFloored floored = Assert.Single(Events<ActorFloored>(world));
        Assert.True(floored.KnockedOut);

        Steps(world, 311);
        Assert.False(state.Conscious);
        Assert.Empty(Events<ActorCameTo>(world));
        Steps(world, 2);
        Assert.True(state.Conscious);
        Assert.Single(Events<ActorCameTo>(world));
        // Awake, and still on the floor.
        Assert.Equal(ActorState.KnockedDown, target.State);
    }

    [Fact]
    public void A_blunt_blow_that_does_not_kill_knocks_out_for_the_weapon_s_duration()
    {
        (GameWorld world, Actor player, Actor target) = Scene(playerWeapon: "baton");
        player.Position = target.Position - new Vector2(26f, 0f);

        Run(world, 0.1f, Aim(world, target.Position, attack: true));

        Assert.Equal(ActorState.KnockedDown, target.State);
        Assert.Equal("melee:blunt", target.Ground!.Cause);
        Assert.InRange(target.Ground.KnockedOutLeft, 2.5f - 0.1f, 2.5f);
    }

    [Fact]
    public void A_blunt_blow_that_kills_still_kills()
    {
        (GameWorld world, Actor player, Actor target) = Scene(playerWeapon: "bat");
        player.Position = target.Position - new Vector2(26f, 0f);

        Run(world, 0.15f, Aim(world, target.Position, attack: true));

        Assert.False(target.IsAlive);
        Assert.Empty(Events<ActorFloored>(world));
    }

    [Fact]
    public void A_thrown_object_floors_without_knocking_out()
    {
        (GameWorld world, _, Actor target) = Scene(playerWeapon: "bat");

        Run(world, 0.6f, new PlayerCommands { AimTarget = target.Position, PickupOrThrowPressed = true });

        Assert.Equal(ActorState.KnockedDown, target.State);
        Assert.Equal("thrown", target.Ground!.Cause);
        Assert.True(target.Ground.Conscious);
        Assert.False(Assert.Single(Events<ActorFloored>(world)).KnockedOut);
    }

    [Fact]
    public void A_thrown_firearm_floors_without_knocking_out()
    {
        (GameWorld world, _, Actor target) = Scene(playerWeapon: "pistol");

        Run(world, 0.6f, new PlayerCommands { AimTarget = target.Position, PickupOrThrowPressed = true });

        Assert.Equal(ActorState.KnockedDown, target.State);
        Assert.Equal("thrown", target.Ground!.Cause);
        Assert.True(target.Ground.Conscious);
    }

    [Theory]
    [InlineData(1f, true)]
    [InlineData(1.4f, true)]
    [InlineData(1.5f, false)]
    [InlineData(2f, false)]
    public void A_punch_only_knocks_out_above_the_force_threshold(float strength, bool conscious)
    {
        (GameWorld world, Actor player, Actor target) = Scene(s => s.Actors["player"] = new ActorGroundSettings { Strength = strength });
        player.Position = target.Position - new Vector2(22f, 0f);

        Run(world, 0.1f, Aim(world, target.Position, attack: true));

        Assert.Equal(ActorState.KnockedDown, target.State);
        Assert.Equal("melee:unarmed", target.Ground!.Cause);
        Assert.Equal(conscious, target.Ground.Conscious);
        if (!conscious) Assert.InRange(target.Ground.KnockedOutLeft, 1.2f - 0.1f, 1.2f);
    }

    [Fact]
    public void The_resistance_of_the_victim_raises_the_threshold()
    {
        (GameWorld world, Actor player, Actor target) = Scene(s =>
        {
            s.Actors["player"] = new ActorGroundSettings { Strength = 2f };
            s.Actors["dummy"] = new ActorGroundSettings { Resistance = 2f };
        });
        player.Position = target.Position - new Vector2(22f, 0f);

        Run(world, 0.1f, Aim(world, target.Position, attack: true));

        Assert.True(target.Ground!.Conscious);
    }

    [Fact]
    public void An_unknown_cause_uses_the_default_entry_and_the_most_specific_entry_wins()
    {
        (GameWorld world, _, Actor target) = Scene(s =>
        {
            s.Causes["melee"] = new DownCauseSettings { KnockedOut = true, Seconds = 4f };
            s.Causes["default"] = new DownCauseSettings { KnockedOut = true, Seconds = 9f };
        });

        Floor(world, target, HitMethod.Firearm, "bullet");
        Assert.Equal("default", target.Ground!.Cause);
        Assert.Equal(9f, target.Ground.KnockedOutLeft, 3);

        Actor player = world.Player;
        Floor(world, player, HitMethod.Melee, "sharp");
        Assert.Equal("melee", player.Ground!.Cause);
        Assert.Equal(4f, player.Ground.KnockedOutLeft, 3);
    }

    [Fact]
    public void The_duration_and_the_effort_of_a_cause_can_be_scaled()
    {
        (GameWorld world, _, Actor target) = Scene(s => s.Causes["door"] = new DownCauseSettings { KnockedOut = true, Scale = 0.5f, Effort = 2f });

        Floor(world, target, HitMethod.Door, "door", 3f);

        Assert.Equal(1.5f, target.Ground!.KnockedOutLeft, 3);
        Assert.Equal(10f, target.Ground.EffortNeeded, 3);
    }

    [Fact]
    public void A_lighter_fall_never_wakes_a_character_that_is_knocked_out_and_a_heavier_one_extends_it()
    {
        (GameWorld world, _, Actor target) = Scene();
        Floor(world, target, HitMethod.Door, "door", 3f);
        Steps(world, 120);

        Floor(world, target, HitMethod.Thrown, "thrown", 2f);
        Assert.InRange(target.Ground!.KnockedOutLeft, 1.9f, 2.01f);

        Floor(world, target, HitMethod.Door, "door", 2.6f);
        Assert.Equal(2.6f, target.Ground.KnockedOutLeft, 3);
    }

    // --- Getting up ---

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Nobody_gets_up_without_an_effort(bool player)
    {
        (GameWorld world, Actor self, Actor other) = Scene();
        Actor target = player ? self : other;
        Floor(world, target, HitMethod.Thrown, "thrown");

        Steps(world, 120 * 60);

        Assert.Equal(ActorState.KnockedDown, target.State);
        Assert.True(target.Ground!.Conscious);
        Assert.Empty(Events<ActorRose>(world));
    }

    [Fact]
    public void Five_distinct_presses_get_the_player_up_and_give_the_control_back()
    {
        (GameWorld world, Actor player, _) = Scene();
        Floor(world, player, HitMethod.Thrown, "thrown");

        for (int press = 1; press <= 4; press++)
        {
            PressOnce(world);
            Steps(world, 12);
            Assert.Equal(ActorState.KnockedDown, player.State);
            Assert.Equal(press, player.Ground!.Effort, 3);
        }

        PressOnce(world);
        Assert.Equal(ActorState.GettingUp, player.State);
        Assert.Single(Events<ActorRose>(world));

        // Then the character's own get-up time, and the player moves again.
        Steps(world, (int)MathF.Ceiling(player.Definition.GetUpDuration / Dt) + 1);
        Assert.Equal(ActorState.Active, player.State);
        Vector2 before = player.Position;
        Run(world, 0.3f, new PlayerCommands { Move = Vector2.UnitY });
        Assert.True(player.Position.Y > before.Y + 10f);
    }

    [Fact]
    public void Presses_made_while_knocked_out_do_not_count()
    {
        (GameWorld world, Actor player, _) = Scene();
        Floor(world, player, HitMethod.Door, "door", 2f);

        Mash(world, 1.9f, playerRate: 10f);

        Assert.Equal(0f, player.Ground!.Effort);
        Assert.Equal(0, player.Ground.Counted);
        Assert.True(player.Ground.Lost >= 18);
        Assert.All(Events<GetUpPress>(world), press => Assert.False(press.Counted));

        // Once awake, the same presses count.
        Mash(world, 1f, playerRate: 10f, until: () => player.State != ActorState.KnockedDown);
        Assert.Equal(ActorState.GettingUp, player.State);
    }

    [Fact]
    public void Holding_the_key_is_one_press()
    {
        (GameWorld world, Actor player, _) = Scene();
        Floor(world, player, HitMethod.Thrown, "thrown");

        // What a held key gives: one pressed edge, then the button stays down.
        world.Step(Dt, new PlayerCommands { StrugglePressed = true, AttackPressed = true, AttackHeld = true });
        for (int i = 0; i < 600; i++) world.Step(Dt, new PlayerCommands { AttackHeld = true });

        Assert.Equal(1f, player.Ground!.Effort);
        Assert.Equal(ActorState.KnockedDown, player.State);
    }

    [Theory]
    [InlineData(10f, 4f, 8)]
    [InlineData(10f, 8f, 16)]
    [InlineData(10f, 10f, 20)]
    [InlineData(10f, 20f, 20)]
    [InlineData(10f, 120f, 20)]
    [InlineData(6f, 120f, 12)]
    [InlineData(0f, 60f, 120)]
    public void The_cadence_limit_caps_what_counts(float limit, float rate, int expected)
    {
        (GameWorld world, Actor player, _) = Scene(s =>
        {
            s.Presses.MaxPerSecond = limit;
            s.GetUp.Presses = 1000f;
        });
        Floor(world, player, HitMethod.Thrown, "thrown");

        Mash(world, 2f, playerRate: rate);

        // A rate that is not a divisor of the step rate drifts by one step now and then.
        Assert.InRange(player.Ground!.Counted, expected - 1, expected);
        Assert.Equal(player.Ground.Counted, player.Ground.Effort, 3);
    }

    [Fact]
    public void A_press_too_soon_is_lost_not_delayed()
    {
        (GameWorld world, Actor player, _) = Scene(s => s.GetUp.Presses = 1000f);
        Floor(world, player, HitMethod.Thrown, "thrown");

        PressOnce(world);
        Steps(world, 5);
        PressOnce(world);
        Steps(world, 60);

        Assert.Equal(1, player.Ground!.Counted);
        Assert.Equal(1, player.Ground.Lost);
    }

    /// <summary>
    /// Measured (probe P2): under "lost", pressing a little faster than the limit loses every other press, 12/s
    /// counts as 6/s. Under "held" (the default) the early press waits for its turn: faster is never worse.
    /// </summary>
    [Theory]
    [InlineData(EarlyPress.Lost, 12f, 12)]
    [InlineData(EarlyPress.Lost, 15f, 15)]
    [InlineData(EarlyPress.Held, 4f, 8)]
    [InlineData(EarlyPress.Held, 10f, 20)]
    [InlineData(EarlyPress.Held, 12f, 20)]
    [InlineData(EarlyPress.Held, 15f, 20)]
    [InlineData(EarlyPress.Held, 20f, 20)]
    [InlineData(EarlyPress.Held, 120f, 20)]
    public void A_press_too_soon_waits_or_is_lost_as_the_setting_says(EarlyPress early, float rate, int expected)
    {
        (GameWorld world, Actor player, _) = Scene(s =>
        {
            s.Presses.Early = early;
            s.GetUp.Presses = 1000f;
        });
        Floor(world, player, HitMethod.Thrown, "thrown");

        Mash(world, 2f, playerRate: rate);

        Assert.InRange(player.Ground!.Counted, expected - 1, expected);
        Assert.Equal(player.Ground.Counted, player.Ground.Effort, 3);
    }

    [Fact]
    public void The_default_is_that_an_early_press_waits()
    {
        Assert.Equal(EarlyPress.Held, new GroundSettings().Presses.Early);
    }

    [Fact]
    public void Only_one_early_press_waits_and_it_counts_at_the_first_instant_allowed()
    {
        (GameWorld world, Actor player, _) = Scene(s =>
        {
            s.Presses.Early = EarlyPress.Held;
            s.GetUp.Presses = 1000f;
        });
        Floor(world, player, HitMethod.Thrown, "thrown");

        PressOnce(world);
        float first = player.Ground!.LastPressTime;
        Steps(world, 2);
        PressOnce(world);
        Steps(world, 2);
        PressOnce(world);
        Assert.Equal(1, player.Ground.Counted);
        Steps(world, 60);

        Assert.Equal(2, player.Ground.Counted);
        Assert.Equal(1, player.Ground.Lost);
        Assert.Equal(0.1f, player.Ground.LastPressTime - first, 3);
    }

    [Fact]
    public void Holding_the_key_is_still_one_press_when_early_presses_wait()
    {
        (GameWorld world, Actor player, _) = Scene(s => s.Presses.Early = EarlyPress.Held);
        Floor(world, player, HitMethod.Thrown, "thrown");

        world.Step(Dt, new PlayerCommands { StrugglePressed = true, AttackPressed = true, AttackHeld = true });
        for (int i = 0; i < 600; i++) world.Step(Dt, new PlayerCommands { AttackHeld = true });

        Assert.Equal(1f, player.Ground!.Effort);
    }

    /// <summary>A press made before being knocked out is not kept for the awakening.</summary>
    [Fact]
    public void A_waiting_press_does_not_survive_being_knocked_out()
    {
        (GameWorld world, Actor player, _) = Scene(s =>
        {
            s.Presses.Early = EarlyPress.Held;
            s.GetUp.Presses = 1000f;
        });
        Floor(world, player, HitMethod.Thrown, "thrown");
        PressOnce(world);
        Steps(world, 2);
        PressOnce(world);

        Floor(world, player, HitMethod.Door, "door", 0.5f);
        Steps(world, 120);

        Assert.True(player.Ground!.Conscious);
        Assert.Equal(1, player.Ground.Counted);
        Assert.Equal(0f, player.Ground.Effort);
    }

    /// <summary>A press that waited while getting up is not spent in the struggle that follows, nor the other way round.</summary>
    [Fact]
    public void A_waiting_press_does_not_pass_from_one_situation_to_the_next()
    {
        (GameWorld world, Actor player, _) = Scene(s =>
        {
            s.Presses.Early = EarlyPress.Held;
            s.GetUp.Presses = 2f;
        });
        Floor(world, player, HitMethod.Thrown, "thrown");
        PressOnce(world);
        Steps(world, 11);
        // The second press completes the effort; a third one, too early, would wait.
        PressOnce(world);
        PressOnce(world);
        Assert.Equal(ActorState.GettingUp, player.State);

        Steps(world, 120);
        Floor(world, player, HitMethod.Thrown, "thrown");
        Steps(world, 60);

        Assert.Equal(0f, player.Ground!.Effort);
    }

    /// <summary>The AI's rate is its setting whatever the length of a simulation step (measured by probe P6 before the fix).</summary>
    [Theory]
    [InlineData(30)]
    [InlineData(60)]
    [InlineData(120)]
    [InlineData(240)]
    public void The_AI_presses_at_its_rate_whatever_the_step_length(int stepsPerSecond)
    {
        (GameWorld world, _, Actor target) = Scene(s =>
        {
            s.Actors["default"].PressRate = 3.5f;
            s.Actors["default"].Reaction = 0.3f;
            s.GetUp.Presses = 13f;
        });
        Floor(world, target, HitMethod.Thrown, "thrown");

        float dt = 1f / stepsPerSecond;
        while (target.State == ActorState.KnockedDown && world.Time < 10f) world.Step(dt, default);

        // First press after the reaction time, then twelve intervals.
        float expected = 0.3f + 12f / 3.5f;
        Assert.InRange(world.Time, expected - 1e-3f, expected + 2f * dt + 1e-3f);
    }

    /// <summary>
    /// The same presses in real time, grouped as a display at 30, 60 or 120 frames per second would deliver them
    /// (the play screen keeps a press for the first simulation step of the frame): the same effort.
    /// </summary>
    [Theory]
    [InlineData(4)]
    [InlineData(2)]
    [InlineData(1)]
    public void The_effort_does_not_depend_on_the_frame_rate(int stepsPerFrame)
    {
        (GameWorld world, Actor player, _) = Scene(s => s.GetUp.Presses = 1000f);
        Floor(world, player, HitMethod.Thrown, "thrown");

        // A press every 0.15 s of real time for 3 s.
        bool pending = false;
        for (int step = 0; step < 360; step++)
        {
            if (step % 18 == 0) pending = true;
            bool frameStart = step % stepsPerFrame == 0;
            world.Step(Dt, new PlayerCommands { StrugglePressed = pending && frameStart });
            if (frameStart) pending = false;
        }

        Assert.Equal(20, player.Ground!.Counted);
    }

    [Fact]
    public void The_fall_itself_can_take_a_moment_before_presses_count()
    {
        (GameWorld world, Actor player, _) = Scene(s => s.GetUp.Delay = 0.25f);
        Floor(world, player, HitMethod.Thrown, "thrown");

        Mash(world, 0.24f, playerRate: 10f);
        Assert.Equal(0f, player.Ground!.Effort);

        Mash(world, 0.2f, playerRate: 10f);
        Assert.True(player.Ground.Effort >= 1f);
    }

    [Fact]
    public void A_new_fall_loses_the_effort_made_so_far_when_the_setting_says_so()
    {
        foreach (bool reset in new[] { true, false })
        {
            (GameWorld world, Actor player, _) = Scene(s => s.GetUp.ResetOnHit = reset);
            Floor(world, player, HitMethod.Thrown, "thrown");
            Mash(world, 0.35f, playerRate: 10f);
            Assert.Equal(4f, player.Ground!.Effort);

            Floor(world, player, HitMethod.Thrown, "thrown");

            Assert.Equal(reset ? 0f : 4f, player.Ground.Effort);
        }
    }

    [Fact]
    public void The_AI_gets_up_at_its_own_press_rate_after_its_reaction_time()
    {
        (GameWorld world, _, Actor target) = Scene(s => s.Actors["dummy"] = new ActorGroundSettings { PressRate = 4f, Reaction = 0.3f });
        Floor(world, target, HitMethod.Thrown, "thrown");
        float start = world.Time;

        Mash(world, 5f, until: () => target.State != ActorState.KnockedDown);

        // First press after the reaction time, then four more at 4 per second.
        Assert.InRange(world.Time - start, 0.3f + 4 * 0.25f, 0.3f + 4 * 0.25f + 3 * Dt);
        Assert.Equal(5, target.Ground!.Counted);
        Assert.Equal(5, Events<GetUpPress>(world).Count(p => p.Counted));
    }

    [Fact]
    public void The_AI_does_not_press_while_knocked_out_and_reacts_after_coming_to()
    {
        (GameWorld world, _, Actor target) = Scene(s => s.Actors["dummy"] = new ActorGroundSettings { PressRate = 5f, Reaction = 0.2f });
        Floor(world, target, HitMethod.Door, "door", 1f);
        float start = world.Time;

        Mash(world, 5f, until: () => target.State != ActorState.KnockedDown);

        Assert.Equal(0, target.Ground!.Lost);
        Assert.InRange(world.Time - start, 1f + 0.2f + 4 * 0.2f - Dt, 1f + 0.2f + 4 * 0.2f + 4 * Dt);
    }

    [Fact]
    public void The_AI_cannot_press_faster_than_the_limit_of_everybody()
    {
        (GameWorld world, _, Actor target) = Scene(s =>
        {
            s.Actors["dummy"] = new ActorGroundSettings { PressRate = 50f, Reaction = 0f };
            s.GetUp.Presses = 1000f;
        });
        Floor(world, target, HitMethod.Thrown, "thrown");

        Steps(world, 240);

        Assert.InRange(target.Ground!.Counted, 19, 20);
    }

    [Fact]
    public void The_irregular_presses_of_the_AI_do_not_shift_the_world_s_random_draws()
    {
        int Draw(float jitter)
        {
            (GameWorld world, _, Actor target) = Scene(s =>
            {
                s.Actors["dummy"] = new ActorGroundSettings { PressRate = 4f, Reaction = 0.1f };
                s.Ai.Jitter = jitter;
            });
            Floor(world, target, HitMethod.Thrown, "thrown");
            Steps(world, 400);
            Assert.Equal(ActorState.Active, target.State);
            return world.Random.Next();
        }

        Assert.Equal(Draw(0f), Draw(0.5f));
    }

    [Fact]
    public void Getting_up_can_tire_when_the_setting_says_so()
    {
        (GameWorld world, Actor player, _) = Scene(s =>
        {
            s.GetUp.UsesEndurance = true;
            s.Fatigue.PerPress = 0.2f;
            s.Fatigue.Floor = 0.5f;
            s.Fatigue.Recovery = 0f;
        });
        Floor(world, player, HitMethod.Thrown, "thrown");

        Mash(world, 0.25f, playerRate: 10f);

        // Three presses weighing 1, then 0.9, then 0.8.
        Assert.Equal(2.7f, player.Ground!.Effort, 3);
        Assert.Equal(0.4f, player.Ground.Endurance, 3);
    }

    /// <summary>By default getting up is not a matter of endurance, however tiring a struggle is set to be.</summary>
    [Fact]
    public void Getting_up_does_not_tire_unless_the_setting_says_so()
    {
        (GameWorld world, Actor player, _) = Scene(s =>
        {
            s.Fatigue.PerPress = 0.2f;
            s.Fatigue.Floor = 0.5f;
            s.Fatigue.Recovery = 0f;
        });
        Floor(world, player, HitMethod.Thrown, "thrown");

        Mash(world, 0.25f, playerRate: 10f);

        Assert.Equal(3f, player.Ground!.Effort, 3);
        Assert.Equal(1f, player.Ground.Endurance, 3);
    }

    /// <summary>Switching the rules off while somebody is down by effort (the prototype's G key restarts the scene, a mod may not).</summary>
    [Fact]
    public void Rules_switched_off_in_play_give_the_automatic_get_up_back()
    {
        (GameWorld world, Actor player, _) = Scene();
        Floor(world, player, HitMethod.Thrown, "thrown");
        Steps(world, 120 * 5);
        Assert.Equal(ActorState.KnockedDown, player.State);

        world.Ground!.Settings.Enabled = false;
        Steps(world, 120);

        Assert.Equal(ActorState.Active, player.State);
        Assert.Empty(Events<ActorRose>(world));
    }

    [Fact]
    public void A_wounded_character_never_gets_up()
    {
        (GameWorld world, _, Actor target) = Scene(enemy: "thug");
        target.Wound(new Hit(100f, "bullet", false, 0f, Vector2.UnitX, 0f, world.Player, HitMethod.Firearm));

        world.Ground!.Press(target);
        Mash(world, 3f, other: target, otherRate: 10f);

        Assert.Equal(ActorState.Wounded, target.State);
        Assert.Equal(GroundRole.None, world.Ground.RoleOf(target));
        Assert.Empty(Events<ActorRose>(world));
    }

    [Fact]
    public void A_dead_character_stays_dead()
    {
        (GameWorld world, _, Actor target) = Scene();
        Floor(world, target, HitMethod.Thrown, "thrown");
        world.Combat.ApplyHit(target, new Hit(100f, "bullet", false, 0f, Vector2.UnitX, 0f, world.Player, HitMethod.Firearm));
        Assert.False(target.IsAlive);

        Mash(world, 2f, other: target, otherRate: 10f);

        Assert.Equal(ActorState.Dead, target.State);
        Assert.Empty(Events<ActorRose>(world));
    }

    [Fact]
    public void A_direct_shot_kills_a_character_on_the_floor_as_before()
    {
        (GameWorld world, Actor player, Actor target) = Scene(playerWeapon: "pistol");
        Floor(world, target, HitMethod.Thrown, "thrown");

        Run(world, 0.3f, Aim(world, target.Position, attack: true));

        Assert.False(target.IsAlive);
        Assert.Equal(HitMethod.Firearm, Event<ActorKilled>(world)!.Method);
    }

    // --- Input conflicts ---

    /// <summary>
    /// The player next to a character that is out for long, then floored itself. With the shipped ACTION get-up
    /// time (0.1 s), shorter than the 0.15 s input buffer: the case where a buffered press could leak.
    /// </summary>
    private static (GameWorld World, Actor Player, Actor Target) Neighbours(Action<GroundSettings>? configure = null)
    {
        (GameWorld world, Actor player, Actor target) = Scene(configure);
        player.Definition.GetUpDuration = 0.1f;
        Floor(world, target, HitMethod.Door, "door", 30f);
        player.Position = target.Position - new Vector2(22f, 0f);
        Floor(world, player, HitMethod.Thrown, "thrown");
        return (world, player, target);
    }

    [Fact]
    public void The_press_that_completes_the_effort_does_not_also_finish_off_a_neighbour_or_swing()
    {
        (GameWorld world, Actor player, Actor target) = Neighbours();

        // The default bindings: the struggle key is also the interact key and the attack button.
        var shared = new PlayerCommands { StrugglePressed = true, InteractPressed = true, AttackPressed = true, AimTarget = target.Position };
        for (int i = 0; i < 5; i++)
        {
            world.Step(Dt, shared);
            Steps(world, 12, new PlayerCommands { AimTarget = target.Position });
        }

        Steps(world, 60, new PlayerCommands { AimTarget = target.Position });

        Assert.Equal(ActorState.Active, player.State);
        Assert.Equal(ActorState.KnockedDown, target.State);
        Assert.Empty(Events<ExecutionStarted>(world));
        Assert.Empty(Events<MeleeSwing>(world));
    }

    [Fact]
    public void Without_the_guard_the_buffered_press_would_finish_off_the_neighbour()
    {
        // Same scene, but the last press is given as interact only, as if the struggle key were another key:
        // the 0.15 s input buffer outlives the 0.1 s get-up and the execution starts. This is the conflict the
        // guard of the previous test removes.
        (GameWorld world, Actor player, Actor target) = Neighbours(s => s.Presses.SwallowAfter = 0f);
        Mash(world, 0.45f, playerRate: 10f, commands: new PlayerCommands { AimTarget = target.Position });
        Assert.Equal(ActorState.GettingUp, player.State);

        Steps(world, 20, new PlayerCommands { InteractPressed = true, AimTarget = target.Position });

        Assert.Single(Events<ExecutionStarted>(world));
    }

    [Fact]
    public void Mashing_on_after_getting_up_does_not_attack_at_once_but_a_later_press_does()
    {
        (GameWorld world, Actor player, Actor target) = Neighbours();
        var shared = new PlayerCommands { StrugglePressed = true, InteractPressed = true, AttackPressed = true, AimTarget = target.Position };
        var idle = new PlayerCommands { AimTarget = target.Position };

        // Seven presses 0.1 s apart: five get up, the next two fall inside the 0.2 s that follow the effort.
        for (int i = 0; i < 7; i++)
        {
            world.Step(Dt, shared);
            Steps(world, 11, idle);
        }

        Assert.Equal(ActorState.Active, player.State);
        Assert.Empty(Events<ExecutionStarted>(world));
        Assert.Empty(Events<MeleeSwing>(world));

        // Half a second later the same key finishes off the neighbour again.
        Steps(world, 60, idle);
        world.Step(Dt, shared);
        Assert.Single(Events<ExecutionStarted>(world));
    }

    [Fact]
    public void A_key_that_is_not_shared_is_never_swallowed()
    {
        (GameWorld world, Actor player, Actor target) = Neighbours();
        Mash(world, 0.45f, playerRate: 10f, commands: new PlayerCommands { AimTarget = target.Position });
        Steps(world, 14, new PlayerCommands { AimTarget = target.Position });
        Assert.Equal(ActorState.Active, player.State);

        // Interact alone, right after getting up (inside the 0.2 s): it is a real interact press.
        world.Step(Dt, new PlayerCommands { InteractPressed = true, AimTarget = target.Position });

        Assert.Single(Events<ExecutionStarted>(world));
    }

    // --- What a fall keeps doing ---

    [Fact]
    public void The_weapon_lost_in_the_fall_stays_on_the_floor_after_getting_up()
    {
        (GameWorld world, Actor player, _) = Scene(playerWeapon: "bat");
        Floor(world, player, HitMethod.Thrown, "thrown");
        Assert.Null(player.Weapon);

        Mash(world, 1f, playerRate: 10f, until: () => player.State == ActorState.Active);

        Assert.Equal(ActorState.Active, player.State);
        Assert.Null(player.Weapon);
        Assert.Contains(world.Weapons, w => w.Weapon.Definition.Id == "bat");
    }

    [Fact]
    public void A_knock_down_scores_once_per_victim_even_when_it_gets_up_and_falls_again()
    {
        DefinitionSet definitions = Action03Support.Definitions(rules: r =>
        {
            r.Score.Enabled = true;
            r.Score.Points["knockdown"] = 100;
        });
        GameWorld world = Arena(definitions, actors: Enemy("dummy", 5f, 3));
        Actor target = world.Actors[1];

        Floor(world, target, HitMethod.Thrown, "thrown", source: world.Player);
        Mash(world, 2f, other: target, otherRate: 10f, until: () => target.State == ActorState.Active);
        Assert.Equal(ActorState.Active, target.State);
        Floor(world, target, HitMethod.Thrown, "thrown", source: world.Player);

        Assert.Single(Events<PointsScored>(world), p => p.Knockdown);
        Assert.Equal(2, Events<ActorFloored>(world).Count());
    }
}

/// <summary>
/// ACTION-03 prototype, the struggle: finishing off a conscious character moves one gauge that both sides press on,
/// with the same rules whoever is the player.
/// </summary>
public class Action03StruggleTests
{
    /// <summary>
    /// A duel in the middle of a room. The victim is floored conscious (or knocked out for <paramref name="knockedOut"/>
    /// seconds) and the attacker engages at once. Either can be the player; the other is a dormant character that
    /// only does what the test makes it do.
    /// </summary>
    private sealed class Duel
    {
        public Duel(bool playerAttacks = true, Action<GroundSettings>? configure = null, string? weapon = null,
            ExecutionAnimation? animation = null, float knockedOut = 0f, Action<DefinitionSet>? definitions = null, Vector2? at = null)
        {
            DefinitionSet set = Action03Support.Definitions(configure);
            if (animation is { } forced) set.Weapons["unarmed"].Execution.Animations = [forced];
            definitions?.Invoke(set);
            string? enemyWeapon = playerAttacks ? null : weapon ?? "none";
            World = World(new LevelDefinitionBuilder(Room(16, 9), at ?? new Vector2(6, 4), playerWeapon: playerAttacks ? weapon : null)
                .With(Enemy("dummy", (at ?? new Vector2(6, 4)).X + 0.7f, (at ?? new Vector2(6, 4)).Y, weapon: enemyWeapon)).Build(), set);
            Attacker = playerAttacks ? World.Player : World.Actors[1];
            Defender = playerAttacks ? World.Actors[1] : World.Player;
            if (knockedOut > 0f) Floor(World, Defender, HitMethod.Door, "door", knockedOut);
            else Floor(World, Defender, HitMethod.Thrown, "thrown");
            if (playerAttacks) Engage(World);
            else Assert.True(World.Combat.TryExecute(Attacker));
            Assert.Equal(ActorState.Executing, Attacker.State);
            Assert.Equal(ActorState.BeingExecuted, Defender.State);
        }

        public GameWorld World { get; }
        public Actor Attacker { get; }
        public Actor Defender { get; }
        public GroundSystem Ground => World.Ground!;
        public Struggle? Struggle => Ground.StruggleOf(Attacker);
        public bool PlayerAttacks => Attacker.IsPlayer;

        /// <summary>Lets the attacker get into position: the struggle exists afterwards.</summary>
        public Struggle Begin()
        {
            for (int i = 0; i < 60 && Struggle is null; i++) World.Step(Dt, default);
            return Assert.IsType<Struggle>(Struggle);
        }

        /// <summary>Both press at their own rate until <paramref name="until"/> or the end of the struggle.</summary>
        public float Fight(float attackerRate, float defenderRate, float seconds = 30f, Func<bool>? until = null)
        {
            // Stops when the struggle that was going on ends (an execution that is not contested has none).
            bool contested = Struggle is not null;
            bool Over() => (contested && Struggle is null) || until?.Invoke() == true;
            return PlayerAttacks
                ? Mash(World, seconds, attackerRate, Defender, defenderRate, Over)
                : Mash(World, seconds, defenderRate, Attacker, attackerRate, Over);
        }

        public StruggleOutcome? Outcome => World.Events.OfType<StruggleEnded>().LastOrDefault()?.Outcome;
    }

    public static TheoryData<bool> BothRoles => new() { true, false };

    // --- Start ---

    [Theory]
    [MemberData(nameof(BothRoles))]
    public void A_conscious_victim_is_not_finished_off_without_a_struggle(bool playerAttacks)
    {
        var duel = new Duel(playerAttacks);

        Struggle struggle = duel.Begin();
        Steps(duel.World, 120 * 20);

        // Nobody presses: nothing happens, however long. No blow lands by itself, no clock decides.
        Assert.True(duel.Defender.IsAlive);
        Assert.Same(struggle, duel.Struggle);
        Assert.Equal(0.5f, struggle.Gauge, 4);
        Assert.Empty(Events<ExecutionStrike>(duel.World));
        StruggleStarted started = Assert.Single(Events<StruggleStarted>(duel.World));
        Assert.Equal(GroundSettings.Lateral, started.Position);
    }

    [Fact]
    public void The_struggle_begins_when_the_attacker_is_in_position_not_before()
    {
        var duel = new Duel();

        // The fists' wind-up is 0.1 s: presses before it count for nobody.
        Mash(duel.World, 0.08f, playerRate: 60f, other: duel.Defender, otherRate: 60f);
        Assert.Null(duel.Struggle);
        Assert.Empty(Events<StruggleExchange>(duel.World));

        Struggle struggle = duel.Begin();
        Assert.InRange(struggle.StartedAt, 0.1f, 0.1f + 3 * Dt);
        Assert.Equal(0.5f, struggle.Gauge, 4);
    }

    [Theory]
    [InlineData(ExecutionAnimation.Smash, GroundSettings.Lateral, 0.5f)]
    [InlineData(ExecutionAnimation.Stomp, GroundSettings.Lateral, 0.5f)]
    [InlineData(ExecutionAnimation.Bite, GroundSettings.LateralHold, 0.55f)]
    [InlineData(ExecutionAnimation.HeadBash, GroundSettings.Mounted, 0.6f)]
    [InlineData(ExecutionAnimation.Stab, GroundSettings.Mounted, 0.6f)]
    public void The_position_comes_from_the_execution_and_sets_the_start(ExecutionAnimation animation, string position, float start)
    {
        var duel = new Duel(animation: animation);

        Struggle struggle = duel.Begin();

        Assert.Equal(position, struggle.Position);
        Assert.Equal(start, struggle.Gauge, 4);
    }

    // --- Presses ---

    [Theory]
    [MemberData(nameof(BothRoles))]
    public void Each_press_moves_the_gauge_its_own_way(bool playerAttacks)
    {
        var duel = new Duel(playerAttacks);
        Struggle struggle = duel.Begin();

        duel.Fight(attackerRate: 10f, defenderRate: 0f, seconds: Dt);
        Assert.Equal(0.5f + 0.1f * 1.2f, struggle.Gauge, 4);

        Steps(duel.World, 20);
        duel.Fight(attackerRate: 0f, defenderRate: 10f, seconds: Dt);
        Assert.Equal(0.5f + 0.12f - 0.1f * 1.3f, struggle.Gauge, 4);
        Assert.Equal(1, struggle.AttackerPresses);
        Assert.Equal(1, struggle.DefenderPresses);
    }

    [Theory]
    [MemberData(nameof(BothRoles))]
    public void Presses_of_the_same_step_are_weighed_together(bool playerAttacks)
    {
        var duel = new Duel(playerAttacks);
        Struggle struggle = duel.Begin();

        duel.Fight(attackerRate: 10f, defenderRate: 10f, seconds: Dt);

        Assert.Equal(0.5f + 0.12f - 0.13f, struggle.Gauge, 4);
        StruggleExchange exchange = Assert.Single(Events<StruggleExchange>(duel.World));
        Assert.True(exchange.AttackerPressed && exchange.DefenderPressed);
    }

    /// <summary>
    /// The last press of each side in the same step, with the gauge one press from both ends: neither wins on the
    /// order of the update. The net movement decides, here nothing.
    /// </summary>
    [Theory]
    [MemberData(nameof(BothRoles))]
    public void A_simultaneous_last_press_gives_no_advantage_to_whoever_is_updated_first(bool playerAttacks)
    {
        var duel = new Duel(playerAttacks, s =>
        {
            s.Positions[GroundSettings.Lateral] = new PositionSettings { Start = 0.5f, Attacker = 6f, Defender = 6f };
        });
        Struggle struggle = duel.Begin();

        duel.Fight(attackerRate: 10f, defenderRate: 10f, seconds: 5f);

        Assert.Equal(0.5f, struggle.Gauge, 4);
        Assert.Same(struggle, duel.Struggle);
        Assert.True(duel.Defender.IsAlive);
        Assert.Equal(ActorState.Executing, duel.Attacker.State);
    }

    /// <summary>
    /// The same presses at the same times give the same gauge, step after step, whether the player attacks and the
    /// other character defends or the reverse. The player is first in the update order in both cases, so this is
    /// also the proof that the order of the characters does not matter.
    /// </summary>
    [Theory]
    [InlineData(7f, 5f, ExecutionAnimation.Smash)]
    [InlineData(4f, 9f, ExecutionAnimation.Smash)]
    [InlineData(6f, 6f, ExecutionAnimation.HeadBash)]
    [InlineData(10f, 3f, ExecutionAnimation.Bite)]
    public void The_player_and_the_AI_follow_the_same_rules(float attackerRate, float defenderRate, ExecutionAnimation animation)
    {
        List<float> Gauges(bool playerAttacks)
        {
            var duel = new Duel(playerAttacks, s => s.Fatigue.PerPress = 0.02f, animation: animation);
            Struggle struggle = duel.Begin();
            var gauges = new List<float>();
            duel.Fight(attackerRate, defenderRate, seconds: 6f, until: () =>
            {
                gauges.Add(struggle.Gauge);
                return false;
            });
            gauges.Add(duel.Outcome is { } outcome ? (float)outcome : -1f);
            return gauges;
        }

        List<float> asAttacker = Gauges(playerAttacks: true);
        List<float> asDefender = Gauges(playerAttacks: false);

        Assert.Equal(asAttacker, asDefender);
        Assert.True(asAttacker.Distinct().Count() > 5);
    }

    [Fact]
    public void Two_AI_characters_struggle_the_same_way_in_both_update_orders()
    {
        List<float> Gauges(bool attackerFirst)
        {
            DefinitionSet set = Action03Support.Definitions(s => s.Fatigue.PerPress = 0.02f);
            var actors = (Dictionary<string, ActorDefinition>)set.Actors;
            actors["rival"] = new ActorDefinition { Id = "rival", Faction = "rival", Health = 100, Radius = 10, Ai = new AiDefinition { Behavior = AiBehavior.Dormant } };
            GameWorld world = World(new LevelDefinitionBuilder(Room(16, 9), new Vector2(2, 2))
                .With(Enemy(attackerFirst ? "dummy" : "rival", 8f, 4, weapon: "none"), Enemy(attackerFirst ? "rival" : "dummy", 8.7f, 4, weapon: "none")).Build(), set);
            Actor attacker = world.Actors.First(a => a.Definition.Id == "dummy"), defender = world.Actors.First(a => a.Definition.Id == "rival");
            Floor(world, defender, HitMethod.Thrown, "thrown");
            attacker.Position = defender.Position - new Vector2(22f, 0f);
            Assert.True(world.Combat.TryExecute(attacker));
            for (int i = 0; i < 30; i++) world.Step(Dt, default);
            Struggle struggle = Assert.Single(world.Ground!.Struggles);

            var gauges = new List<float>();
            float a = 1f, d = 1f;
            for (int i = 0; i < 480 && world.Ground.Struggles.Count > 0; i++)
            {
                if (a >= 1f) { world.Ground.Press(attacker); a -= 1f; }
                if (d >= 1f) { world.Ground.Press(defender); d -= 1f; }
                world.Step(Dt, default);
                gauges.Add(struggle.Gauge);
                a += 6f * Dt;
                d += 5f * Dt;
            }

            return gauges;
        }

        Assert.Equal(Gauges(attackerFirst: true), Gauges(attackerFirst: false));
    }

    [Theory]
    [MemberData(nameof(BothRoles))]
    public void Holding_gains_nothing_in_a_struggle_either(bool playerAttacks)
    {
        var duel = new Duel(playerAttacks);
        Struggle struggle = duel.Begin();

        // One press, then the buttons stay down for five seconds.
        var held = new PlayerCommands { AttackHeld = true };
        duel.World.Step(Dt, new PlayerCommands { StrugglePressed = true, AttackPressed = true, AttackHeld = true });
        for (int i = 0; i < 600; i++) duel.World.Step(Dt, held);

        Assert.Equal(1, struggle.AttackerPresses + struggle.DefenderPresses);
    }

    [Theory]
    [MemberData(nameof(BothRoles))]
    public void The_cadence_limit_holds_in_a_struggle(bool playerAttacks)
    {
        var duel = new Duel(playerAttacks, s => s.Positions[GroundSettings.Lateral] = new PositionSettings { Start = 0.5f, Attacker = 0.01f, Defender = 0.01f });
        Struggle struggle = duel.Begin();

        duel.Fight(attackerRate: 120f, defenderRate: 120f, seconds: 2f);

        Assert.InRange(struggle.AttackerPresses, 19, 20);
        Assert.InRange(struggle.DefenderPresses, 19, 20);
    }

    [Fact]
    public void The_attack_button_also_presses_for_the_attacking_player_and_only_for_it()
    {
        var attacking = new Duel(playerAttacks: true);
        Struggle struggle = attacking.Begin();
        attacking.World.Step(Dt, new PlayerCommands { AttackPressed = true });
        Assert.Equal(1, struggle.AttackerPresses);

        var defending = new Duel(playerAttacks: false);
        struggle = defending.Begin();
        defending.World.Step(Dt, new PlayerCommands { AttackPressed = true });
        Assert.Equal(0, struggle.DefenderPresses);
    }

    // --- Coefficients ---

    [Fact]
    public void A_lateral_attack_is_easier_to_escape_than_a_lateral_hold_and_a_hold_than_a_mount()
    {
        float GaugeAfter(ExecutionAnimation animation)
        {
            // Same start for the three, so that only the coefficients of the positions differ.
            var duel = new Duel(animation: animation, configure: s =>
            {
                foreach (PositionSettings position in s.Positions.Values) position.Start = 0.6f;
                s.GetUp.Presses = 1000f;
            });
            Struggle struggle = duel.Begin();
            duel.Fight(attackerRate: 2f, defenderRate: 4f, seconds: 1f);
            return duel.Struggle is null ? 0f : struggle.Gauge;
        }

        float lateral = GaugeAfter(ExecutionAnimation.Stomp), hold = GaugeAfter(ExecutionAnimation.Bite), mounted = GaugeAfter(ExecutionAnimation.HeadBash);

        Assert.True(lateral < hold, $"lateral {lateral}, hold {hold}");
        Assert.True(hold < mounted, $"hold {hold}, mounted {mounted}");
    }

    [Fact]
    public void The_same_defender_escapes_a_lateral_attack_and_not_a_mount()
    {
        StruggleOutcome? Outcome(ExecutionAnimation animation)
        {
            var duel = new Duel(animation: animation);
            duel.Begin();
            duel.Fight(attackerRate: 6f, defenderRate: 7f);
            return duel.Outcome;
        }

        Assert.Equal(StruggleOutcome.DefenderBrokeFree, Outcome(ExecutionAnimation.Stomp));
        Assert.Equal(StruggleOutcome.AttackerWon, Outcome(ExecutionAnimation.HeadBash));
    }

    [Theory]
    [MemberData(nameof(BothRoles))]
    public void The_weapon_weighs_on_the_attacker_s_presses(bool playerAttacks)
    {
        var duel = new Duel(playerAttacks, weapon: "bat");
        Struggle struggle = duel.Begin();

        duel.Fight(attackerRate: 10f, defenderRate: 0f, seconds: Dt);

        Assert.Equal(0.5f + 0.1f * 1.2f * 2.5f, struggle.Gauge, 4);
    }

    [Theory]
    [MemberData(nameof(BothRoles))]
    public void Strength_and_resistance_weigh_on_both_sides(bool playerAttacks)
    {
        string attackerId = playerAttacks ? "player" : "dummy", defenderId = playerAttacks ? "dummy" : "player";
        var duel = new Duel(playerAttacks, s =>
        {
            s.Actors[attackerId] = new ActorGroundSettings { Strength = 1.5f, Resistance = 2f, PressRate = 0f, Reaction = 0f };
            s.Actors[defenderId] = new ActorGroundSettings { Strength = 0.8f, Resistance = 1.25f, PressRate = 0f, Reaction = 0f };
        });
        Struggle struggle = duel.Begin();

        Assert.Equal(0.1f * 1.2f * 1.5f / 1.25f, duel.Ground.AttackerStep(struggle), 4);
        Assert.Equal(0.1f * 1.3f * 0.8f / 2f, duel.Ground.DefenderStep(struggle), 4);
    }

    [Fact]
    public void No_side_has_a_hidden_bonus()
    {
        // Neutral settings: equal steps, equal coefficients, the gauge starts in the middle. One press each way is
        // worth exactly the same for the player as for the other character, attacking or defending.
        Action<GroundSettings> neutral = s => s.Positions[GroundSettings.Lateral] = new PositionSettings { Start = 0.5f };
        foreach (bool playerAttacks in new[] { true, false })
        {
            var duel = new Duel(playerAttacks, neutral);
            Struggle struggle = duel.Begin();
            Assert.Equal(0.1f, duel.Ground.AttackerStep(struggle), 5);
            Assert.Equal(0.1f, duel.Ground.DefenderStep(struggle), 5);
        }
    }

    // --- Fatigue and ties ---

    [Theory]
    [MemberData(nameof(BothRoles))]
    public void Presses_tire_and_a_tired_press_weighs_less(bool playerAttacks)
    {
        var duel = new Duel(playerAttacks, s =>
        {
            s.Fatigue.PerPress = 0.25f;
            s.Fatigue.Floor = 0.4f;
            s.Fatigue.Recovery = 0f;
            s.Positions[GroundSettings.Lateral] = new PositionSettings { Start = 0.1f, Attacker = 1f, Defender = 1f };
        });
        Struggle struggle = duel.Begin();
        float fresh = duel.Ground.AttackerStep(struggle);

        duel.Fight(attackerRate: 10f, defenderRate: 0f, seconds: 0.35f);

        // Four presses: endurance 1 → 0, weights 1, 0.85, 0.7, 0.55, then the floor 0.4.
        Assert.Equal(0f, duel.Attacker.Ground!.Endurance, 3);
        Assert.Equal(0.1f + fresh * (1f + 0.85f + 0.7f + 0.55f), struggle.Gauge, 4);
        Assert.Equal(fresh * 0.4f, duel.Ground.AttackerStep(struggle), 4);
        Assert.Equal(1f, duel.Defender.Ground!.Endurance, 3);
    }

    [Fact]
    public void Endurance_comes_back_with_rest_and_the_endurance_value_slows_fatigue()
    {
        var duel = new Duel(configure: s =>
        {
            s.Fatigue.PerPress = 0.2f;
            s.Fatigue.Recovery = 0.5f;
            s.Fatigue.RestDelay = 0.5f;
            s.Actors["player"] = new ActorGroundSettings { Endurance = 2f };
            s.Positions[GroundSettings.Lateral] = new PositionSettings { Start = 0.1f, Attacker = 0.1f };
        });
        duel.Begin();

        duel.Fight(attackerRate: 10f, defenderRate: 0f, seconds: 0.35f);
        // Four presses at half the cost.
        Assert.Equal(0.6f, duel.Attacker.Ground!.Endurance, 3);

        // The last press was 5 steps ago: nothing comes back during the 0.5 s that follow it.
        Steps(duel.World, 50);
        Assert.Equal(0.6f, duel.Attacker.Ground.Endurance, 3);
        // Then 0.2 s of rest at 0.5 × 2 per second.
        Steps(duel.World, 29);
        Assert.InRange(duel.Attacker.Ground.Endurance, 0.78f, 0.82f);
    }

    [Theory]
    [MemberData(nameof(BothRoles))]
    public void Equal_efforts_are_a_lasting_tie_that_no_clock_ends(bool playerAttacks)
    {
        var duel = new Duel(playerAttacks, s => s.Fatigue.PerPress = 0.05f, animation: ExecutionAnimation.Bite);
        Struggle struggle = duel.Begin();

        duel.Fight(attackerRate: 5f, defenderRate: 5f, seconds: 120f);

        Assert.Same(struggle, duel.Struggle);
        Assert.Equal(0.55f, struggle.Gauge, 3);
        Assert.True(duel.Defender.IsAlive);
        Assert.Equal(600, struggle.AttackerPresses);
    }

    [Fact]
    public void A_tie_ends_when_one_side_stops()
    {
        var duel = new Duel(animation: ExecutionAnimation.Bite);
        duel.Begin();
        duel.Fight(attackerRate: 5f, defenderRate: 5f, seconds: 10f);
        Assert.NotNull(duel.Struggle);

        // The defender gives up: the attacker finishes.
        duel.Fight(attackerRate: 5f, defenderRate: 0f);

        Assert.Equal(StruggleOutcome.AttackerWon, duel.Outcome);
        Assert.False(duel.Defender.IsAlive);
    }

    [Fact]
    public void A_spent_AI_that_is_not_winning_lets_go_by_itself_and_rests_before_trying_again()
    {
        var duel = new Duel(playerAttacks: false, animation: ExecutionAnimation.Bite, configure: s =>
        {
            s.Fatigue.PerPress = 0.05f;
            s.Fatigue.Recovery = 0.2f;
            s.Ai.LetGoBelowEndurance = 0.15f;
            s.Actors["dummy"] = new ActorGroundSettings { PressRate = 5f, Reaction = 0f };
        });
        duel.Begin();

        // The AI presses by itself at 5 per second; the player answers press for press.
        Mash(duel.World, 30f, playerRate: 5f, until: () => duel.Struggle is null);

        Assert.Equal(StruggleOutcome.AttackerLetGo, duel.Outcome);
        Assert.Equal(ActorState.Active, duel.Attacker.State);
        Assert.Equal(ActorState.KnockedDown, duel.Defender.State);
        Assert.True(duel.Defender.IsAlive);
        Assert.InRange(duel.Attacker.Ground!.Endurance, 0.05f, 0.15f);

        // Spent: it cannot engage again at once, only after resting.
        Assert.False(duel.World.Combat.TryExecute(duel.Attacker));
        Steps(duel.World, 120 * 2);
        Assert.False(duel.World.Combat.TryExecute(duel.Attacker));
        Steps(duel.World, 120);
        Assert.True(duel.World.Combat.TryExecute(duel.Attacker));
    }

    /// <summary>Spent but ahead: the AI does not give up ground it has won (the defender is not pressing).</summary>
    [Fact]
    public void A_spent_AI_that_is_winning_does_not_let_go()
    {
        var duel = new Duel(playerAttacks: false, animation: ExecutionAnimation.Bite, configure: s =>
        {
            s.Fatigue.PerPress = 0.3f;
            s.Fatigue.Recovery = 0f;
            s.Ai.LetGoBelowEndurance = 0.5f;
            s.Positions[GroundSettings.LateralHold] = new PositionSettings { Start = 0.5f, Attacker = 0.3f, Defender = 1f };
            s.Actors["dummy"] = new ActorGroundSettings { PressRate = 5f, Reaction = 0f };
        });
        Struggle struggle = duel.Begin();

        // Three presses empty the AI (endurance 0.1, under the threshold of 0.5) while the gauge only went up.
        Mash(duel.World, 1f, until: () => duel.Attacker.Ground!.Endurance < 0.5f);
        Assert.True(struggle.Gauge > struggle.StartGauge);
        Mash(duel.World, 30f, until: () => duel.Struggle is null);

        Assert.Equal(StruggleOutcome.AttackerWon, duel.Outcome);
        Assert.False(duel.Defender.IsAlive);
    }

    [Fact]
    public void With_the_setting_at_zero_the_AI_never_lets_go()
    {
        var duel = new Duel(playerAttacks: false, animation: ExecutionAnimation.Bite, configure: s =>
        {
            s.Fatigue.PerPress = 0.05f;
            s.Ai.LetGoBelowEndurance = 0f;
            s.Actors["dummy"] = new ActorGroundSettings { PressRate = 5f, Reaction = 0f };
        });
        duel.Begin();

        Mash(duel.World, 60f, playerRate: 5f, until: () => duel.Struggle is null);

        Assert.NotNull(duel.Struggle);
        Assert.Equal(0f, duel.Attacker.Ground!.Endurance, 3);
    }

    // --- Letting go ---

    [Fact]
    public void The_attacking_player_lets_go_with_the_throw_button_and_keeps_its_weapon()
    {
        var duel = new Duel(weapon: "bat");
        duel.Begin();

        duel.World.Step(Dt, new PlayerCommands { PickupOrThrowPressed = true, AimTarget = duel.Defender.Position });
        Steps(duel.World, 30);

        Assert.Equal(StruggleOutcome.AttackerLetGo, duel.Outcome);
        Assert.Equal(ActorState.Active, duel.Attacker.State);
        Assert.Equal("bat", duel.Attacker.Weapon?.Definition.Id);
        Assert.Empty(Events<WeaponThrown>(duel.World));
        Assert.Equal(ActorState.KnockedDown, duel.Defender.State);
        Assert.True(duel.Defender.Ground!.ByEffort);
    }

    [Fact]
    public void After_letting_go_the_player_can_engage_again_after_the_retry_delay()
    {
        var duel = new Duel();
        duel.Begin();
        duel.World.Step(Dt, new PlayerCommands { PickupOrThrowPressed = true });

        Steps(duel.World, 30, new PlayerCommands { InteractPressed = true });
        Assert.Equal(ActorState.Active, duel.Attacker.State);

        Steps(duel.World, 40);
        Engage(duel.World);
        Assert.Equal(ActorState.Executing, duel.Attacker.State);
    }

    [Fact]
    public void Letting_go_by_moving_needs_the_keys_released_first()
    {
        var duel = new Duel(configure: s => s.Struggle.LetGo = LetGoInput.Move);
        duel.Begin();

        // Ran in holding a direction: that is not letting go.
        var held = new PlayerCommands { Move = Vector2.UnitX };
        Steps(duel.World, 20, held);
        // The struggle began with the key down: holding on does nothing.
        Assert.NotNull(duel.Struggle);

        var fresh = new Duel(configure: s => s.Struggle.LetGo = LetGoInput.Move);
        for (int i = 0; i < 60 && fresh.Struggle is null; i++) fresh.World.Step(Dt, held);
        Assert.NotNull(fresh.Struggle);
        Steps(fresh.World, 30, held);
        Assert.NotNull(fresh.Struggle);
        Steps(fresh.World, 2);
        Steps(fresh.World, 2, held);
        Assert.Equal(StruggleOutcome.AttackerLetGo, fresh.Outcome);
    }

    [Fact]
    public void Letting_go_can_be_switched_off()
    {
        var duel = new Duel(configure: s => s.Struggle.LetGo = LetGoInput.None);
        duel.Begin();

        duel.World.Step(Dt, new PlayerCommands { PickupOrThrowPressed = true, Move = Vector2.UnitY });
        Steps(duel.World, 10);

        Assert.NotNull(duel.Struggle);
    }

    // --- The attacker wins ---

    [Theory]
    [MemberData(nameof(BothRoles))]
    public void The_attacker_s_win_is_the_usual_final_blow(bool playerAttacks)
    {
        DefinitionSet? used = null;
        var duel = new Duel(playerAttacks, definitions: set =>
        {
            set.Rules.Score.Enabled = true;
            used = set;
        });
        duel.Begin();

        duel.Fight(attackerRate: 10f, defenderRate: 0f);

        Assert.Equal(StruggleOutcome.AttackerWon, duel.Outcome);
        Assert.False(duel.Defender.IsAlive);
        ActorKilled killed = Assert.Single(Events<ActorKilled>(duel.World));
        Assert.Equal(HitMethod.Execution, killed.Method);
        Assert.Same(duel.Attacker, killed.Killer);
        ExecutionStrike blow = Assert.Single(Events<ExecutionStrike>(duel.World));
        Assert.True(blow.Final);
        // Five presses of 0.12 from 0.5.
        Assert.Equal(5, Events<StruggleExchange>(duel.World).Count());
        if (playerAttacks)
        {
            Assert.Equal(used!.Rules.Score.Points["execution"], duel.World.Score.Total);
            Assert.Single(Events<PointsScored>(duel.World), p => !p.Knockdown);
        }
        else
        {
            Assert.Equal(WorldOutcome.Defeat, duel.World.Outcome);
        }

        // The attacker recovers and acts again.
        Steps(duel.World, 60);
        Assert.Equal(ActorState.Active, duel.Attacker.State);
    }

    // --- The defender wins ---

    [Theory]
    [MemberData(nameof(BothRoles))]
    public void The_defender_s_win_pushes_the_attacker_away_and_leaves_the_defender_on_the_floor(bool playerAttacks)
    {
        var duel = new Duel(playerAttacks);
        duel.Begin();
        Vector2 held = duel.Attacker.Position;

        duel.Fight(attackerRate: 0f, defenderRate: 10f);

        Assert.Equal(StruggleOutcome.DefenderBrokeFree, duel.Outcome);
        Assert.Equal(ActorState.Stunned, duel.Attacker.State);
        Assert.Equal(ActorState.KnockedDown, duel.Defender.State);
        Assert.True(duel.Defender.Ground!.ByEffort);
        Assert.True(duel.Defender.Ground.Conscious);
        Assert.Equal(0f, duel.Defender.Ground.Effort);
        Assert.True(duel.Attacker.IsAlive && duel.Defender.IsAlive);

        // Pushed away from the body, dazed for the position's time, then free to act.
        Steps(duel.World, 60);
        float pushed = Vector2.Distance(duel.Attacker.Position, held);
        Assert.InRange(pushed, 12f, 80f);
        Assert.True(Vector2.Distance(duel.Attacker.Position, duel.Defender.Position) > Vector2.Distance(held, duel.Defender.Position) + 10f);
        Assert.Equal(ActorState.Stunned, duel.Attacker.State);
        Steps(duel.World, 20);
        Assert.Equal(ActorState.Active, duel.Attacker.State);
    }

    [Theory]
    [MemberData(nameof(BothRoles))]
    public void Breaking_free_is_not_getting_up(bool playerAttacks)
    {
        var duel = new Duel(playerAttacks);
        duel.Begin();
        duel.Fight(attackerRate: 0f, defenderRate: 10f);
        Assert.Equal(StruggleOutcome.DefenderBrokeFree, duel.Outcome);

        // Free, and still down for as long as it makes no effort.
        Steps(duel.World, 120 * 30);
        Assert.Equal(ActorState.KnockedDown, duel.Defender.State);

        // Then the usual five presses.
        if (playerAttacks) Mash(duel.World, 2f, other: duel.Defender, otherRate: 10f, until: () => duel.Defender.State == ActorState.Active);
        else Mash(duel.World, 2f, playerRate: 10f, until: () => duel.Defender.State == ActorState.Active);
        Assert.Equal(ActorState.Active, duel.Defender.State);
        Assert.Equal(5, Events<GetUpPress>(duel.World).Count(p => p.Counted));
    }

    /// <summary>
    /// The delay before presses count is for the fall itself. A defender that just pushed its attacker away was
    /// already conscious on the floor: its next press counts as soon as the cadence limit allows.
    /// </summary>
    [Fact]
    public void A_freed_defender_does_not_wait_the_delay_of_a_fall_again()
    {
        var duel = new Duel(playerAttacks: false, configure: s => s.GetUp.Delay = 0.25f);
        duel.Begin();
        duel.Fight(attackerRate: 0f, defenderRate: 10f);
        Assert.Equal(StruggleOutcome.DefenderBrokeFree, duel.Outcome);

        // 0.125 s after the last press: past the cadence limit (0.1 s), well short of the delay after a fall (0.25 s).
        Steps(duel.World, 14);
        PressOnce(duel.World);

        Assert.Equal(1f, duel.Defender.Ground!.Effort);
    }

    [Fact]
    public void The_effort_credited_after_an_escape_is_a_setting()
    {
        var duel = new Duel(configure: s => s.GetUp.CreditAfterEscape = 3f);
        duel.Begin();

        duel.Fight(attackerRate: 0f, defenderRate: 10f);

        Assert.Equal(3f, duel.Defender.Ground!.Effort);
    }

    [Fact]
    public void The_push_does_not_go_through_a_wall()
    {
        // The victim lies along the south wall, head to the east. The attacker stands beside the head, on the wall's
        // side, and is pushed away from the body: towards the wall.
        var duel = new Duel(playerAttacks: false, at: new Vector2(6, 7), configure: s => s.Positions[GroundSettings.Lateral].PushSpeed = 2000f);
        duel.Begin();
        Assert.True(duel.Attacker.Position.Y > duel.Defender.Position.Y + 4f);

        duel.Fight(attackerRate: 0f, defenderRate: 10f);
        Steps(duel.World, 60);

        Assert.Equal(StruggleOutcome.DefenderBrokeFree, duel.Outcome);
        // The wall's face is at y = 256 and the east wall's at x = 480: the body (radius 10) stops against them.
        Assert.InRange(duel.Attacker.Position.Y, duel.Defender.Position.Y, 256f - 10f + 0.6f);
        Assert.InRange(duel.Attacker.Position.X, duel.Defender.Position.X, 480f - 10f + 0.6f);
        // And it was pushed: along the wall, since it could not go through.
        Assert.True(duel.Attacker.Position.X > duel.Defender.Position.X + 40f);
    }

    [Fact]
    public void A_pushed_attacker_cannot_engage_again_before_the_stagger_and_the_retry_delay()
    {
        var duel = new Duel(playerAttacks: false);
        duel.Begin();
        duel.Fight(attackerRate: 0f, defenderRate: 10f);
        duel.Attacker.Position = duel.Defender.Position - new Vector2(21f, 0f);

        // Stagger 0.6 s, then 0.5 s more.
        Steps(duel.World, 120);
        duel.Attacker.Position = duel.Defender.Position - new Vector2(21f, 0f);
        Assert.Equal(ActorState.Active, duel.Attacker.State);
        Assert.False(duel.World.Combat.TryExecute(duel.Attacker));
        Steps(duel.World, 15);
        Assert.True(duel.World.Combat.TryExecute(duel.Attacker));
    }

    // --- Consciousness during an execution ---

    [Theory]
    [MemberData(nameof(BothRoles))]
    public void A_knocked_out_victim_does_not_struggle_and_dies_by_the_usual_count_of_blows(bool playerAttacks)
    {
        var duel = new Duel(playerAttacks, knockedOut: 10f);

        // Its presses count for nothing; the blows land by the weapon's own timing (three for fists).
        float spent = duel.Fight(attackerRate: 0f, defenderRate: 10f, seconds: 3f, until: () => !duel.Defender.IsAlive);

        Assert.False(duel.Defender.IsAlive);
        Assert.Empty(Events<StruggleStarted>(duel.World));
        Assert.Empty(Events<StruggleExchange>(duel.World));
        Assert.Equal(3, Events<ExecutionStrike>(duel.World).Count());
        // The AI's blows follow each other; the player's fists wait for a press and fall by themselves every 0.4 s.
        Assert.InRange(spent, 0.3f, playerAttacks ? 1.25f : 0.4f);
    }

    [Fact]
    public void The_struggle_key_delivers_the_blows_on_a_knocked_out_victim_like_the_attack_button()
    {
        var duel = new Duel(knockedOut: 10f);

        Mash(duel.World, 1f, playerRate: 10f, until: () => !duel.Defender.IsAlive);

        Assert.False(duel.Defender.IsAlive);
        // 0.1 s of wind-up then two intervals of 0.12 s: faster than the automatic blows (0.4 s apart).
        Assert.InRange(duel.World.Time, 0.3f, 0.5f);
    }

    [Theory]
    [MemberData(nameof(BothRoles))]
    public void A_victim_that_comes_to_during_the_execution_starts_struggling_with_the_ground_already_lost(bool playerAttacks)
    {
        var duel = new Duel(playerAttacks, knockedOut: 1.2f, configure: s => s.Causes["door"] = new DownCauseSettings { KnockedOut = true, Seconds = 0.3f });

        // Blows land while the victim is out (of the three the fists need), then it wakes before the last one: one
        // blow for the player, who gives one press (the next would come by itself 0.4 s later), two for the AI, whose
        // blows follow each other 0.12 s apart.
        if (playerAttacks) Steps(duel.World, 14, new PlayerCommands { AttackPressed = true });
        for (int i = 0; i < 40 && duel.Struggle is null; i++) duel.World.Step(Dt, default);
        int landed = playerAttacks ? 1 : 2;

        Struggle struggle = Assert.IsType<Struggle>(duel.Struggle);
        Assert.Single(Events<ActorCameTo>(duel.World));
        Assert.Equal(landed, Events<ExecutionStrike>(duel.World).Count());
        Assert.Equal(0.5f + 0.5f * landed / 3f, struggle.Gauge, 3);
        Assert.InRange(struggle.StartedAt, 0.3f, 0.3f + 3 * Dt);

        // From there it can still break free.
        duel.Fight(attackerRate: 0f, defenderRate: 10f);
        Assert.Equal(StruggleOutcome.DefenderBrokeFree, duel.Outcome);
    }

    [Fact]
    public void A_wounded_victim_does_not_struggle()
    {
        var duel = new Duel(definitions: set => set.Actors["dummy"].Wound = new WoundDefinition());
        duel.Attacker.EndExecution();
        duel.Defender.Wound(new Hit(100f, "bullet", false, 0f, Vector2.UnitX, 0f, duel.Attacker, HitMethod.Firearm));
        Steps(duel.World, 70);
        Engage(duel.World);
        Assert.Equal(ActorState.Executing, duel.Attacker.State);

        Mash(duel.World, 3f, other: duel.Defender, otherRate: 10f, until: () => !duel.Defender.IsAlive);

        Assert.False(duel.Defender.IsAlive);
        Assert.Empty(Events<StruggleStarted>(duel.World));
    }

    [Fact]
    public void With_the_struggle_switched_off_only_the_floor_rules_remain()
    {
        var duel = new Duel(configure: s => s.Struggle.Enabled = false);

        Mash(duel.World, 3f, other: duel.Defender, otherRate: 10f, until: () => !duel.Defender.IsAlive);

        Assert.False(duel.Defender.IsAlive);
        Assert.Empty(Events<StruggleStarted>(duel.World));
        Assert.Equal(3, Events<ExecutionStrike>(duel.World).Count());
    }

    [Fact]
    public void The_struggle_switched_off_in_play_ends_the_one_in_progress_and_the_usual_blows_resume()
    {
        var duel = new Duel(playerAttacks: false);
        duel.Begin();

        duel.Ground.Settings.Struggle.Enabled = false;
        Steps(duel.World, 1);

        Assert.Null(duel.Struggle);
        Assert.Equal(StruggleOutcome.Interrupted, duel.Outcome);
        // Not contested any more: the attacker's blows fall by themselves, as in the shipped game.
        Mash(duel.World, 3f, playerRate: 10f, until: () => !duel.Defender.IsAlive);
        Assert.False(duel.Defender.IsAlive);
    }

    // --- Shots, third parties, interruptions ---

    [Theory]
    [MemberData(nameof(BothRoles))]
    public void A_point_blank_shot_is_not_contested(bool playerAttacks)
    {
        var duel = new Duel(playerAttacks, weapon: "pistol");
        Assert.Equal(ExecutionAnimation.Shoot, duel.Attacker.ExecutionAnimation);

        duel.Fight(attackerRate: 0f, defenderRate: 10f, seconds: 1f, until: () => !duel.Defender.IsAlive);

        Assert.False(duel.Defender.IsAlive);
        Assert.Empty(Events<StruggleStarted>(duel.World));
        Assert.True(Assert.Single(Events<ExecutionStrike>(duel.World)).Shot);
        // The pistol's wind-up, nothing more.
        Assert.InRange(duel.World.Time, 0.1f, 0.1f + 4 * Dt);
    }

    [Fact]
    public void A_shot_can_be_contested_when_the_setting_says_so()
    {
        var duel = new Duel(weapon: "pistol", configure: s => s.Struggle.ContestShots = true);

        duel.Begin();
        duel.Fight(attackerRate: 0f, defenderRate: 10f);

        Assert.Equal(StruggleOutcome.DefenderBrokeFree, duel.Outcome);
    }

    [Theory]
    [MemberData(nameof(BothRoles))]
    public void A_third_party_that_hits_the_attacker_ends_the_struggle_and_frees_the_victim(bool playerAttacks)
    {
        var duel = new Duel(playerAttacks, configure: s => s.GetUp.Presses = 5f);
        Struggle struggle = duel.Begin();
        duel.Fight(attackerRate: 5f, defenderRate: 0f, seconds: 0.3f);
        float gauge = struggle.Gauge;

        duel.World.Combat.ApplyHit(duel.Attacker, new Hit(0f, "blunt", false, 0f, Vector2.UnitY, 100f, null, HitMethod.Melee, StunDuration: 0.5f));
        Steps(duel.World, 2);

        Assert.Equal(ActorState.Stunned, duel.Attacker.State);
        Assert.Equal(StruggleOutcome.Interrupted, duel.Outcome);
        Assert.Equal(gauge, Events<StruggleEnded>(duel.World).Single().Gauge, 4);
        Assert.Equal(ActorState.KnockedDown, duel.Defender.State);
        Assert.True(duel.Defender.Ground!.ByEffort);

        // Freed, not up: no timer raises it, its own presses do.
        Steps(duel.World, 120 * 10);
        Assert.Equal(ActorState.KnockedDown, duel.Defender.State);
    }

    /// <summary>
    /// A character caught while it was getting up (its effort done, so no longer under the effort rule) and freed by
    /// a third party is on the floor again: conscious, and it has to get up by its own presses, no timer does it.
    /// </summary>
    [Fact]
    public void A_victim_caught_while_getting_up_and_freed_by_a_third_party_gets_up_by_effort_again()
    {
        var duel = new Duel(playerAttacks: false);
        duel.Attacker.EndExecution();
        Steps(duel.World, 2);
        Mash(duel.World, 2f, playerRate: 10f, until: () => duel.Defender.State == ActorState.GettingUp);
        Assert.Equal(ActorState.GettingUp, duel.Defender.State);
        Assert.False(duel.Defender.Ground!.ByEffort);

        Assert.True(duel.World.Combat.TryExecute(duel.Attacker));
        Steps(duel.World, 30);
        Assert.NotNull(duel.Struggle);
        duel.World.Combat.ApplyHit(duel.Attacker, new Hit(0f, "blunt", false, 0f, Vector2.UnitY, 100f, null, HitMethod.Melee, StunDuration: 0.5f));
        Steps(duel.World, 2);

        Assert.Equal(ActorState.KnockedDown, duel.Defender.State);
        Assert.True(duel.Defender.Ground.ByEffort);
        Assert.Equal(GroundSettings.ReleaseCause, duel.Defender.Ground.Cause);
        Assert.True(duel.Defender.Ground.Conscious);
        Steps(duel.World, 120 * 10);
        Assert.Equal(ActorState.KnockedDown, duel.Defender.State);
    }

    /// <summary>
    /// Disarming is a knock-down: an armed attacker floored by a thrown object lets go of the victim and of its weapon,
    /// which stays on the floor; it is then on the floor itself, conscious, under the same effort rule.
    /// </summary>
    [Theory]
    [MemberData(nameof(BothRoles))]
    public void An_attacker_floored_in_the_middle_of_a_struggle_loses_its_weapon_and_its_victim(bool playerAttacks)
    {
        var duel = new Duel(playerAttacks, weapon: "bat");
        duel.Begin();
        Assert.NotNull(duel.Attacker.Weapon);

        Floor(duel.World, duel.Attacker, HitMethod.Thrown, "thrown");
        Steps(duel.World, 2);

        Assert.Equal(StruggleOutcome.Interrupted, duel.Outcome);
        Assert.Null(duel.Attacker.Weapon);
        Assert.Contains(duel.World.Weapons, w => w.Weapon.Definition.Id == "bat");
        Assert.Equal(ActorState.KnockedDown, duel.Attacker.State);
        Assert.True(duel.Attacker.Ground!.ByEffort && duel.Attacker.Ground.Conscious);
        Assert.Equal(ActorState.KnockedDown, duel.Defender.State);
        Assert.True(duel.Defender.IsAlive && duel.Defender.Ground!.ByEffort);

        // Both lie there until somebody presses.
        Steps(duel.World, 120 * 5);
        Assert.Equal(ActorState.KnockedDown, duel.Attacker.State);
        Assert.Equal(ActorState.KnockedDown, duel.Defender.State);
        Assert.Contains(duel.World.Weapons, w => w.Weapon.Definition.Id == "bat");
    }

    /// <summary>An attacker left crawling by a lethal hit frees its victim and takes no further part.</summary>
    [Fact]
    public void A_wounded_attacker_frees_the_victim()
    {
        var duel = new Duel(playerAttacks: false, definitions: set => set.Actors["dummy"].Wound = new WoundDefinition());
        duel.Begin();

        duel.Attacker.Wound(new Hit(100f, "bullet", false, 0f, Vector2.UnitX, 0f, null, HitMethod.Firearm));
        Steps(duel.World, 2);

        Assert.Equal(ActorState.Wounded, duel.Attacker.State);
        Assert.Equal(StruggleOutcome.Interrupted, duel.Outcome);
        Assert.Equal(ActorState.KnockedDown, duel.Defender.State);
        Assert.True(duel.Defender.Ground!.ByEffort);
        Assert.Equal(GroundRole.None, duel.Ground.RoleOf(duel.Attacker));
        Mash(duel.World, 2f, playerRate: 8f, until: () => duel.Defender.State == ActorState.Active);
        Assert.Equal(ActorState.Active, duel.Defender.State);
    }

    /// <summary>
    /// Animations: both keep the poses of the execution; each counted press of the attacker replays its blow, the
    /// victim reacts on the same clock, and the blow hurts nobody (the gauge decides).
    /// </summary>
    [Theory]
    [MemberData(nameof(BothRoles))]
    public void Each_press_of_the_attacker_shows_as_a_blow_that_does_not_hurt(bool playerAttacks)
    {
        var duel = new Duel(playerAttacks, animation: ExecutionAnimation.HeadBash);
        duel.Begin();
        Steps(duel.World, 30);
        TopDown.Core.Presentation.Pose before = TopDown.Core.Presentation.ActorPose.Of(duel.Attacker, duel.World);
        Assert.Equal("execute.headbash", before.Keys[0]);
        Assert.Equal("executed.headbash", TopDown.Core.Presentation.ActorPose.Of(duel.Defender, duel.World).Keys[0]);
        Assert.True(before.Time > 0.2f);
        float health = duel.Defender.Health;

        duel.Fight(attackerRate: 120f, defenderRate: 0f, seconds: Dt);

        TopDown.Core.Presentation.Pose after = TopDown.Core.Presentation.ActorPose.Of(duel.Attacker, duel.World);
        Assert.True(after.FromImpact);
        Assert.InRange(after.Time, 0f, 2f * Dt);
        Assert.Equal(after.Time, TopDown.Core.Presentation.ActorPose.Of(duel.Defender, duel.World).Time, 4);
        Assert.Equal(health, duel.Defender.Health);
        Assert.Empty(Events<ExecutionStrike>(duel.World));
        Assert.Single(Events<StruggleExchange>(duel.World));
    }

    /// <summary>On the floor: the usual poses, knocked out or conscious, and the usual get-up animation after the effort.</summary>
    [Fact]
    public void A_floored_character_keeps_the_usual_poses()
    {
        var duel = new Duel(playerAttacks: false);
        duel.Attacker.EndExecution();
        Steps(duel.World, 2);
        Assert.Equal("knockdown", TopDown.Core.Presentation.ActorPose.Of(duel.Defender, duel.World).Keys[0]);

        Mash(duel.World, 2f, playerRate: 10f, until: () => duel.Defender.State == ActorState.GettingUp);

        Assert.Equal("getup", TopDown.Core.Presentation.ActorPose.Of(duel.Defender, duel.World).Keys[0]);
    }

    [Theory]
    [MemberData(nameof(BothRoles))]
    public void A_third_party_that_kills_the_attacker_frees_the_victim(bool playerAttacks)
    {
        var duel = new Duel(playerAttacks);
        duel.Begin();

        duel.World.Combat.ApplyHit(duel.Attacker, new Hit(100f, "bullet", false, 0f, Vector2.UnitY, 0f, null, HitMethod.Firearm));
        Steps(duel.World, 2);

        Assert.False(duel.Attacker.IsAlive);
        Assert.Equal(StruggleOutcome.Interrupted, duel.Outcome);
        Assert.Equal(ActorState.KnockedDown, duel.Defender.State);
        Assert.Empty(duel.Ground.Struggles);
    }

    [Theory]
    [MemberData(nameof(BothRoles))]
    public void A_direct_shot_on_the_victim_kills_it_in_the_middle_of_a_struggle(bool playerAttacks)
    {
        var duel = new Duel(playerAttacks);
        duel.Begin();

        duel.World.Combat.ApplyHit(duel.Defender, new Hit(100f, "bullet", false, 0f, Vector2.UnitY, 0f, null, HitMethod.Firearm));
        Steps(duel.World, 3);

        Assert.False(duel.Defender.IsAlive);
        Assert.Equal(StruggleOutcome.Interrupted, duel.Outcome);
        Assert.Equal(ActorState.Active, duel.Attacker.State);
        Assert.Equal(HitMethod.Firearm, Events<ActorKilled>(duel.World).Single().Method);
    }

    [Fact]
    public void Only_one_attacker_holds_a_victim_and_the_others_can_still_hit_it()
    {
        DefinitionSet set = Action03Support.Definitions();
        GameWorld world = World(new LevelDefinitionBuilder(Room(16, 9), new Vector2(6, 4))
            .With(Enemy("dummy", 5.3f, 4, weapon: "none"), Enemy("dummy", 6.7f, 4, weapon: "bat")).Build(), set);
        Actor player = world.Player, first = world.Actors[1], second = world.Actors[2];
        Floor(world, player, HitMethod.Thrown, "thrown");

        Assert.True(world.Combat.TryExecute(first));
        Assert.False(world.Combat.TryExecute(second));
        for (int i = 0; i < 30; i++) world.Step(Dt, default);
        Assert.Single(world.Ground!.Struggles);

        // The second one strikes the held player with its bat: the blow lands and kills, as it would without the rules.
        world.Combat.ApplyHit(player, new Hit(100f, "blunt", false, 0f, Vector2.UnitX, 0f, second, HitMethod.Melee, set.Weapons["bat"]));
        Steps(world, 3);

        Assert.False(player.IsAlive);
        Assert.Empty(world.Ground.Struggles);
        Assert.Equal(ActorState.Active, first.State);
    }

    [Fact]
    public void A_victim_hit_by_a_knock_down_while_held_stays_conscious_and_keeps_struggling()
    {
        var duel = new Duel();
        Struggle struggle = duel.Begin();

        Floor(duel.World, duel.Defender, HitMethod.Door, "door", 3f);
        Steps(duel.World, 5);

        // As before the rules: a held character cannot be knocked down again, the executioner decides when it ends.
        Assert.Same(struggle, duel.Struggle);
        Assert.True(duel.Defender.Ground!.Conscious);
    }

    // --- Position choice ---

    [Theory]
    [InlineData(GroundSettings.Lateral, ExecutionAnimation.Stomp)]
    [InlineData(GroundSettings.Mounted, ExecutionAnimation.HeadBash)]
    public void A_preferred_position_picks_among_the_weapon_s_executions(string prefer, ExecutionAnimation expected)
    {
        for (int seed = 1; seed <= 8; seed++)
        {
            DefinitionSet set = Action03Support.Definitions(s => s.Struggle.Prefer = prefer);
            set.Weapons["unarmed"].Execution.Animations = [ExecutionAnimation.HeadBash, ExecutionAnimation.Stomp];
            GameWorld world = GameWorld.Create(new LevelDefinitionBuilder(Room(16, 9), new Vector2(6, 4)).With(Enemy("dummy", 6.7f, 4)).Build(), set, seed);
            Floor(world, world.Actors[1], HitMethod.Thrown, "thrown");

            Engage(world);

            Assert.Equal(expected, world.Player.ExecutionAnimation);
        }
    }

    [Fact]
    public void Without_a_preference_both_positions_come_up()
    {
        var seen = new HashSet<ExecutionAnimation>();
        for (int seed = 1; seed <= 16; seed++)
        {
            DefinitionSet set = Action03Support.Definitions();
            set.Weapons["unarmed"].Execution.Animations = [ExecutionAnimation.HeadBash, ExecutionAnimation.Stomp];
            GameWorld world = GameWorld.Create(new LevelDefinitionBuilder(Room(16, 9), new Vector2(6, 4)).With(Enemy("dummy", 6.7f, 4)).Build(), set, seed);
            Floor(world, world.Actors[1], HitMethod.Thrown, "thrown");
            Engage(world);
            seen.Add(world.Player.ExecutionAnimation);
        }

        Assert.Equal(2, seen.Count);
    }

    // --- With the real AI ---

    /// <summary>An unarmed enemy with its brain: it punches the player, who falls conscious, then comes to finish it off.</summary>
    private static (GameWorld World, Actor Player, Actor Enemy) Brawl(Action<GroundSettings>? configure = null)
    {
        DefinitionSet set = Action03Support.Definitions(s =>
        {
            s.Actors["brawler"] = new ActorGroundSettings { PressRate = 3f, Reaction = 0.3f };
            configure?.Invoke(s);
        });
        GameWorld world = World(new LevelDefinitionBuilder(Room(16, 9), new Vector2(6, 4), playerFacing: 0f)
            .With(Enemy("brawler", 9f, 4)).Build(), set);
        return (world, world.Player, world.Actors[1]);
    }

    [Fact]
    public void The_AI_floors_the_player_holds_it_and_kills_it_if_the_player_does_nothing()
    {
        (GameWorld world, Actor player, Actor enemy) = Brawl();

        Mash(world, 20f, until: () => !player.IsAlive);

        Assert.False(player.IsAlive);
        Assert.Equal("melee:unarmed", player.Ground!.Cause);
        Assert.Single(Events<StruggleStarted>(world));
        StruggleEnded ended = Assert.Single(Events<StruggleEnded>(world));
        Assert.Equal(StruggleOutcome.AttackerWon, ended.Outcome);
        Assert.Same(enemy, ended.Attacker);
        // The AI pressed like anybody: each of its presses is one exchange, at its rate, never a blow by a timer.
        int presses = Events<StruggleExchange>(world).Count();
        Assert.Equal(presses, Events<StruggleExchange>(world).Count(e => e.AttackerPressed && !e.DefenderPressed));
        Assert.InRange(presses, 4, 6);
    }

    [Fact]
    public void The_player_who_presses_breaks_free_gets_up_and_fights_on()
    {
        (GameWorld world, Actor player, Actor enemy) = Brawl();

        Mash(world, 20f, playerRate: 9f, until: () => world.Events.OfType<ActorRose>().Any(r => r.Actor == player));

        Assert.True(player.IsAlive);
        Assert.Contains(Events<StruggleEnded>(world), e => e.Outcome == StruggleOutcome.DefenderBrokeFree && e.Defender == player);
        Assert.Contains(Events<ActorRose>(world), r => r.Actor == player);
        Assert.True(enemy.IsAlive);
    }

    [Fact]
    public void The_AI_that_is_floored_conscious_gets_up_by_its_own_presses_and_resists_a_slow_player()
    {
        DefinitionSet set = Action03Support.Definitions(s => s.Actors["brawler"] = new ActorGroundSettings { PressRate = 4f, Reaction = 0.3f });
        GameWorld world = World(new LevelDefinitionBuilder(Room(16, 9), new Vector2(6, 4)).With(Enemy("brawler", 6.7f, 4, behavior: AiBehavior.Dormant)).Build(), set);
        Actor enemy = world.Actors[1];
        Floor(world, enemy, HitMethod.Thrown, "thrown", source: world.Player);
        Engage(world);

        // The player presses twice a second: 0.24 of gauge per second against the AI's 0.52.
        Mash(world, 10f, playerRate: 2f, until: () => world.Ground!.Struggles.Count == 0 && world.Events.OfType<StruggleEnded>().Any());

        Assert.Equal(StruggleOutcome.DefenderBrokeFree, Events<StruggleEnded>(world).Single().Outcome);
        Mash(world, 5f, until: () => enemy.State == ActorState.Active);
        Assert.Equal(ActorState.Active, enemy.State);
    }
}
