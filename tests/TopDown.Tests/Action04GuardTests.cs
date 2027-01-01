using System.Numerics;
using TopDown.Content;
using TopDown.Core.Ai;
using TopDown.Core.Definitions;
using TopDown.Core.World;
using TopDown.Desktop;
using TopDown.Desktop.Input;

namespace TopDown.Tests;

/// <summary>ACTION-04/E3c-E1: the bare-handed guard of the player.</summary>
public class Action04GuardTests
{
    private const float Dt = 1f / 120f;

    private static readonly Lazy<ContentDatabase> Loaded = new(() => Action04Support.Chain(withAction04: true));
    private static ContentDatabase Pack => Loaded.Value;
    private static WeaponDefinition Fists => Pack.Definitions.Weapon("unarmed");

    private static GameWorld Create(LevelDefinition scene, ContentDatabase pack) =>
        DifficultySelection.CreateWorld(scene, pack.Definitions, 1, null, pack.Difficulty!.Level("normal"));

    /// <summary>The player and a dormant thug away from it.</summary>
    private static GameWorld Room(ContentDatabase? pack = null)
    {
        LevelDefinition room = BodyWidthTests.Copy(Pack.Levels["a04_poing"]);
        room.Actors.Clear();
        room.Player.Position = new Vector2(8f, 5f);
        room.Actors.Add(new LevelActor { Id = "thug", Definition = "thug", Behavior = AiBehavior.Dormant, WeaponId = "none", FacingDegrees = 180f, Position = new Vector2(14f, 8f) });
        return Create(room, pack ?? Pack);
    }

    private static LevelDefinition Duel()
    {
        LevelDefinition scene = BodyWidthTests.Copy(Pack.Levels["a04_poing"]);
        scene.Player.Position += new Vector2(4f, 0f);
        scene.Actors[0].Position += new Vector2(4f, 0f);
        return scene;
    }

    private static void Run(GameWorld world, int steps, bool guard, PlayerCommands commands = default)
    {
        commands.GuardHeld = guard;
        for (int i = 0; i < steps; i++)
        {
            commands.AimTarget = world.Player.Position + new Vector2(100f, 0f);
            world.Step(Dt, commands);
        }
    }

    /// <summary>A punch of the thug from this angle around the player, who aims at 0 degrees.</summary>
    private static void Punch(GameWorld world, float degrees = 0f)
    {
        Actor thug = world.Actors[1];
        Vector2 before = thug.Position;
        float angle = degrees * MathF.PI / 180f;
        var offset = new Vector2((float)Math.Cos(angle), (float)Math.Sin(angle));
        thug.Position = world.Player.Position + offset * 40f;
        world.Combat.ApplyHit(world.Player, new Hit(0f, "unarmed", true, 2.2f, -offset, 260f, thug, HitMethod.Melee, Fists));
        thug.Position = before;
    }

    private static int Hits(GameWorld world) => world.Events.OfType<ActorHit>().Count(h => h.Target == world.Player);

    // --- E3c-E2: parry and voluntary riposte ---

    private static bool Parried(GameWorld world) => world.Guard!.LastParryTime > 0f;

    /// <summary>One step with a fresh press of the guard key.</summary>
    private static void Press(GameWorld world, float dt = Dt, bool attack = false) =>
        world.Step(dt, new PlayerCommands { AimTarget = world.Player.Position + new Vector2(100f, 0f), GuardHeld = true, ParryPressed = true, AttackPressed = attack });

    private static void Hold(GameWorld world, int steps, float dt)
    {
        for (int i = 0; i < steps; i++)
            world.Step(dt, new PlayerCommands { AimTarget = world.Player.Position + new Vector2(100f, 0f), GuardHeld = true });
    }

    private static void AssertOrdinaryBlock(GameWorld world)
    {
        Punch(world);
        Assert.False(Parried(world));
        Assert.False(world.Actors[1].IsStaggered);
        Assert.Equal((0, 1), (Hits(world), world.Guard!.BlocksLeft));
    }

