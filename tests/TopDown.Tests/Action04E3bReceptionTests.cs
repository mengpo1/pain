using System.Numerics;
using TopDown.Content;
using TopDown.Core.Ai;
using TopDown.Core.Definitions;
using TopDown.Core.Difficulty;
using TopDown.Core.Geometry;
using TopDown.Core.Ground;
using TopDown.Core.World;
using TopDown.Desktop;

namespace TopDown.Tests;

/// <summary>
/// ACTION-04/E3b, changes asked at the first reception (docs/review/action-04-e3b, § 12). R1: a punch breaks the run of whoever
/// takes it on its feet. R2: the dog takes two punches in Hard and Extreme, and dies as soon as somebody is astride it. The rest of the lot: Action04E3bTests.
/// </summary>
public class Action04E3bReceptionTests
{
    private const float Dt = 1f / 120f;
    private const float Knockback = 260f;

    private static readonly Lazy<ContentDatabase> Loaded = new(() => Action04Support.Chain(withAction04: true));
    private static ContentDatabase Pack => Loaded.Value;

    /// <summary>The same pack without the brake.</summary>
    private static readonly Lazy<ContentDatabase> Unbraked = new(() =>
    {
        ContentDatabase pack = Action04Support.Chain(withAction04: true);
        pack.Definitions.Punches!.SpeedKept = null;
        return pack;
    });

    private static GameWorld Create(LevelDefinition scene, string? level, ContentDatabase? pack = null, int seed = 1) =>
        DifficultySelection.CreateWorld(scene, (pack ?? Pack).Definitions, seed, null, level is null ? null : Pack.Difficulty!.Level(level));

    /// <summary>A bare room (tiles of 32), the player at (8, 5), the others where asked, bare-handed and asleep.</summary>
    private static LevelDefinition Room(params (string Definition, Vector2 Offset)[] others)
    {
        LevelDefinition room = BodyWidthTests.Copy(Pack.Levels["a04_poing"]);
        room.Actors.Clear();
        room.Player.Position = new Vector2(8f, 5f);
        foreach ((string definition, Vector2 offset) in others)
            room.Actors.Add(new LevelActor { Id = $"a{room.Actors.Count}", Definition = definition, Behavior = AiBehavior.Dormant, WeaponId = "none", FacingDegrees = 180f, Position = room.Player.Position + offset });
        return room;
    }

    private static readonly Vector2 Front = new(0.65f, 0f);

    private static void Punch(GameWorld world, Actor target, Actor? by, Vector2? direction = null) =>
        world.Combat.ApplyHit(target, new Hit(0f, "unarmed", true, 2.2f, direction ?? Vector2.UnitX, Knockback, by, HitMethod.Melee));

    private static void AssertVelocity(Vector2 expected, Actor actor)
    {
        Assert.Equal(expected.X, actor.Velocity.X, 2);
        Assert.Equal(expected.Y, actor.Velocity.Y, 2);
    }

    // ---------------- R1: the brake ----------------

    [Fact]
    public void R1_the_run_is_stopped_dead_at_every_level_and_the_shove_is_unchanged()
    {
        PunchSettings punches = Pack.Definitions.Punches!;
        Assert.Equal(new Dictionary<string, float> { ["easy"] = 0f, ["normal"] = 0f, ["hard"] = 0f, ["extreme"] = 0f }, punches.SpeedKept);
        Assert.Equal((0.5f, 0.3f), (punches.Recoil, punches.Stagger));
        Assert.Null(new PunchSettings().SpeedKept);
    }

    [Theory]
    [InlineData(null, 0f, false)] // no difficulty chosen: Normal
    [InlineData("easy", 0f, false)]
    [InlineData("normal", 0f, false)]
    [InlineData("hard", 0f, true)]
    [InlineData("extreme", 0f, true)]
    [InlineData("hard", 0.1f, true)]
    [InlineData("extreme", 0.2f, true)]
    public void R1_a_punch_leaves_a_share_of_the_speed_then_adds_its_shove(string? level, float kept, bool standing)
    {
        ContentDatabase pack = kept == 0f ? Pack : Action04Support.Chain(withAction04: true);
        if (kept != 0f) pack.Definitions.Punches!.SpeedKept![level!] = kept; // the setting stays open
        // Facing the punch, across it, away from it, at rest.
        foreach (Vector2 run in new[] { new Vector2(-195f, 0f), new Vector2(0f, 195f), new Vector2(100f, -60f), Vector2.Zero })
        {
            GameWorld world = Create(Room(("thug", Front)), level, pack);
            Actor thug = world.Actors[1];
            thug.Velocity = run;
            Punch(world, thug, world.Player);
            Assert.Equal(standing, thug.IsStaggered);
            AssertVelocity(run * kept + new Vector2(standing ? Knockback * 0.5f : Knockback, 0f), thug);
        }
    }

