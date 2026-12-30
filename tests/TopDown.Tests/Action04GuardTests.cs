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