    [Theory]
    [InlineData(60, 0, true)]
    [InlineData(60, 8, true)]
    [InlineData(60, 9, false)]
    [InlineData(120, 0, true)]
    [InlineData(120, 17, true)]
    [InlineData(120, 18, false)]
    public void A_fresh_press_parries_for_150_ms_then_blocks(int rate, int stepsAfter, bool parried)
    {
        GameWorld world = Room();
        Press(world, 1f / rate);
        Hold(world, stepsAfter, 1f / rate);
        if (!parried)
        {
            AssertOrdinaryBlock(world);
            return;
        }

        Punch(world);
        Assert.True(Parried(world));
        Assert.True(world.Guard!.JustParried);
        Assert.True(world.Guard.IsRaised);
        Assert.True(world.Actors[1].IsStaggered);
        Assert.Equal(0f, world.Actors[1].AttackCooldown); // no respite added
        Assert.Equal((0, 2, 0f), (Hits(world), world.Guard.BlocksLeft, world.Player.BalanceLost));
        Assert.Equal(Vector2.Zero, world.Player.Velocity);
    }

    [Theory]
    [InlineData(0.10f, 12)]
    [InlineData(0.15f, 18)]
    [InlineData(0.20f, 24)]
    public void The_window_follows_the_setting(float window, int steps)
    {
        ContentDatabase pack = Action04Support.Chain(withAction04: true);
        pack.Definitions.Punches!.ParryWindow = window;
        GameWorld inside = Room(pack), outside = Room(pack);
        Press(inside);
        Hold(inside, steps - 1, Dt);
        Punch(inside);
        Assert.True(Parried(inside));
        Press(outside);
        Hold(outside, steps, Dt);
        AssertOrdinaryBlock(outside);
    }

    [Fact]
    public void The_parry_is_off_by_default_and_on_in_the_pack()
    {
        Assert.Equal(0f, new PunchSettings().ParryWindow);
        Assert.Equal(0.15f, Pack.Definitions.Punches!.ParryWindow);
        ContentDatabase pack = Action04Support.Chain(withAction04: true);
        pack.Definitions.Punches!.ParryWindow = 0f;
        GameWorld world = Room(pack);
        Press(world);
        AssertOrdinaryBlock(world);
    }

    [Fact]
    public void Holding_the_key_never_parries_and_never_opens_a_second_window()
    {
        GameWorld world = Room();
        Run(world, 1, guard: true);
        AssertOrdinaryBlock(world);

        world = Room();
        // Even a press flag that never goes down is one press: a release is needed.
        Run(world, 65, guard: true, new PlayerCommands { ParryPressed = true });
        AssertOrdinaryBlock(world);
    }

    [Theory]
    [InlineData(59, false)]
    [InlineData(60, true)]
    public void Two_windows_start_at_least_half_a_second_apart_even_when_missed(int stepsBetween, bool parried)
    {
        GameWorld world = Room();
        Press(world);
        Run(world, stepsBetween - 1, guard: false);
        Press(world);
        if (!parried)
        {
            AssertOrdinaryBlock(world);
            return;
        }

        Punch(world);
        Assert.True(Parried(world));
    }

    [Fact]
    public void A_release_a_lost_guard_or_a_pause_closes_the_window()
    {
        GameWorld released = Room();
        Press(released);
        Run(released, 1, guard: false);
        Run(released, 1, guard: true);
        AssertOrdinaryBlock(released);

        GameWorld armed = Room();
        Press(armed);
        armed.Player.Weapon = new WeaponInstance(Pack.Definitions.Weapon("bat"));
        Run(armed, 1, guard: true);
        armed.Player.Weapon = null;
        Run(armed, 1, guard: true);
        AssertOrdinaryBlock(armed);

        GameWorld paused = Room();
        Press(paused);
        paused.Guard!.CancelParry();
        Run(paused, 1, guard: true);
        AssertOrdinaryBlock(paused);
    }