    [Fact]
    public void R1_the_shoves_of_two_punches_add_up_whole()
    {
        GameWorld world = Create(Room(("thug", Front), ("a03e1_rival", new Vector2(1.4f, 0f))), "extreme");
        Actor thug = world.Actors[1];
        thug.Velocity = new Vector2(-195f, 0f);
        Punch(world, thug, world.Player);
        Punch(world, thug, world.Actors[2], Vector2.UnitY);
        AssertVelocity(new Vector2(130f, 130f), thug);
    }

    [Fact]
    public void R1_whoever_can_fall_is_braked_and_only_by_a_punch()
    {
        GameWorld world = Create(Room(("brute", Front), ("thug", new Vector2(-3f, 0f)), ("dog", new Vector2(-3f, 2f))), "extreme");
        Assert.Equal([0f, 1f, 0f, 0f], world.Actors.Select(a => a.PunchSpeedKept));
        var run = new Vector2(-100f, 0f);

        // The brute, never floored, is shoved as before; the player is stopped too (R3), standing then falling.
        world.Actors[1].Velocity = run;
        Punch(world, world.Actors[1], world.Player);
        AssertVelocity(run + new Vector2(130f, 0f), world.Actors[1]);
        world.Player.Velocity = run;
        Punch(world, world.Player, world.Actors[2]);
        Assert.True(world.Player.IsStaggered);
        AssertVelocity(new Vector2(130f, 0f), world.Player);
        world.Player.Velocity = Vector2.Zero;
        Punch(world, world.Player, world.Actors[2]);
        Assert.Equal(ActorState.KnockedDown, world.Player.State);
        AssertVelocity(new Vector2(260f, 0f), world.Player);

        foreach ((HitMethod method, string type, bool knockdown) in new[] { (HitMethod.Melee, "blunt", true), (HitMethod.Thrown, "unarmed", true), (HitMethod.Door, "door", true), (HitMethod.Firearm, "bullet", false) })
        {
            world = Create(Room(("thug", Front)), "extreme");
            Actor thug = world.Actors[1];
            thug.Velocity = run;
            world.Combat.ApplyHit(thug, new Hit(0f, type, knockdown, 2f, Vector2.UnitX, 100f, world.Player, method));
            AssertVelocity(run + new Vector2(knockdown ? 100f : 50f, 0f), thug);
        }
    }

    [Fact]
    public void R1_on_the_floor_or_dazed_by_something_else_there_is_no_run_to_break()
    {
        foreach (bool floor in new[] { true, false })
        {
            GameWorld world = Create(Room(("thug", Front)), "normal");
            Actor thug = world.Actors[1];
            if (floor) thug.KnockDown(2f);
            else thug.Stun(1f);
            thug.Velocity = new Vector2(0f, 80f);
            Punch(world, thug, world.Player);
            AssertVelocity(new Vector2(260f, 80f), thug);
        }
    }

    [Fact]
    public void R1_without_the_setting_the_speed_is_left_alone()
    {
        foreach (string level in new[] { "normal", "extreme" })
        {
            GameWorld world = Create(Room(("thug", Front)), level, Unbraked.Value);
            Actor thug = world.Actors[1];
            Assert.Equal(1f, thug.PunchSpeedKept);
            thug.Velocity = new Vector2(-195f, 0f);
            Punch(world, thug, world.Player);
            AssertVelocity(new Vector2(-195f + (level == "extreme" ? 130f : 260f), 0f), thug);
        }
    }

