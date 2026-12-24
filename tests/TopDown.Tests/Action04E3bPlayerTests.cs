using System.Numerics;
using TopDown.Content;
using TopDown.Core.Ai;
using TopDown.Core.Definitions;
using TopDown.Core.Difficulty;
using TopDown.Core.World;
using TopDown.Desktop;

namespace TopDown.Tests;

/// <summary>
/// ACTION-04/E3b R3 (docs/review/action-04-e3b, § 13): the player takes two punches at every level and has the time to answer the
/// first; an ordinary enemy takes two in Hard; each has its own stagger. The measures are in Probes/Action04E3bR3Probes.cs.
/// </summary>
public class Action04E3bPlayerTests
{
    private const float Dt = 1f / 120f;
    private const float Knockback = 260f;

    private static readonly Lazy<ContentDatabase> Loaded = new(() => Action04Support.Chain(withAction04: true));
    private static ContentDatabase Pack => Loaded.Value;
    private static WeaponDefinition Fists => Pack.Definitions.Weapon("unarmed");

    private static GameWorld Create(LevelDefinition scene, string? level, ContentDatabase? pack = null, int seed = 1) =>
        DifficultySelection.CreateWorld(scene, (pack ?? Pack).Definitions, seed, null, level is null ? null : Pack.Difficulty!.Level(level));

    private static readonly Vector2 Front = new(0.65f, 0f);

    private static LevelDefinition Room(params (string Definition, Vector2 Offset)[] others)
    {
        LevelDefinition room = BodyWidthTests.Copy(Pack.Levels["a04_poing"]);
        room.Actors.Clear();
        room.Player.Position = new Vector2(8f, 5f);
        foreach ((string definition, Vector2 offset) in others)
            room.Actors.Add(new LevelActor { Id = $"a{room.Actors.Count}", Definition = definition, Behavior = AiBehavior.Dormant, WeaponId = "none", FacingDegrees = 180f, Position = room.Player.Position + offset });
        return room;
    }

    private static Hit Fist(Actor? by, float stun = 0f) => new(0f, "unarmed", true, 2.2f, Vector2.UnitX, Knockback, by, HitMethod.Melee, Fists, stun);

    private static void Wait(GameWorld world, float seconds)
    {
        for (int i = 0; i < (int)MathF.Round(seconds / Dt); i++) world.Step(Dt, default);
    }

    /// <summary>Steps it stays staggered, the one of the punch not counted.</summary>
    private static int Staggered(GameWorld world, Actor actor)
    {
        int steps = 0;
        while (actor.IsStaggered) { world.Step(Dt, default); Assert.True(++steps < 240); }
        return steps;
    }

    [Fact]
    public void The_brake_is_for_the_player_and_its_enemies_not_for_an_ally()
    {
        ContentDatabase pack = Action04Support.Chain(withAction04: true);
        ((Dictionary<string, ActorDefinition>)pack.Definitions.Actors)["ally"] = new ActorDefinition { Id = "ally", Faction = "player", Health = 100, Radius = 10, Ai = new AiDefinition { Behavior = AiBehavior.Dormant } };
        GameWorld world = Create(Room(("thug", Front), ("ally", new Vector2(3f, 0f))), "extreme", pack);
        Assert.Equal([0f, 0f, 1f], world.Actors.Select(a => a.PunchSpeedKept));
    }

    // ---------------- Two punches ----------------

    [Theory]
    [InlineData(null)]
    [InlineData("easy")]
    [InlineData("normal")]
    [InlineData("hard")]
    [InlineData("extreme")]
    public void The_first_punch_stops_the_player_and_its_swing_and_the_second_floors_it(string? level)
    {
        GameWorld world = Create(Room(("thug", Front)), level);
        Actor player = world.Player, thug = world.Actors[1];
        Assert.Equal(2f, player.Strike.Balance); // never the coefficient of the enemies
        world.Step(Dt, new PlayerCommands { AttackPressed = true, Move = -Vector2.UnitX, AimTarget = thug.Position });
        Assert.Equal(ActorState.Attacking, player.State);
        player.Velocity = new Vector2(-250f, 40f);
        world.Combat.ApplyHit(player, Fist(thug));
        Assert.True(player.IsStaggered);
        Assert.Null(player.CurrentAttack);
        Assert.Equal(new Vector2(130f, 0f), player.Velocity); // stopped dead, then half the shove, once
        Assert.Equal(player.Definition.Health, player.Health);
        world.Step(Dt, new PlayerCommands { AttackPressed = true, Move = -Vector2.UnitX, AimTarget = thug.Position });
        Assert.True(player.IsStaggered);
        Wait(world, 0.1f);
        Assert.DoesNotContain(world.Events.OfType<ActorHit>(), h => h.Target == thug); // the swing was lost

        player.Velocity = new Vector2(0f, 60f); // dazed: no run to break
        world.Combat.ApplyHit(player, Fist(thug));
        Assert.Equal(ActorState.KnockedDown, player.State);
        Assert.Equal(new Vector2(Knockback, 60f), player.Velocity); // the whole shove of a fall, once
        Assert.Single(world.Events.OfType<ActorKnockedDown>());
        Assert.Equal(player.Definition.Health, player.Health);
    }