    [Fact]
    public void An_attack_does_not_parry_and_a_press_during_it_is_not_kept()
    {
        GameWorld world = Room();
        Press(world, attack: true);
        Assert.Equal(ActorState.Attacking, world.Player.State);
        Punch(world);
        Assert.False(Parried(world));
        Assert.Equal(1, Hits(world));

        world = Room();
        Run(world, 1, guard: false, new PlayerCommands { AttackPressed = true });
        Press(world);
        for (int i = 0; i < 240 && world.Player.State != ActorState.Active; i++) Run(world, 1, guard: true);
        Assert.True(world.Guard!.IsRaised);
        AssertOrdinaryBlock(world);
    }

    [Fact]
    public void A_broken_guard_does_not_parry()
    {
        GameWorld world = Room();
        Run(world, 1, guard: true);
        for (int i = 0; i < 3; i++) Punch(world);
        Run(world, 45, guard: false);
        Press(world);
        Punch(world);
        Assert.False(Parried(world));
        Assert.Equal(1, Hits(world));
    }

    [Theory]
    [InlineData(61f)]
    [InlineData(-61f)]
    [InlineData(180f)]
    public void A_punch_outside_the_arc_is_not_parried(float degrees)
    {
        GameWorld world = Room();
        Press(world);
        Punch(world, degrees);
        Assert.False(Parried(world));
        Assert.False(world.Actors[1].IsStaggered);
        Assert.Equal(1, Hits(world));
    }

    [Fact]
    public void Only_the_first_of_two_simultaneous_punches_is_parried()
    {
        GameWorld world = Room();
        Press(world);
        Punch(world);
        Punch(world);
        Assert.True(Parried(world));
        Assert.Equal((0, 1), (Hits(world), world.Guard!.BlocksLeft));

        world = Room();
        Press(world);
        Punch(world);
        Punch(world, 180f);
        Assert.True(Parried(world));
        Assert.Equal((1, 2), (Hits(world), world.Guard!.BlocksLeft));
        Assert.True(world.Player.IsStaggered);
    }

    /// <summary>Plays the duel until the player parries a real punch of the thug, pressing just before its impact.</summary>
    private static GameWorld ParriedDuel()
    {
        GameWorld world = Create(Duel(), Pack);
        Actor thug = world.Actors[1];
        bool held = false;
        ActorState before = thug.State;
        for (int step = 0; step < 960 && !Parried(world); step++)
        {
            bool due = thug.State == ActorState.Attacking && thug.CurrentAttack is { } attack && attack.HitDelay - thug.AttackElapsed <= 0.05f;
            before = thug.State;
            world.Step(Dt, new PlayerCommands { AimTarget = thug.Position, GuardHeld = held || due, ParryPressed = due && !held });
            held |= due;
        }

        Assert.True(Parried(world), "The punch of the thug was not parried.");
        Assert.Equal(ActorState.Attacking, before);
        Assert.True(thug.IsStaggered);
        Assert.Null(thug.CurrentAttack);
        Assert.Equal((0, 2), (Hits(world), world.Guard!.BlocksLeft));
        return world;
    }

    [Fact]
    public void A_parry_staggers_the_attacker_briefly_and_never_strikes_by_itself()
    {
        GameWorld world = ParriedDuel();
        Actor thug = world.Actors[1];
        int steps = 0;
        while (thug.IsStaggered && steps < 120)
        {
            world.Step(Dt, new PlayerCommands { AimTarget = thug.Position, GuardHeld = true });
            steps++;
        }

        Assert.InRange(steps, 41, 43);
        Assert.Equal(0, world.Player.AttackCount);
        Assert.DoesNotContain(world.Events.OfType<ActorHit>(), h => h.Target == thug);
    }

    [Fact]
    public void A_click_after_a_parry_lands_an_ordinary_punch()
    {
        GameWorld world = ParriedDuel();
        Actor thug = world.Actors[1];
        for (int i = 0; i < 42; i++)
            world.Step(Dt, new PlayerCommands { AimTarget = thug.Position, AttackPressed = i == 0 });
        Assert.Equal(1, world.Player.AttackCount);
        Assert.Contains(world.Events.OfType<ActorHit>(), h => h.Target == thug && h.Source == world.Player);
    }