    [Fact]
    public void R1_the_pack_sets_the_shove_and_a_level_it_does_not_list_is_not_braked()
    {
        ContentDatabase pack = Action04Support.Chain(withAction04: true);
        pack.Definitions.Punches!.Recoil = 1.5f;
        pack.Definitions.Punches.SpeedKept!.Remove("extreme");
        GameWorld world = Create(Room(("thug", Front)), "extreme", pack);
        Actor thug = world.Actors[1];
        thug.Velocity = new Vector2(-195f, 0f);
        Punch(world, thug, world.Player);
        Assert.True(thug.IsStaggered);
        AssertVelocity(new Vector2(-195f + Knockback * 1.5f, 0f), thug);
    }

    [Theory]
    [InlineData("thug")]
    [InlineData("dog")]
    public void R1_an_enemy_that_runs_in_no_longer_comes_closer_once_punched(string enemy)
    {
        float Advance(ContentDatabase pack, string level)
        {
            LevelDefinition scene = BodyWidthTests.Copy(Pack.Levels["a04_poing"]);
            scene.Actors[0].Definition = enemy;
            GameWorld world = Create(scene, level, pack);
            Actor foe = world.Actors[1];
            while (Vector2.Distance(foe.Position, world.Player.Position) > 26f) { world.Step(Dt, default); Assert.True(world.Time < 5f); }
            Assert.True(foe.Velocity.X < -150f);
            Punch(world, foe, world.Player);
            float from = foe.Position.X, closest = from;
            for (int i = 0; i < 30; i++) { world.Step(Dt, default); closest = MathF.Min(closest, foe.Position.X); }
            return from - closest;
        }

        Assert.True(Advance(Unbraked.Value, "extreme") > 0.05f); // what the owner saw
        foreach (string level in new[] { "easy", "normal", "hard", "extreme" }) Assert.Equal(0f, Advance(Pack, level));
    }

    [Theory]
    [InlineData("extreme")]
    [InlineData("normal")]
    public void R1_the_shove_never_goes_through_a_wall(string level)
    {
        // The right wall is thin (8 units in a tile of 32): it starts at x = 19 tiles + 12. Run at the player, along the wall, at rest; touching it or one unit away.
        foreach (Vector2 run in new[] { new Vector2(-195f, 0f), new Vector2(0f, 195f), new Vector2(195f, 0f), Vector2.Zero })
        {
            foreach (float gap in new[] { 0f, 1f })
            {
                GameWorld world = Create(Room(("thug", Front)), level);
                Actor thug = world.Actors[1];
                float limit = 19f * 32f + 12f - thug.Radius;
                thug.Position = new Vector2(limit - gap, 160f);
                world.Player.Position = thug.Position - new Vector2(21f, 0f);
                thug.Velocity = run;
                Punch(world, thug, world.Player);
                for (int i = 0; i < 35; i++) // within the stagger
                {
                    world.Step(Dt, default);
                    Assert.True(thug.Position.X <= limit + 0.01f, $"{run} {gap}: {thug.Position.X}");
                }

                Assert.True(thug.Position.X >= limit - 6f);
            }
        }
    }

    // ---------------- R2: two punches for the dog ----------------

    private static readonly string[] Levels = ["easy", "normal", "hard", "extreme"];

    [Theory]
    [InlineData(null, 1)]
    [InlineData("easy", 1)]
    [InlineData("normal", 1)]
    [InlineData("hard", 2)]
    [InlineData("extreme", 2)]
    public void R2_the_dog_falls_at_the_second_punch_in_Hard_and_Extreme(string? level, int punches)
    {
        GameWorld world = Create(Room(("dog", Front)), level);
        Actor dog = world.Actors[1];
        dog.Velocity = new Vector2(-290f, 0f);
        Punch(world, dog, world.Player);
        if (punches == 2)
        {
            Assert.True(dog.IsStaggered);
            AssertVelocity(new Vector2(-290f * dog.PunchSpeedKept + 130f, 0f), dog);
            Assert.True(dog.Velocity.X > 0f);
            Punch(world, dog, world.Player);
        }

        Assert.Equal(ActorState.KnockedDown, dog.State);
        Assert.True(dog.IsAlive);
        Assert.Equal(dog.Definition.Health, dog.Health);
    }