    [Theory]
    [InlineData(1.45f, true)]
    [InlineData(1.5f, true)]
    [InlineData(1.55f, false)]
    public void The_player_is_whole_again_after_more_than_a_second_and_a_half(float pause, bool falls)
    {
        GameWorld world = Create(Room(("thug", new Vector2(6f, 3f))), "normal");
        world.Combat.ApplyHit(world.Player, Fist(null));
        Wait(world, pause);
        Assert.True(world.Player.CanAct);
        world.Combat.ApplyHit(world.Player, Fist(null));
        Assert.Equal(falls, world.Player.State == ActorState.KnockedDown);
        Assert.Equal(!falls, world.Player.IsStaggered);
    }

    [Fact]
    public void After_a_fall_the_player_takes_two_punches_again()
    {
        GameWorld world = Create(Room(("thug", new Vector2(6f, 3f))), "extreme");
        Actor player = world.Player;
        world.Combat.ApplyHit(player, Fist(null));
        world.Combat.ApplyHit(player, new Hit(0f, "door", true, 1f, Vector2.UnitX, 0f, null, HitMethod.Door));
        for (int i = 0; !player.CanAct; i++) { world.Step(Dt, new PlayerCommands { StrugglePressed = i % 20 == 0 }); Assert.True(i < 1200); }
        world.Combat.ApplyHit(player, Fist(null));
        Assert.True(player.IsStaggered);
        world.Combat.ApplyHit(player, Fist(null));
        Assert.Equal(ActorState.KnockedDown, player.State);
    }

    [Fact]
    public void Everything_but_a_punch_acts_on_the_player_as_without_the_settings()
    {
        ContentDatabase bare = Action04Support.Chain(withAction04: true);
        bare.Definitions.Punches!.Actors.Remove("player");
        bare.Definitions.Punches.SpeedKept = null;
        WeaponDefinition Weapon(string id) => Pack.Definitions.Weapon(id);
        var hits = new List<(string Name, Func<Actor, Hit> Make)>
        {
            ("door", by => new Hit(0f, "door", true, 1.5f, Vector2.UnitX, 200f, null, HitMethod.Door)),
            ("fists thrown", by => new Hit(0f, "unarmed", true, 1.5f, Vector2.UnitX, 200f, by, HitMethod.Thrown)),
            ("baton", by => new Hit(0f, "blunt", true, 1.5f, Vector2.UnitX, 200f, by, HitMethod.Melee)),
            ("kick without a fall", by => new Hit(0f, "unarmed", false, 0f, Vector2.UnitX, 200f, by, HitMethod.Melee, null, 0.4f)),
        };
        foreach (string id in new[] { "bite", "brute_fists", "bat", "knife" })
            hits.Add((id, by => new Hit(Weapon(id).Damage, Weapon(id).DamageType, Weapon(id).Knockdown, Weapon(id).KnockdownDuration, Vector2.UnitX, Weapon(id).Knockback, by, HitMethod.Melee, Weapon(id), Weapon(id).StunDuration)));
        foreach (bool staggering in new[] { false, true })
            foreach ((string name, Func<Actor, Hit> make) in hits)
            {
                (ActorState, float, Vector2, float, float) After(ContentDatabase pack)
                {
                    GameWorld world = Create(Room(("thug", Front)), "normal", pack);
                    Actor player = world.Player, thug = world.Actors[1];
                    player.Health = 1000f;
                    if (staggering) player.Stagger(0.2f);
                    player.Velocity = new Vector2(-100f, 30f);
                    world.Combat.ApplyHit(player, make(thug));
                    return (player.State, player.StateTimer, player.Velocity, player.Health, thug.AttackCooldown);
                }

                Assert.True(After(bare) == After(Pack), $"{name} {staggering}: {After(bare)} / {After(Pack)}");
            }
    }

    [Fact]
    public void Dazed_by_something_else_or_getting_up_the_player_falls_at_once()
    {
        GameWorld world = Create(Room(("thug", Front)), "easy");
        world.Player.Stun(1f);
        world.Combat.ApplyHit(world.Player, Fist(world.Actors[1]));
        Assert.Equal(ActorState.KnockedDown, world.Player.State);
        Assert.Equal(0f, world.Actors[1].AttackCooldown); // no respite either: it fell
    }

    // ---------------- The staggers ----------------