    /// <summary>Measure: does the riposte reach at these distances, standing still or walking in? The reach itself is unchanged.</summary>
    [Theory]
    [InlineData(28f)]
    [InlineData(34f)]
    public void Measure_the_reach_of_the_riposte(float distance)
    {
        bool Riposte(bool walk, out bool expected)
        {
            GameWorld world = Room();
            Actor player = world.Player, thug = world.Actors[1];
            Press(world);
            thug.Position = player.Position + new Vector2(distance, 0f);
            world.Combat.ApplyHit(player, new Hit(0f, "unarmed", true, 2.2f, -Vector2.UnitX, 260f, thug, HitMethod.Melee, Fists));
            Assert.True(Parried(world));
            expected = distance <= world.Combat.CurrentWeapon(player).Range + thug.Radius;
            for (int i = 0; i < 42; i++)
                world.Step(Dt, new PlayerCommands { AimTarget = thug.Position, AttackPressed = i == 0, Move = walk ? Vector2.UnitX : Vector2.Zero });
            return world.Events.OfType<ActorHit>().Any(h => h.Target == thug && h.Source == player);
        }

        bool still = Riposte(walk: false, out bool inReach);
        bool walking = Riposte(walk: true, out _);
        Console.WriteLine($"Riposte at {distance}: standing {still}, walking {walking}.");
        Assert.Equal(inReach, still);
        Assert.True(walking || !still);
    }

    [Theory]
    [InlineData(0f, true)]
    [InlineData(60f, true)]
    [InlineData(-60f, true)]
    [InlineData(61f, false)]
    [InlineData(-61f, false)]
    [InlineData(90f, false)]
    [InlineData(180f, false)]
    public void Only_punches_from_the_front_arc_are_blocked(float degrees, bool blocked)
    {
        GameWorld world = Room();
        Run(world, 1, guard: true);
        Punch(world, degrees);
        Assert.Equal(blocked ? 0 : 1, Hits(world));
        Assert.Equal(!blocked, world.Player.IsStaggered);
        Assert.Equal(blocked ? 1 : 2, world.Guard!.BlocksLeft);
        if (!blocked) return;
        Assert.Equal(0f, world.Player.BalanceLost);
        Assert.Equal(0f, world.Actors[1].AttackCooldown); // no respite
        Assert.InRange(world.Player.Velocity.Length(), 1f, 60f);
    }

    [Fact]
    public void Other_impacts_go_through_the_guard()
    {
        var hits = new List<Func<Actor, Hit>>
        {
            by => new Hit(0f, "door", true, 1.5f, -Vector2.UnitX, 200f, null, HitMethod.Door),
            by => new Hit(0f, "unarmed", true, 1.5f, -Vector2.UnitX, 200f, by, HitMethod.Thrown),
            by => new Hit(1f, "bullet", false, 0f, -Vector2.UnitX, 50f, by, HitMethod.Firearm),
        };
        foreach (string id in new[] { "bite", "brute_fists", "bat", "knife" })
        {
            WeaponDefinition weapon = Pack.Definitions.Weapon(id);
            hits.Add(by => new Hit(weapon.Damage, weapon.DamageType, weapon.Knockdown, weapon.KnockdownDuration, -Vector2.UnitX, weapon.Knockback, by, HitMethod.Melee, weapon, weapon.StunDuration));
        }

        foreach (Func<Actor, Hit> make in hits)
        {
            GameWorld world = Room();
            Run(world, 1, guard: true);
            world.Actors[1].Position = world.Player.Position + new Vector2(40f, 0f);
            world.Combat.ApplyHit(world.Player, make(world.Actors[1]));
            Assert.Equal(1, Hits(world));
            Assert.Equal(2, world.Guard!.BlocksLeft);
        }
    }