    [Theory]
    [InlineData(1.45f, true)]
    [InlineData(1.5f, true)]
    [InlineData(1.55f, false)]
    public void R2_the_first_punch_is_forgotten_after_a_second_and_a_half(float pause, bool falls)
    {
        foreach (string level in new[] { "hard", "extreme" })
        {
            GameWorld world = Create(Room(("dog", Front)), level);
            Actor dog = world.Actors[1];
            world.Player.Position = new Vector2(64f, 64f);
            Punch(world, dog, null);
            for (int i = 0; i < (int)MathF.Round(pause / Dt); i++) world.Step(Dt, default);
            Punch(world, dog, null);
            Assert.Equal(falls, dog.State == ActorState.KnockedDown);
            Assert.Equal(falls, !dog.IsStaggered);
            if (!falls) Punch(world, dog, null);
            Assert.Equal(ActorState.KnockedDown, dog.State);
        }
    }

    [Fact]
    public void R2_the_balance_of_a_level_replaces_the_coefficient_and_a_style_still_multiplies_it()
    {
        var pack = Action04Support.Chain(withAction04: true);
        pack.Definitions.StyleOf = a => a.Definition.Id == "dog" ? new CombatStyle("test", new Dictionary<string, float> { [CombatStyle.Balance] = 1.5f }) : null;
        foreach ((string level, float dog, float thug) in new[] { ("normal", 1.5f, 1f), ("easy", 1.5f, 1f), ("hard", 3f, 2f), ("extreme", 3f, 4f) })
        {
            GameWorld world = Create(Room(("dog", Front), ("thug", new Vector2(3f, 0f))), level, pack);
            Assert.Equal((dog, thug), (world.Actors[1].Strike.Balance, world.Actors[2].Strike.Balance));
            Assert.Equal(2f, world.Player.Strike.Balance); // its own, at every level
        }

        // "default" serves whoever has no value of its own, the immune and the player never; also where the level changes nothing else.
        pack.Definitions.StyleOf = null;
        pack.Definitions.Punches!.Actors["default"].BalanceAt = new() { ["easy"] = 3f };
        var easy = new DifficultyLevel("easy", new Dictionary<string, float>());
        Assert.True(easy.IsNeutral);
        GameWorld plain = DifficultySelection.CreateWorld(Room(("dog", Front), ("thug", new Vector2(3f, 0f)), ("brute", new Vector2(-4f, 0f))), pack.Definitions, 1, null, easy);
        Assert.Equal([2f, 3f, 3f, 1f], plain.Actors.Select(a => a.Strike.Balance));
    }

    /// <summary>No dog of the pack leaps: one that does, with the leap of the NOCT prototype.</summary>
    private static (GameWorld World, Actor Dog) Leaper(string level, LeapPhase phase)
    {
        ContentDatabase pack = Action04Support.Chain(withAction04: true);
        pack.Definitions.Actors["dog"].Ai.Leap = new LeapDefinition { MinRange = 55f, Range = 190f, WindUp = 0.5f, Speed = 600f, Distance = 230f, Recovery = 0.8f, Cooldown = 1.6f };
        GameWorld world = Create(Room(("dog", new Vector2(4f, 0f))), level, pack);
        Actor dog = world.Actors[1];
        Assert.True(world.Combat.TryLeap(dog, world.Player));
        if (phase == LeapPhase.Landing) world.Player.Position += new Vector2(0f, 100f); // it misses
        for (int i = 0; dog.LeapPhase != phase || dog.LeapPhaseElapsed < 0.03f; i++)
        {
            Assert.True(i < 240);
            world.Step(Dt, default);
        }

        return (world, dog);
    }

    [Theory]
    [InlineData("hard")]
    [InlineData("extreme")]
    public void R2_on_its_paws_before_or_after_a_leap_the_dog_staggers_and_gives_the_leap_up(string level)
    {
        foreach (LeapPhase phase in new[] { LeapPhase.Crouch, LeapPhase.Landing })
        {
            (GameWorld world, Actor dog) = Leaper(level, phase);
            Punch(world, dog, world.Player);
            Assert.True(dog.IsStaggered);
            Assert.Equal((LeapPhase.None, (Actor?)null), (dog.LeapPhase, dog.LeapTarget));
            Assert.Equal(1.6f, dog.LeapCooldown); // as after any leap: the punch does not let it leap again sooner
            world.ClearEvents();
            for (int i = 0; i < 30; i++) world.Step(Dt, default);
            Assert.Empty(world.Events.OfType<LeapLaunched>());
            Punch(world, dog, world.Player);
            Assert.Equal(ActorState.KnockedDown, dog.State);
        }
    }