    [Theory]
    [InlineData("easy", 18, 0, 0)]
    [InlineData("normal", 24, 0, 0)]
    [InlineData("hard", 30, 60, 36)]
    [InlineData("extreme", 30, 54, 36)]
    public void Each_staggers_for_its_own_time_in_steps_of_120_a_second(string level, int player, int thug, int dog)
    {
        void Check(int steps, Func<GameWorld, Actor> who)
        {
            GameWorld world = Create(Room(("thug", new Vector2(5f, 3f)), ("dog", new Vector2(5f, -3f))), level);
            Actor target = who(world);
            world.Combat.ApplyHit(target, Fist(null));
            if (steps == 0) Assert.Equal(ActorState.KnockedDown, target.State); // no daze before an ordinary fall
            else Assert.InRange(Staggered(world, target), steps, steps + 1);
        }

        Check(player, w => w.Player);
        Check(thug, w => w.Actors[1]);
        Check(dog, w => w.Actors[2]);
    }

    [Fact]
    public void The_daze_of_the_weapon_is_the_shortest_stagger_and_the_fists_have_none()
    {
        Assert.Equal(0f, Fists.StunDuration);
        foreach ((float stun, float expected) in new[] { (0f, 0.2f), (0.1f, 0.2f), (0.6f, 0.6f) })
        {
            GameWorld world = Create(Room(("thug", Front)), "normal");
            world.Combat.ApplyHit(world.Player, Fist(world.Actors[1], stun));
            Assert.Equal(expected, world.Player.StateTimer, 4);
        }
    }

    [Fact]
    public void A_stagger_goes_own_level_then_own_then_default_level_then_default_then_the_file()
    {
        var punches = new PunchSettings { Stagger = 0.9f };
        Assert.Equal(0.9f, punches.StaggerOf("dog", "hard"));
        punches.Actors["default"] = new ActorPunchSettings { Stagger = 0.8f, Respite = 0.2f };
        Assert.Equal(0.8f, punches.StaggerOf("dog", "hard"));
        punches.Actors["default"].StaggerAt = new() { ["hard"] = 0.7f };
        Assert.Equal((0.7f, 0.8f), (punches.StaggerOf("dog", "hard"), punches.StaggerOf("dog", "easy")));
        punches.Actors["dog"] = new ActorPunchSettings { Stagger = 0.6f };
        Assert.Equal(0.6f, punches.StaggerOf("dog", "hard"));
        punches.Actors["dog"].StaggerAt = new() { ["hard"] = 0.5f };
        Assert.Equal((0.5f, 0.6f), (punches.StaggerOf("dog", "hard"), punches.StaggerOf("dog", "easy")));
        Assert.Equal((0.2f, 0f), (punches.RespiteOf("dog"), new PunchSettings().RespiteOf("dog")));
        punches.Actors["dog"].Respite = 0f;
        Assert.Equal(0f, punches.RespiteOf("dog"));
    }

    // ---------------- The respite ----------------

    [Fact]
    public void Only_the_enemy_whose_punch_leaves_the_player_standing_is_held_back()
    {
        GameWorld world = Create(Room(("thug", Front), ("guard", new Vector2(-0.65f, 0f))), "normal");
        Actor player = world.Player, thug = world.Actors[1], guard = world.Actors[2];
        thug.AttackCooldown = 0.2f;
        world.Combat.ApplyHit(player, Fist(thug));
        Assert.Equal((0.6f, 0f), (thug.AttackCooldown, guard.AttackCooldown));
        world.Combat.ApplyHit(player, Fist(guard));
        Assert.Equal(ActorState.KnockedDown, player.State);
        Assert.Equal(0f, guard.AttackCooldown); // the player fell: nothing to wait for

        // Longer already, it stays; and the player's own pace never changes.
        world = Create(Room(("thug", Front)), "extreme");
        world.Actors[1].AttackCooldown = 0.9f;
        world.Combat.ApplyHit(world.Player, Fist(world.Actors[1]));
        Assert.Equal(0.9f, world.Actors[1].AttackCooldown);
        world.Player.AttackCooldown = 0.1f;
        world.Combat.ApplyHit(world.Actors[1], Fist(world.Player));
        Assert.Equal(0.1f, world.Player.AttackCooldown);
    }