    [Fact]
    public void The_third_punch_is_absorbed_and_breaks_the_guard_then_punches_count_as_usual()
    {
        GameWorld world = Room();
        Actor player = world.Player;
        Run(world, 1, guard: true);
        Punch(world);
        Punch(world);
        Assert.True(world.Guard!.IsRaised);
        Punch(world);
        Assert.True(world.Guard.IsBroken);
        Assert.False(world.Guard.IsRaised);
        Assert.True(player.IsStaggered);
        Assert.Equal((0, 0f), (Hits(world), player.BalanceLost));
        Punch(world);
        Assert.True(player.IsStaggered);
        Assert.Equal((1, 1f), (Hits(world), player.BalanceLost));
        Punch(world);
        Assert.Equal(ActorState.KnockedDown, player.State);
    }

    [Fact]
    public void A_broken_guard_lasts_a_third_of_a_second_and_needs_a_release()
    {
        GameWorld world = Room();
        Run(world, 1, guard: true);
        for (int i = 0; i < 3; i++) Punch(world);
        Run(world, 34, guard: true);
        Assert.True(world.Guard!.IsBroken);
        Run(world, 3, guard: true);
        Assert.False(world.Guard.IsBroken);
        Assert.True(world.Player.CanAct);
        Run(world, 240, guard: true);
        Assert.False(world.Guard.IsRaised);
        Run(world, 1, guard: false);
        Run(world, 1, guard: true);
        Assert.True(world.Guard.IsRaised);
        Assert.Equal(2, world.Guard.BlocksLeft);
    }

    [Fact]
    public void A_quick_release_after_a_break_does_not_give_the_guard_back()
    {
        GameWorld world = Room();
        Run(world, 1, guard: true);
        for (int i = 0; i < 3; i++) Punch(world);
        Run(world, 45, guard: false);
        Run(world, 1, guard: true);
        Assert.False(world.Guard!.IsRaised);
        Punch(world);
        Assert.Equal(1, Hits(world));
    }

    [Fact]
    public void The_blocks_come_back_after_a_whole_second_not_by_tapping()
    {
        GameWorld world = Room();
        Run(world, 1, guard: true);
        Punch(world);
        Punch(world);
        for (int i = 0; i < 5; i++)
        {
            Run(world, 60, guard: false);
            Run(world, 1, guard: true);
        }

        Assert.Equal(0, world.Guard!.BlocksLeft);
        Run(world, 118, guard: false);
        Assert.Equal(0, world.Guard.BlocksLeft);
        Run(world, 3, guard: false);
        Assert.Equal(2, world.Guard.BlocksLeft);
    }

    [Fact]
    public void A_hit_restarts_the_recovery()
    {
        GameWorld world = Room();
        Run(world, 1, guard: true);
        Punch(world);
        Punch(world);
        Run(world, 100, guard: false);
        Punch(world);
        Assert.Equal(1, Hits(world));
        Run(world, 100, guard: false);
        Assert.Equal(0, world.Guard!.BlocksLeft);
        Run(world, 22, guard: false);
        Assert.Equal(2, world.Guard.BlocksLeft);
    }

    [Fact]
    public void Guarding_walks_at_half_speed_and_never_runs()
    {
        GameWorld world = Room();
        Actor player = world.Player;
        Run(world, 5, guard: true, new PlayerCommands { Move = Vector2.UnitY, Run = true });
        Assert.True(world.Guard!.IsRaised);
        Assert.False(player.IsRunning);
        Assert.Equal(player.Definition.Speed * 0.5f, player.MoveSpeed, 3);
        Run(world, 1, guard: false, new PlayerCommands { Move = Vector2.UnitY });
        Assert.Equal(player.Definition.Speed, player.MoveSpeed, 3);
    }

    [Fact]
    public void An_attack_leaves_the_guard_and_the_guard_never_cancels_an_attack()
    {
        GameWorld world = Room();
        Actor player = world.Player;
        Run(world, 1, guard: true);
        Run(world, 1, guard: true, new PlayerCommands { AttackPressed = true });
        Assert.Equal(ActorState.Attacking, player.State);
        Assert.False(world.Guard!.IsRaised);
        Run(world, 1, guard: false);
        Run(world, 1, guard: true);
        Assert.Equal(ActorState.Attacking, player.State);
        Assert.NotNull(player.CurrentAttack);
        Punch(world);
        Assert.Equal(1, Hits(world));
    }