    [Fact]
    public void R2_in_the_air_nothing_changes_the_speed_is_imposed_and_the_first_punch_floors()
    {
        // The leap sets its speed again at each step: a brake alone would do nothing.
        (GameWorld world, Actor dog) = Leaper("extreme", LeapPhase.Airborne);
        dog.Velocity = Vector2.Zero;
        world.Step(Dt, default);
        Assert.Equal(600f, dog.Velocity.Length(), 1);

        foreach (string level in Levels)
        {
            (world, dog) = Leaper(level, LeapPhase.Airborne);
            Vector2 speed = dog.Velocity;
            Punch(world, dog, world.Player);
            Assert.Equal((ActorState.KnockedDown, LeapPhase.None), (dog.State, dog.LeapPhase));
            AssertVelocity(speed + new Vector2(Knockback, 0f), dog);
        }
    }

    [Fact]
    public void R2_another_daze_still_leaves_a_leap_alone()
    {
        (_, Actor dog) = Leaper("extreme", LeapPhase.Crouch);
        dog.Stun(0.5f);
        Assert.Equal((ActorState.Leaping, LeapPhase.Crouch), (dog.State, dog.LeapPhase));
    }

    // ---------------- R2: astride the dog ----------------

    /// <summary>The player gets on a floored enemy in contact; the world as it is right after the key.</summary>
    private static (GameWorld World, Actor Victim) Mounting(string? level, string enemy, string weapon = "none", bool knockedOut = false, ContentDatabase? pack = null, params (string, Vector2)[] others)
    {
        LevelDefinition room = Room([(enemy, Front), .. others, ("guard", new Vector2(9f, 4f))]); // the last one asleep, so that the level does not end
        room.Player.WeaponId = weapon;
        GameWorld world = Create(room, level, pack);
        world.Ground!.PreferOverride = weapon == "none" ? GroundSettings.Mounted : null;
        Actor victim = world.Actors[1];
        world.Combat.ApplyHit(victim, knockedOut
            ? new Hit(0f, "door", true, 3f, Vector2.UnitX, 0f, world.Player, HitMethod.Door)
            : new Hit(0f, "thrown", true, 2f, Vector2.UnitX, 0f, world.Player, HitMethod.Thrown));
        Assert.Equal(!knockedOut, world.Ground.StateOf(victim).Conscious);
        world.ClearEvents();
        world.Step(Dt, new PlayerCommands { InteractPressed = true, AimTarget = victim.Position });
        Assert.Equal((ActorState.Executing, ActorState.BeingExecuted), (world.Player.State, victim.State));
        return (world, victim);
    }

    /// <summary>Steps until the end of the wind-up, not included: the next one is the transition.</summary>
    private static void ToTheLastStepBefore(GameWorld world, float windUp)
    {
        while (world.Player.ExecutionElapsed + Dt < windUp) { world.Step(Dt, default); Assert.True(world.Player.State == ActorState.Executing && world.Time < 9f); }
    }