    /// <summary>In a04_poing, the thug comes and hits a player who waits; then the player answers after <paramref name="delay"/> seconds.</summary>
    private static (GameWorld World, List<(float Time, bool OnPlayer)> Blows) Answer(string level, int seed, float delay, bool punch, bool retreat)
    {
        LevelDefinition scene = BodyWidthTests.Copy(Pack.Levels["a04_poing"]);
        scene.Player.Position += new Vector2(4f, 0f);
        scene.Actors[0].Position += new Vector2(4f, 0f);
        GameWorld world = Create(scene, level, seed: seed);
        Actor player = world.Player, thug = world.Actors[1];
        var blows = new List<(float, bool)>();
        float free = float.NaN, first = float.NaN;
        while (!(world.Time > first + 1f))
        {
            Assert.True(world.Time < 8f);
            if (!float.IsNaN(first) && float.IsNaN(free) && player.CanAct) free = world.Time;
            bool now = world.Time >= free + delay;
            world.ClearEvents();
            world.Step(Dt, new PlayerCommands
            {
                AimTarget = thug.Position, AttackPressed = now && punch,
                Move = now && retreat ? Vector2.Normalize(player.Position - thug.Position) : Vector2.Zero,
            });
            foreach (ActorHit hit in world.Events.OfType<ActorHit>())
            {
                blows.Add((world.Time, hit.Target == player));
                if (hit.Target == player && float.IsNaN(first)) first = world.Time;
            }
        }

        return (world, blows);
    }

    [Theory]
    [InlineData("easy")]
    [InlineData("normal")]
    [InlineData("hard")]
    [InlineData("extreme")]
    public void After_the_first_blow_there_is_time_to_step_back_or_to_punch_first(string level)
    {
        for (int seed = 1; seed <= 5; seed++)
        {
            (GameWorld world, var blows) = Answer(level, seed, 0f, punch: false, retreat: false);
            Assert.Equal(2, blows.Count(b => b.OnPlayer)); // doing nothing, the second blow comes and floors
            Assert.InRange(blows[1].Time - blows[0].Time, 0.6f, 0.68f);
            Assert.True(world.Player.IsDown);

            (world, blows) = Answer(level, seed, 0.25f, punch: false, retreat: true);
            Assert.Single(blows);
            Assert.False(world.Player.IsDown);

            (world, blows) = Answer(level, seed, 0.25f, punch: true, retreat: false);
            Assert.False(blows[1].OnPlayer);
            Assert.False(world.Player.IsDown);
        }
    }

    // ---------------- Together ----------------

    [Fact]
    public void Two_punches_on_the_same_step_floor_the_player_and_crossed_punches_are_settled_in_order()
    {
        GameWorld world = Create(Room(("thug", Front), ("guard", new Vector2(-0.65f, 0f))), "easy");
        Actor player = world.Player, thug = world.Actors[1], guard = world.Actors[2];
        (thug.Facing, guard.Facing) = (MathF.PI, 0f);
        Assert.True(thug.BeginMeleeAttack(Fists, world.Time) && guard.BeginMeleeAttack(Fists, world.Time));
        Wait(world, 0.05f);
        Assert.Equal(2, world.Events.OfType<ActorHit>().Count(h => h.Target == player));
        Assert.Single(world.Events.OfType<ActorKnockedDown>());

        // The player and the enemy on the same step: whoever comes first in the world lands, the other's swing is broken.
        world = Create(Room(("thug", Front)), "extreme");
        (player, thug) = (world.Player, world.Actors[1]);
        thug.Facing = MathF.PI;
        Assert.True(player.BeginMeleeAttack(Fists, world.Time) && thug.BeginMeleeAttack(Fists, world.Time));
        for (int i = 0; i < 6; i++) world.Step(Dt, new PlayerCommands { AimTarget = thug.Position });
        ActorHit hit = Assert.Single(world.Events.OfType<ActorHit>());
        Assert.Same(thug, hit.Target);
        Assert.True(thug.IsStaggered);
    }

    [Fact]
    public void Against_a_wall_the_player_never_goes_through_it()
    {
        foreach (bool second in new[] { false, true })
        {
            GameWorld world = Create(Room(("thug", new Vector2(3f, 3f))), "normal");
            Actor player = world.Player;
            float limit = 19f * 32f + 12f - player.Radius;
            player.Position = new Vector2(limit, 160f);
            world.Combat.ApplyHit(player, Fist(null));
            if (second) world.Combat.ApplyHit(player, Fist(null));
            for (int i = 0; i < 60; i++)
            {
                world.Step(Dt, default);
                Assert.InRange(player.Position.X, limit - 1f, limit + 0.01f);
            }
        }
    }

    [Fact]
    public void Without_the_file_the_player_falls_at_the_first_punch_as_always()
    {
        ContentDatabase chain = Action04Support.Chain(withAction04: false);
        GameWorld world = GameWorld.Create(Room(("thug", Front)), chain.Definitions, seed: 1);
        world.Player.Velocity = new Vector2(-100f, 0f);
        world.Combat.ApplyHit(world.Player, Fist(world.Actors[1]));
        Assert.Equal(ActorState.KnockedDown, world.Player.State);
        Assert.Equal(new Vector2(160f, 0f), world.Player.Velocity);
        Assert.Equal((0f, 0f, 1f), (world.Actors[1].AttackCooldown, world.Player.PunchRespite, world.Player.PunchSpeedKept));
    }
}
