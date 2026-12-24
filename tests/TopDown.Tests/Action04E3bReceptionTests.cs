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
/// takes it on its feet. The rest of the lot: Action04E3bTests.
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
    public void R1_the_trial_values_are_those_of_the_mandate_and_the_shove_is_unchanged()
    {
        PunchSettings punches = Pack.Definitions.Punches!;
        Assert.Equal(new Dictionary<string, float> { ["easy"] = 0f, ["normal"] = 0f, ["hard"] = 0.1f, ["extreme"] = 0.2f }, punches.SpeedKept);
        Assert.Equal((0.5f, 0.3f), (punches.Recoil, punches.Stagger));
        Assert.Null(new PunchSettings().SpeedKept);
    }

    [Theory]
    [InlineData(null, 0f, false)] // no difficulty chosen: Normal
    [InlineData("easy", 0f, false)]
    [InlineData("normal", 0f, false)]
    [InlineData("hard", 0.1f, false)]
    [InlineData("extreme", 0.2f, true)]
    public void R1_a_punch_leaves_a_share_of_the_speed_then_adds_its_shove(string? level, float kept, bool standing)
    {
        // Facing the punch, across it, away from it, at rest.
        foreach (Vector2 run in new[] { new Vector2(-195f, 0f), new Vector2(0f, 195f), new Vector2(100f, -60f), Vector2.Zero })
        {
            GameWorld world = Create(Room(("thug", Front)), level);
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
        AssertVelocity(new Vector2(-195f * 0.2f + 130f, 130f), thug);
    }

    [Fact]
    public void R1_only_the_enemies_that_can_fall_are_braked_and_only_by_a_punch()
    {
        GameWorld world = Create(Room(("brute", Front), ("thug", new Vector2(-3f, 0f)), ("dog", new Vector2(-3f, 2f))), "extreme");
        Assert.Equal([1f, 1f, 0.2f, 0.2f], world.Actors.Select(a => a.PunchSpeedKept));
        var run = new Vector2(-100f, 0f);

        // The brute, never floored, is shoved as before; the player falls as before.
        world.Actors[1].Velocity = run;
        Punch(world, world.Actors[1], world.Player);
        AssertVelocity(run + new Vector2(130f, 0f), world.Actors[1]);
        world.Player.Velocity = run;
        Punch(world, world.Player, world.Actors[2]);
        Assert.Equal(ActorState.KnockedDown, world.Player.State);
        AssertVelocity(run + new Vector2(260f, 0f), world.Player);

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
                for (int i = 0; i < 35; i++) // the stagger
                {
                    world.Step(Dt, default);
                    Assert.True(thug.Position.X <= limit + 0.01f, $"{run} {gap}: {thug.Position.X}");
                }

                Assert.True(thug.Position.X >= limit - 6f);
            }
        }
    }
}