    [Theory]
    [InlineData(null, false)]
    [InlineData("easy", false)]
    [InlineData("normal", false)]
    [InlineData("hard", false)]
    [InlineData("extreme", false)]
    [InlineData("normal", true)]
    [InlineData("extreme", true)] // knocked out, it would contest there (E3-3)
    public void R2_astride_the_dog_it_dies_at_the_moment_the_place_is_taken(string? level, bool knockedOut)
    {
        (GameWorld world, Actor dog) = Mounting(level, "dog", knockedOut: knockedOut);
        Actor player = world.Player;
        Assert.True(ExecutionPose.IsAstride(player.ExecutionAnimation));
        ToTheLastStepBefore(world, 0.2f);
        Assert.Equal(ActorState.BeingExecuted, dog.State);
        Assert.Equal(dog.Definition.Health, dog.Health);
        (Vector2 place, _) = ExecutionPose.For(player, dog, player.ExecutionAnimation, player.ExecutionSide);
        Assert.InRange(Vector2.Distance(place, player.Position), 0f, 1f); // really in place, not only in time

        world.Step(Dt, default);
        Assert.False(dog.IsAlive);
        Assert.Same(player, Assert.Single(world.Events.OfType<ActorKilled>()).Killer);
        Assert.True(player.ExecutionFinished);
        Assert.Null(player.ExecutionTarget);
        Assert.Null(dog.Executioner);

        // The next steps: nothing more happens to the body, and the player is free after the usual recovery.
        int steps = 0;
        while (!player.CanAct) { world.Step(Dt, new PlayerCommands { StrugglePressed = true }); Assert.True(++steps < 600); }
        Assert.InRange(steps, 14, 15); // 0.12 s
        Vector2 from = player.Position;
        for (int i = 0; i < 12; i++) world.Step(Dt, new PlayerCommands { Move = -Vector2.UnitX, AttackPressed = i == 0 });
        Assert.True(player.Position.X < from.X - 5f);
        Assert.Contains(world.Events.OfType<MeleeSwing>(), s => s.Attacker == player);
        Assert.Single(world.Events.OfType<ActorKilled>());
        Assert.Single(world.Events.OfType<ExecutionStrike>());
        Assert.Empty(world.Events.OfType<StruggleStarted>());
        Assert.Empty(world.Ground!.Struggles);
        Assert.False(world.Ground.StateOf(player).Pending);
    }

    [Fact]
    public void R2_the_dog_dies_only_once_the_player_is_there_even_with_a_shorter_wind_up_or_against_a_wall()
    {
        foreach (bool brawler in new[] { false, true })
            foreach (bool wall in new[] { false, true })
                for (int side = 0; side < 8; side++)
                {
                    LevelDefinition room = Room(("dog", Front), ("guard", new Vector2(9f, 4f)));
                    GameWorld world = DifficultySelection.CreateWorld(room, Pack.Definitions, 1, brawler ? Pack.Definitions.Modifiers["brawler"] : null, Pack.Difficulty!.Level("normal"));
                    Actor player = world.Player, dog = world.Actors[1];
                    // Its tail to the wall, the place astride is out of reach.
                    if (wall) dog.Position = new Vector2(19f * 32f + 12f - dog.Radius, 160f);
                    dog.KnockDown(5f);
                    dog.Facing = wall ? MathF.PI : 0f;
                    Vector2 from = Geo.FromAngle(side * MathF.PI / 4f) * 38f;
                    if (wall && from.X > 1f) continue;
                    player.Position = dog.Position + from;
                    world.Step(Dt, new PlayerCommands { InteractPressed = true, AimTarget = dog.Position });
                    Assert.Equal(ActorState.Executing, player.State);
                    float gap = 0f, previous = 0f;
                    while (dog.IsAlive)
                    {
                        Assert.True(world.Time < 1f, "never dies");
                        world.Step(Dt, default);
                        (previous, gap) = (gap, Vector2.Distance(player.Position, ExecutionPose.For(player, dog, player.ExecutionAnimation, player.ExecutionSide).Position));
                    }

                    // There, or no longer getting any closer.
                    Assert.True(wall ? gap > 0.5f && gap > previous - 0.1f : gap <= 0.5f, $"{brawler} {wall} {side}: {gap}");
                }
    }

    [Fact]
    public void R2_with_the_floor_rules_switched_off_the_dog_takes_the_usual_blows()
    {
        ContentDatabase pack = Action04Support.Chain(withAction04: true);
        GameWorld world = Create(Room(("dog", Front)), "normal", pack);
        world.Ground!.Settings.Enabled = false;
        Actor dog = world.Actors[1];
        dog.KnockDown(5f);
        world.Step(Dt, new PlayerCommands { InteractPressed = true, AimTarget = dog.Position });
        while (dog.IsAlive && world.Time < 3f) world.Step(Dt, default);
        Assert.False(dog.IsAlive);
        Assert.InRange(world.Time, 0.5f, 1.5f); // 0.21 s with the rule
    }