    [Fact]
    public void No_guard_with_a_weapon_or_during_an_execution()
    {
        GameWorld world = Room();
        Run(world, 1, guard: true);
        world.Player.Weapon = new WeaponInstance(Pack.Definitions.Weapon("bat"));
        Assert.False(world.Guard!.IsRaised);
        world.Player.Weapon = null;
        Assert.True(world.Guard.IsRaised);
        world.Actors[1].KnockDown(2f);
        Assert.True(world.Player.BeginExecution(world.Actors[1], Fists, 0.5f));
        Assert.False(world.Guard.IsRaised);
    }

    [Fact]
    public void Without_the_option_or_without_the_key_the_rules_are_unchanged()
    {
        Assert.False(new PunchSettings().Guard);
        ContentDatabase bare = Action04Support.Chain(withAction04: true);
        bare.Definitions.Punches!.Guard = false;
        GameWorld off = Room(bare);
        Assert.Null(off.Guard);
        Run(off, 1, guard: true);
        Punch(off);
        Assert.True(off.Player.IsStaggered);

        off = Create(Duel(), bare);
        GameWorld unused = Create(Duel(), Pack);
        Assert.NotNull(unused.Guard);
        for (int i = 0; i < 600; i++)
        {
            Run(off, 1, guard: true); // ignored without the option
            Run(unused, 1, guard: false);
            Assert.Equal(off.Actors.Select(a => (a.Position, a.Velocity, a.State, a.Health, a.AttackCooldown)),
                unused.Actors.Select(a => (a.Position, a.Velocity, a.State, a.Health, a.AttackCooldown)));
        }
    }

    [Fact]
    public void The_guard_key_is_F_and_can_be_changed()
    {
        InputBindings bindings = InputBindings.Create(null, _ => { });
        Assert.Equal("F", Assert.Single(bindings.For(GameAction.Guard)).ToString());
        bindings = InputBindings.Create(new Dictionary<string, List<string>> { ["Guard"] = ["C"] }, _ => { });
        Assert.Equal("C", Assert.Single(bindings.For(GameAction.Guard)).ToString());
    }

    /// <summary>
    /// Measure in a04_poing: simulation steps between the start of the thug's attack and its impact. This is the time of the
    /// rule, not the moment the player can see the attack coming.
    /// </summary>
    [Fact]
    public void Measure_steps_from_the_attack_of_the_thug_to_its_impact()
    {
        GameWorld world = Create(Duel(), Pack);
        Actor thug = world.Actors[1];
        int started = -1, impact = -1;
        float delay = 0f;
        for (int step = 0; step < 960 && impact < 0; step++)
        {
            world.ClearEvents();
            world.Step(Dt, new PlayerCommands { AimTarget = thug.Position });
            if (world.Events.OfType<MeleeSwing>().FirstOrDefault(s => s.Attacker == thug) is { } swing) (started, delay) = (step, swing.Weapon.HitDelay);
            if (Hits(world) > 0) impact = step;
        }

        Assert.True(started >= 0 && impact >= 0, "The thug never hit the player.");
        int measured = impact - started, expected = (int)MathF.Round(delay / Dt);
        Console.WriteLine($"a04_poing: {measured} steps of 1/120 s from attack start to impact.");
        Assert.InRange(measured, expected - 1, expected + 1);
    }

    [Fact]
    public void In_a04_poing_the_guard_blocks_the_first_punch_of_the_thug()
    {
        GameWorld world = Create(Duel(), Pack);
        for (int step = 0; step < 960 && world.Guard!.BlocksLeft == 2; step++)
            world.Step(Dt, new PlayerCommands { AimTarget = world.Actors[1].Position, GuardHeld = true });
        Assert.Equal(1, world.Guard!.BlocksLeft);
        Assert.Equal(0, Hits(world));
        Assert.Equal(ActorState.Active, world.Player.State);
    }
}