    [Theory]
    [InlineData("easy")]
    [InlineData("normal")]
    [InlineData("hard")]
    [InlineData("extreme")]
    public void R2_interrupted_before_the_place_is_taken_the_dog_lives(string level)
    {
        // The last step before the transition, and the step of the transition itself: the blow lands first.
        foreach (bool same in new[] { false, true })
        {
            (GameWorld world, Actor dog) = Mounting(level, "dog", others: ("thug", new Vector2(-0.65f, 0f)));
            Actor thug = world.Actors[2];
            if (same)
            {
                // Its swing (0.04 s) started so as to land on that very step.
                while (world.Player.ExecutionElapsed + Dt < 0.2f - 0.04f + Dt * 0.5f) { world.Step(Dt, default); Assert.True(dog.IsAlive && world.Time < 9f); }
                thug.Position = world.Player.Position - new Vector2(21f, 0f);
                thug.Facing = 0f;
                Assert.True(thug.BeginMeleeAttack(Pack.Definitions.Weapon("unarmed"), world.Time));
                while (!world.Player.IsStaggered) { Assert.True(dog.IsAlive); Assert.True(world.Player.ExecutionElapsed < 0.2f); world.Step(Dt, default); }
            }
            else
            {
                ToTheLastStepBefore(world, 0.2f);
                Punch(world, world.Player, thug);
            }

            // R3: one punch is enough to make the player let go, without flooring it.
            Assert.True(world.Player.IsStaggered);
            Assert.Null(world.Player.ExecutionTarget);
            Assert.Equal(ActorState.KnockedDown, dog.State);
            Assert.Null(dog.Executioner);
            float health = dog.Health;
            thug.Position = new Vector2(64f, 64f);
            thug.KnockDown(5f);
            for (int i = 0; i < 24; i++) world.Step(Dt, default);
            Assert.True(dog.IsAlive);
            Assert.Equal(health, dog.Health);
            Assert.Empty(world.Events.OfType<ActorKilled>());
            Assert.Empty(world.Ground!.Struggles);
        }
    }

    [Fact]
    public void R2_floored_and_left_alone_the_dog_gets_up_again()
    {
        foreach (string level in Levels)
        {
            GameWorld world = Create(Room(("dog", Front)), level);
            Actor dog = world.Actors[1];
            world.Player.Position = new Vector2(64f, 64f);
            Punch(world, dog, null);
            Punch(world, dog, null);
            Assert.Equal(ActorState.KnockedDown, dog.State);
            while (!dog.CanAct) { world.Step(Dt, default); Assert.True(dog.IsAlive); Assert.True(world.Time < 6f); }
        }
    }

    [Fact]
    public void R2_from_beside_the_dog_and_astride_a_human_the_struggle_stays()
    {
        foreach (string level in Levels)
        {
            foreach ((string enemy, string weapon) in new[] { ("dog", "pipe"), ("thug", "none"), ("guard", "none") })
            {
                (GameWorld world, Actor victim) = Mounting(level, enemy, weapon);
                Assert.Equal(enemy != "dog", ExecutionPose.IsAstride(world.Player.ExecutionAnimation));
                for (int i = 0; i < 26; i++) world.Step(Dt, default);
                Assert.Equal(ActorState.BeingExecuted, victim.State);
                // R4: in Easy and Normal, one press executes a human, still blow by blow: nobody dies from the place taken.
                bool alone = enemy != "dog" && (level is "easy" or "normal");
                Assert.Equal(alone ? 0 : 1, world.Events.OfType<StruggleStarted>().Count());
            }

            (GameWorld blade, Actor dog) = Mounting(level, "dog", "knife"); // astride too: the position decides, not the fists
            Assert.True(ExecutionPose.IsAstride(blade.Player.ExecutionAnimation));
            for (int i = 0; i < 40; i++) blade.Step(Dt, default);
            Assert.False(dog.IsAlive);
        }
    }

    [Fact]
    public void R2_the_rule_is_read_from_the_data_never_from_the_name()
    {
        ContentDatabase pack = Action04Support.Chain(withAction04: true);
        Dictionary<string, ActorGroundSettings> actors = pack.Definitions.Ground!.Actors;
        Assert.Equal(["dog"], actors.Where(a => a.Value.DiesWhenMounted is not null).Select(a => a.Key));
        bool Dies(string enemy)
        {
            (GameWorld world, Actor victim) = Mounting("extreme", enemy, pack: pack);
            for (int i = 0; i < 26; i++) world.Step(Dt, default);
            return !victim.IsAlive;
        }

        Assert.Equal((true, false), (Dies("dog"), Dies("thug")));
        actors["dog"].DiesWhenMounted = null;
        actors["default"].DiesWhenMounted = true;
        Assert.Equal((true, true), (Dies("dog"), Dies("thug")));
        actors["dog"].DiesWhenMounted = false;
        Assert.Equal((false, true), (Dies("dog"), Dies("thug")));
        // The rules of the floor switched off: the shipped execution, blow after blow.
        actors["dog"].DiesWhenMounted = true;
        pack.Definitions.Ground.Enabled = false;
        GameWorld off = Create(Room(("dog", Front)), "normal", pack);
        off.Actors[1].KnockDown(3f);
        off.Step(Dt, new PlayerCommands { InteractPressed = true, AimTarget = off.Actors[1].Position });
        for (int i = 0; i < 30; i++) off.Step(Dt, default);
        Assert.True(off.Actors[1].IsAlive);
    }

    // ---------------- R2: the scenes, with the keys of a player ----------------

    /// <summary>
    /// A player that waits, punches at 4.5/s whoever is in reach, and presses the execution key <paramref name="delay"/>
    /// seconds after the dog is down. Ends when the dog is dead or the player is hit.
    /// </summary>
    internal static (GameWorld World, bool Mounted) Hunt(LevelDefinition scene, string level, ContentDatabase pack, int seed, float delay)
    {
        GameWorld world = Create(scene, level, pack, seed);
        Actor dog = world.Actors[1];
        float downAt = float.NaN;
        bool mounted = false;
        while (world.Time < 8f && dog.IsAlive && world.Player.IsAlive && !world.Player.IsDown && world.Player.BalanceLost == 0f)
        {
            if (dog.State == ActorState.KnockedDown) { if (float.IsNaN(downAt)) downAt = world.Time; }
            else downAt = float.NaN;
            float distance = Vector2.Distance(dog.Position, world.Player.Position);
            world.Step(Dt, new PlayerCommands
            {
                AimTarget = dog.Position,
                Move = dog.IsDown && distance > 24f ? Vector2.Normalize(dog.Position - world.Player.Position) : Vector2.Zero,
                AttackPressed = !dog.IsDown && distance < 24f + MathF.Max(0f, Vector2.Dot(dog.Velocity, Vector2.Normalize(world.Player.Position - dog.Position))) * 0.05f, // the blow takes 0.04 s
                InteractPressed = world.Time - downAt >= delay && world.Player.State != ActorState.Executing,
            });
            mounted |= world.Player.State == ActorState.Executing;
        }

        return (world, mounted);
    }

    [Fact]
    public void R2_in_the_scene_the_dog_can_be_floored_then_mounted_at_every_level()
    {
        foreach (string level in Levels)
            for (int seed = 1; seed <= 10; seed++)
            {
                (GameWorld world, bool mounted) = Hunt(Pack.Levels["a04_chien"], level, Pack, seed, 0.25f);
                Assert.True(mounted && !world.Actors[1].IsAlive, $"{level} {seed}");
                Assert.Empty(world.Events.OfType<StruggleStarted>());
                Assert.Equal(AiState.Dormant, world.Actors[2].Brain!.State);
            }
    }

    [Fact]
    public void R2_in_the_second_scene_the_thug_can_interrupt_the_mount()
    {
        foreach (string level in Levels)
        {
            var ends = new List<(float Delay, bool Mounted, bool DogAlive)>();
            for (float delay = 0f; delay < 0.8f; delay += 0.05f)
            {
                (GameWorld world, bool mounted) = Hunt(Pack.Levels["a04_chien_interrompu"], level, Pack, 1, delay);
                ends.Add((delay, mounted, world.Actors[1].IsAlive));
            }

            Assert.Contains(ends, e => !e.DogAlive); // quick enough, the dog dies
            Assert.True(ends.Count(e => e is { Mounted: true, DogAlive: true }) >= 3, level + "\n" + string.Join("\n", ends)); // a window of 0.15 s at least
        }
    }
}
