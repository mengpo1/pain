using System.Numerics;
using System.Text.Json;
using TopDown.Content;
using TopDown.Content.Json;
using TopDown.Core.Ai;
using TopDown.Core.Definitions;
using TopDown.Core.Difficulty;
using TopDown.Core.Ground;
using TopDown.Core.World;
using TopDown.Desktop;

namespace TopDown.Tests;

/// <summary>
/// ACTION-04/E3b (specification R3 of #58, § 3.11): in Extreme an ordinary enemy takes several punches before falling. The
/// number of punches (T21), what stays apart: damage, strength, knock-out (T22), the sequence (T23), the recovery (T24), the
/// exceptions (T25), the future styles (T27). T26 is a measure: Probes/Action04E3bProbes.cs. T1 is Action04IdentityTraceTests.
/// </summary>
public class Action04E3bTests
{
    private const float Dt = 1f / 120f;
    private static readonly string[] AllLevels = ["easy", "normal", "hard", "extreme"];

    // Our own load: these tests change the rules and the styles of its definitions.
    private static readonly Lazy<ContentDatabase> Loaded = new(() => Action04Support.Chain(withAction04: true));
    private static ContentDatabase Pack => Loaded.Value;

    private static CombatStyle Style(params (string Key, float Value)[] values) => new("test", values.ToDictionary(v => v.Key, v => v.Value));

    private static DifficultyLevel Balanced(float balance) =>
        new("extreme", new Dictionary<string, float>(Pack.Difficulty!.Level("extreme")!.Enemies) { [DifficultyKeys.Balance] = balance }, contestKnockedOut: true);

    private static GameWorld Create(LevelDefinition scene, DifficultyLevel? level, int seed = 1, Func<Actor, CombatStyle?>? styles = null, ModifierDefinition? modifier = null)
    {
        Pack.Definitions.StyleOf = styles;
        try
        {
            return DifficultySelection.CreateWorld(scene, Pack.Definitions, seed, modifier, level);
        }
        finally
        {
            Pack.Definitions.StyleOf = null;
        }
    }

    private static DifficultyLevel? Level(string? name) => name is null ? null : Pack.Difficulty!.Level(name);

    private static LevelDefinition Room(params (string Definition, Vector2 Offset, string Weapon)[] others)
    {
        LevelDefinition room = BodyWidthTests.Copy(Pack.Levels["a03e1_lateral"]);
        room.Weapons.Clear();
        room.Actors.Clear();
        room.Player.Position = new Vector2(8f, 5f);
        room.Player.WeaponId = "none";
        foreach ((string definition, Vector2 offset, string weapon) in others)
            room.Actors.Add(new LevelActor { Id = $"a{room.Actors.Count}", Definition = definition, Behavior = AiBehavior.Dormant, WeaponId = weapon, FacingDegrees = 180f, Position = room.Player.Position + offset });
        return room;
    }

    /// <summary>21 units: where a thug stops to fight (0.8 of its reach). Each punch taken moves it back by about 1.5 unit.</summary>
    private static readonly Vector2 Front = new(0.65f, 0f);

    private static GameWorld Duel(string? level, string enemy = "thug", string weapon = "none", Func<Actor, CombatStyle?>? styles = null) =>
        Create(Room((enemy, Front, weapon)), Level(level), styles: styles);

    private static readonly WeaponDefinition Fists = Pack.Definitions.Weapon("unarmed");

    /// <summary>A punch as <see cref="CombatSystem"/> resolves it, without the swing.</summary>
    private static void Punch(GameWorld world, Actor target, Actor? by) =>
        world.Combat.ApplyHit(target, new Hit(Fists.Damage, Fists.DamageType, Fists.Knockdown, Fists.KnockdownDuration, Vector2.UnitX, 0f, by, HitMethod.Melee, Fists, Fists.StunDuration));

    private static void Wait(GameWorld world, float seconds)
    {
        for (int i = 0; i < (int)MathF.Round(seconds / Dt); i++) world.Step(Dt, default);
    }

    private static int PunchesToFloor(GameWorld world, Actor target, Actor by)
    {
        for (int n = 1; n <= 30; n++)
        {
            Punch(world, target, by);
            if (target.State == ActorState.KnockedDown) return n;
            Assert.True(target.IsStaggered);
        }

        return -1;
    }

    // ---------------- The pack ----------------

    [Fact]
    public void The_coefficient_is_in_Extreme_alone_and_only_the_player_has_a_balance_of_its_own()
    {
        foreach (string level in AllLevels)
            Assert.Equal(level == "extreme" ? 4f : 1f, Pack.Difficulty!.Level(level)!.Coefficient(DifficultyKeys.Balance));
        Assert.DoesNotContain(DifficultyKeys.Balance, new[] { "easy", "normal", "hard" }.SelectMany(l => Pack.Difficulty!.Level(l)!.Enemies.Keys));
        PunchSettings punches = Pack.Definitions.Punches!;
        Assert.Equal((0.3f, 1.5f), (punches.Stagger, punches.Recovery));
        foreach (ActorDefinition actor in Pack.Definitions.Actors.Values)
            Assert.Equal(StrikeValues.Standard with { Balance = actor.Id == "player" ? 2f : 1f }, punches.ValuesOf(actor.Id));

        // Opt-in: neither the shipped profiles nor the chain without the pack have the file.
        Assert.Null(Action04Support.Shipped().Definitions.Punches);
        Assert.Null(Action04Support.Chain(withAction04: false).Definitions.Punches);
    }

    [Theory]
    [InlineData("easy")]
    [InlineData("hard")]
    [InlineData("normal")]
    public void The_model_refuses_the_resistance_outside_Extreme(string level)
    {
        Assert.Throws<ArgumentException>(() => new DifficultyLevel(level, new Dictionary<string, float> { [DifficultyKeys.Balance] = 2f }));
        Assert.True(new DifficultyLevel(level, new Dictionary<string, float> { [DifficultyKeys.Balance] = 1f }).IsNeutral);
    }

    [Fact]
    public void The_log_says_who_resists_and_how_much()
    {
        IReadOnlyList<string> lines = DifficultySelection.Describe(Create(Room(("thug", Front, "none"), ("dog", new(-4f, 0f), "none"), ("brute", new(-6f, 3f), "none")), Level("extreme")));
        Assert.Contains("combat.balance 1 -> 4", lines.Single(l => l.StartsWith("thug", StringComparison.Ordinal)));
        Assert.Contains("combat.balance 1 -> 2", lines.Single(l => l.StartsWith("dog", StringComparison.Ordinal)));
        Assert.DoesNotContain("combat.balance", lines.Single(l => l.StartsWith("brute", StringComparison.Ordinal)));
    }

    // ---------------- T21: the number of punches ----------------

    [Theory]
    [InlineData(2f, 1f, 2)]
    [InlineData(3f, 1f, 3)]
    [InlineData(4f, 1f, 4)]
    [InlineData(2f, 1.5f, 2)]
    [InlineData(3f, 1.5f, 2)]
    [InlineData(4f, 1.5f, 3)]
    [InlineData(2f, 2f, 1)]
    [InlineData(3f, 2f, 2)]
    [InlineData(4f, 2f, 2)]
    [InlineData(3f, 0.1f, 30)] // float noise: thirty times 0.1 is not exactly 3
    public void A_punch_takes_its_impact_from_the_balance_and_the_target_falls_when_it_is_used_up(float balance, float impact, int punches)
    {
        GameWorld world = Create(Room(("thug", Front, "none")), Balanced(balance), styles: a => a.IsPlayer && impact != 1f ? Style((CombatStyle.Impact, impact)) : null);
        Assert.Equal(punches, PunchesToFloor(world, world.Actors[1], world.Player));
    }

    [Theory]
    [InlineData("thug")]
    [InlineData("guard")]
    [InlineData("a03e1_rival")]
    [InlineData("a03e2_rival")]
    public void Four_punches_in_Extreme_two_in_Hard_one_below(string enemy)
    {
        foreach (string? level in new[] { null, "easy", "normal", "hard", "extreme" })
        {
            GameWorld world = Duel(level, enemy);
            Assert.Equal(level switch { "extreme" => 4, "hard" => 2, _ => 1 }, PunchesToFloor(world, world.Actors[1], world.Player));
        }
    }

    // ---------------- T22: apart from the damage, the strength and the knock-out ----------------

    [Fact]
    public void A_punch_taken_costs_no_health_no_weapon_no_points_and_makes_no_fall()
    {
        GameWorld world = Duel("extreme", "guard", "pistol");
        Actor guard = world.Actors[1];
        for (int n = 1; n <= 3; n++)
        {
            Punch(world, guard, world.Player);
            Assert.Equal((float)n, guard.BalanceLost);
            Assert.Equal(ActorState.Stunned, guard.State);
        }

        Assert.Equal(guard.Definition.Health, guard.Health);
        Assert.NotNull(guard.Weapon);
        Assert.Empty(world.Events.OfType<ActorKnockedDown>());
        Assert.Empty(world.Events.OfType<ActorFloored>());
        Assert.Empty(world.Events.OfType<PointsScored>());
        Assert.Equal(3, world.Events.OfType<ActorHit>().Count());

        Punch(world, guard, world.Player);
        Assert.Equal(guard.Definition.Health, guard.Health);
        Assert.Null(guard.Weapon);
        Assert.Single(world.Events.OfType<ActorKnockedDown>());
        Assert.Single(world.Events.OfType<PointsScored>());
    }

    [Theory]
    [InlineData(1f)]
    [InlineData(1.6f)] // over the threshold of 1.5: a punch knocks out
    public void The_fall_itself_knocks_out_as_in_Normal_and_the_strength_does_not_change_the_number_of_punches(float strength)
    {
        (int Punches, bool Conscious, float Left, float Effort) Fall(string? level)
        {
            GameWorld world = Duel(level, styles: a => a.IsPlayer && strength != 1f ? Style((CombatStyle.Strength, strength)) : null);
            int punches = PunchesToFloor(world, world.Actors[1], world.Player);
            GroundState state = world.Ground!.StateOf(world.Actors[1]);
            return (punches, state.Conscious, state.KnockedOutLeft, state.EffortNeeded);
        }

        (int Punches, bool Conscious, float Left, float Effort) normal = Fall("normal"), extreme = Fall("extreme");
        Assert.Equal((1, 4), (normal.Punches, extreme.Punches));
        Assert.Equal(strength < 1.5f, normal.Conscious);
        Assert.Equal(normal with { Punches = 4 }, extreme);
    }

    [Fact]
    public void A_harder_puncher_neither_hurts_nor_knocks_out_nor_struggles_more()
    {
        CombatStyle boxer = Style((CombatStyle.Impact, 2f));
        GameWorld plain = Duel("extreme"), world = Duel("extreme", styles: a => a.IsPlayer ? boxer : null);
        Assert.Equal(plain.Ground!.ValuesOf(plain.Player), world.Ground!.ValuesOf(world.Player));
        Assert.Equal(2, PunchesToFloor(world, world.Actors[1], world.Player));
        Assert.Equal(world.Actors[1].Definition.Health, world.Actors[1].Health);
        Assert.True(world.Ground.StateOf(world.Actors[1]).Conscious);
    }

    [Fact]
    public void A_punch_that_hurts_still_does_its_damage_and_can_kill()
    {
        GameWorld world = Duel("extreme");
        Actor thug = world.Actors[1];
        void Hurt() => world.Combat.ApplyHit(thug, new Hit(60f, "unarmed", true, 2f, Vector2.UnitX, 0f, world.Player, HitMethod.Melee));
        Hurt();
        Assert.Equal(40f, thug.Health);
        Assert.True(thug.IsStaggered);
        Hurt();
        Assert.False(thug.IsAlive);
    }

    // ---------------- T23: the sequence, with real swings ----------------

    /// <summary>The player keeps punching at a rate; the time of the fall, the punches that landed, and whether the player ever fell.</summary>
    private static (float Seconds, int Punches, bool PlayerFell) Fight(GameWorld world, Actor enemy, float rate, float limit = 6f)
    {
        float budget = 1f;
        int punches = 0;
        bool fell = false;
        while (enemy.State != ActorState.KnockedDown && world.Time < limit)
        {
            bool press = budget >= 1f - 1e-4f;
            if (press) budget -= 1f;
            budget += rate * Dt;
            world.ClearEvents();
            Vector2 to = enemy.Position - world.Player.Position; // a step in when the shove leaves it out of reach
            world.Step(Dt, new PlayerCommands { AttackPressed = press, AimTarget = enemy.Position, Move = punches > 0 && to.Length() > 21f ? Vector2.Normalize(to) : Vector2.Zero });
            punches += world.Events.OfType<ActorHit>().Count(h => h.Target == enemy);
            fell |= world.Player.IsDown || !world.Player.IsAlive;
        }

        return (world.Time, punches, fell);
    }

    [Theory]
    [InlineData(4.5f)]
    [InlineData(2.5f)]
    public void A_steady_sequence_holds_the_enemy_until_it_falls(float rate)
    {
        GameWorld world = Duel("extreme");
        (float seconds, int punches, bool fell) = Fight(world, world.Actors[1], rate);
        Assert.Equal(4, punches);
        Assert.False(fell);
        Assert.InRange(seconds, 3f / rate, 3f / rate + 0.12f);
    }

    [Fact]
    public void A_pause_lets_the_enemy_strike_back()
    {
        GameWorld world = Duel("extreme");
        Punch(world, world.Actors[1], world.Player);
        float down = 0f;
        while (!world.Player.IsDown && world.Time < 3f) { world.Step(Dt, default); down = world.Time; }
        // Its stagger, half its reaction, its swing: the player staggers; then the respite and a swing: it falls (R3).
        Assert.Equal(0.45f + 0.125f + 0.04f + 0.6f + 0.04f, down, 0.02f);
        Assert.Equal(2, world.Events.OfType<ActorHit>().Count(h => h.Target == world.Player));
    }

    [Fact]
    public void Against_a_wall_the_sequence_ends_with_the_fall_too()
    {
        LevelDefinition room = Room(("thug", Front, "none"));
        room.Actors[0].Position = new Vector2(room.Map[0].Length - 2f + 0.15f, 5f); // positions are tile centres: its back touches the wall
        room.Player.Position = room.Actors[0].Position - Front;
        GameWorld world = Create(room, Level("extreme"));
        (_, int punches, bool fell) = Fight(world, world.Actors[1], 4.5f);
        Assert.Equal((4, false), (punches, fell));
    }

    [Fact]
    public void Two_attackers_spend_the_same_balance()
    {
        GameWorld world = Create(Room(("thug", Front, "none"), ("a03e1_rival", new Vector2(1.5f, 0f), "none")), Level("extreme"));
        Actor thug = world.Actors[1], rival = world.Actors[2];
        Punch(world, thug, world.Player);
        Punch(world, thug, rival);
        Punch(world, thug, world.Player);
        Assert.True(thug.IsStaggered);
        Punch(world, thug, rival);
        Assert.Equal(ActorState.KnockedDown, thug.State);
    }

    [Fact]
    public void The_stagger_lasts_its_time_stops_the_swing_and_keeps_the_weapon()
    {
        GameWorld world = Duel("extreme", "thug", "bat");
        Actor thug = world.Actors[1];
        Punch(world, thug, world.Player);
        int steps = 0;
        while (thug.State == ActorState.Stunned) { world.Step(Dt, default); steps++; Assert.True(steps < 100); }
        Assert.InRange(steps, 54, 55); // 0.45 s
        Assert.False(thug.IsStaggered);
        while (thug.State != ActorState.Attacking) { world.Step(Dt, default); Assert.True(++steps < 200); }
        Punch(world, thug, world.Player);
        Assert.True(thug.IsStaggered);
        Assert.Null(thug.CurrentAttack);
        Assert.NotNull(thug.Weapon);
        Assert.True(world.Player.CanAct);
        Assert.Equal(0f, thug.MoveIntent.Length());
    }

    [Fact]
    public void A_punch_interrupts_an_execution_even_without_a_fall()
    {
        GameWorld world = Create(Room(("thug", new Vector2(0.7f, -0.3f), "none"), ("a03e1_rival", new Vector2(4f, 0f), "none")), Level("extreme"));
        Actor thug = world.Actors[1], rival = world.Actors[2];
        world.Combat.ApplyHit(world.Player, new Hit(0f, "door", true, 3f, Vector2.UnitX, 0f, null, HitMethod.Door));
        world.Player.Velocity = Vector2.Zero;
        thug.Brain!.AlertTo(world.Player);
        while (thug.State != ActorState.Executing) { world.Step(Dt, default); Assert.True(world.Time < 3f); }
        Punch(world, thug, rival);
        Assert.True(thug.IsStaggered);
        Assert.Null(thug.ExecutionTarget);
        Assert.Null(world.Player.Executioner);
        Assert.Equal(ActorState.KnockedDown, world.Player.State);
    }

    [Theory]
    [InlineData("normal")]
    [InlineData("extreme")]
    public void In_a_pair_whoever_is_punched_lets_go_and_the_other_takes_over(string level)
    {
        LevelDefinition scene = BodyWidthTests.Copy(Pack.Levels["a03e1_double"]);
        scene.Actors.Add(new LevelActor { Id = "rival", Definition = "a03e1_rival", Behavior = AiBehavior.Dormant, WeaponId = "none", Position = scene.Player.Position + new Vector2(6f, 0f) });
        GameWorld world = Create(scene, Level(level));
        for (int i = 0; world.Ground!.StruggleOf(world.Player)?.Assistant is null; i++)
        {
            Assert.True(i < 1440, "no pair");
            world.Step(Dt, new PlayerCommands { StrugglePressed = i % 60 == 0 });
        }

        Struggle pair = world.Ground.StruggleOf(world.Player)!;
        Actor leader = pair.Attacker, second = pair.Assistant!;
        float gauge = pair.Gauge;
        Punch(world, leader, world.Actors[^1]);
        world.Step(Dt, default);
        Assert.Equal(level == "extreme" ? ActorState.Stunned : ActorState.KnockedDown, leader.State);
        Assert.Null(leader.ExecutionTarget);
        Assert.Same(second, world.Player.Executioner);
        Assert.Null(second.ExecutionPartner);
        Assert.Equal(gauge, world.Ground.StruggleOf(world.Player)!.Gauge, 3);
    }

    // ---------------- T24: the recovery ----------------

    [Theory]
    [InlineData(1.45f, 4)]
    [InlineData(1.5f, 4)]
    [InlineData(1.55f, 5)]
    public void The_balance_is_whole_again_after_more_than_a_second_and_a_half_without_a_punch(float pause, int punches)
    {
        GameWorld world = Create(Room(("thug", Front, "none")), Level("extreme"));
        Actor thug = world.Actors[1];
        world.Player.Position = new Vector2(64f, 64f); // out of its reach: it does not strike back during the pause
        Punch(world, thug, null);
        Wait(world, pause);
        Assert.Equal(punches, 1 + PunchesToFloor(world, thug, world.Player));
    }

    [Fact]
    public void Each_punch_starts_the_wait_again()
    {
        GameWorld world = Duel("extreme");
        Actor thug = world.Actors[1];
        world.Player.Position = new Vector2(64f, 64f);
        for (int n = 1; n <= 3; n++) { Punch(world, thug, null); Assert.True(thug.IsStaggered); Wait(world, 1.2f); }
        Punch(world, thug, null);
        Assert.Equal(ActorState.KnockedDown, thug.State);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Whoever_gets_up_has_its_whole_balance_whatever_floored_it(bool door)
    {
        GameWorld world = Duel("extreme");
        Actor thug = world.Actors[1];
        world.Player.Position = new Vector2(64f, 64f);
        for (int n = 0; n < 3; n++) Punch(world, thug, null);
        if (door) world.Combat.ApplyHit(thug, new Hit(0f, "door", true, 0.1f, Vector2.UnitX, 0f, null, HitMethod.Door));
        else Punch(world, thug, null);
        Assert.Equal(ActorState.KnockedDown, thug.State);
        thug.Rise();
        Wait(world, 0.15f);
        Assert.True(thug.CanAct);
        Assert.Equal(0f, thug.BalanceLost);
        Assert.Equal(4, PunchesToFloor(world, thug, world.Player));
    }

    // ---------------- T25: the exceptions ----------------

    [Theory]
    [InlineData(HitMethod.Door, "door")]
    [InlineData(HitMethod.Thrown, "thrown")]
    [InlineData(HitMethod.Thrown, "unarmed")]
    [InlineData(HitMethod.Melee, "blunt")]
    [InlineData(HitMethod.Melee, GroundSystem.CounterCause)]
    public void Everything_but_a_punch_floors_at_once(HitMethod method, string type)
    {
        GameWorld world = Duel("extreme");
        world.Combat.ApplyHit(world.Actors[1], new Hit(0f, type, true, 2f, Vector2.UnitX, 0f, world.Player, method));
        Assert.Equal(ActorState.KnockedDown, world.Actors[1].State);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void A_real_door_floors_a_staggering_enemy_as_any_other(bool punched)
    {
        GameWorld world = Create(Pack.Levels["a04_assomme"], Level("extreme"));
        Door door = world.Doors[0];
        Actor thug = world.Actors[1];
        thug.Position = door.Hinge + door.Direction * 20f + new Vector2(-door.Direction.Y, door.Direction.X) * 14f;
        if (punched) Punch(world, thug, world.Player);
        Assert.Equal(punched, thug.IsStaggered);
        door.LastPusher = world.Player;
        door.AngularVelocity = door.SideOf(thug.Position) * 10f;
        for (int i = 0; i < 24 && !thug.IsDown; i++) world.Step(Dt, default);
        Assert.Equal(ActorState.KnockedDown, thug.State);
        Assert.Single(world.Events.OfType<DoorHit>());
        Assert.False(world.Ground!.StateOf(thug).Conscious); // knocked out, like behind any door
    }

    [Fact]
    public void Nobody_finishes_off_a_staggering_enemy_on_its_feet_even_where_the_dazed_can_be()
    {
        ExecutionRules rules = Pack.Definitions.Rules.Execution;
        rules.AllowOnStunned = true;
        try
        {
            GameWorld world = Duel("extreme");
            Punch(world, world.Actors[1], world.Player);
            Assert.Null(world.Combat.FindExecutionTarget(world.Player));
            world.Actors[1].Stun(0.5f);
            Assert.Same(world.Actors[1], world.Combat.FindExecutionTarget(world.Player));
        }
        finally
        {
            rules.AllowOnStunned = false;
        }
    }

    [Fact]
    public void Dazed_by_something_else_a_punch_floors_as_always()
    {
        GameWorld world = Duel("extreme");
        Actor thug = world.Actors[1];
        thug.Stun(0.5f);
        Punch(world, thug, world.Player);
        Assert.Equal(ActorState.KnockedDown, thug.State);

        // The other daze comes during the stagger of a punch: it opens the enemy like any other time.
        world = Duel("extreme");
        thug = world.Actors[1];
        Punch(world, thug, world.Player);
        thug.Stun(0.5f);
        Assert.False(thug.IsStaggered);
        Punch(world, thug, world.Player);
        Assert.Equal(ActorState.KnockedDown, thug.State);
    }

    [Fact]
    public void The_stagger_of_a_punch_does_not_open_the_enemy_to_a_light_hit()
    {
        var light = new Hit(1f, "sharp", false, 0f, Vector2.UnitX, 0f, null, HitMethod.Firearm);
        GameWorld world = Duel("extreme");
        Actor thug = world.Actors[1];
        Punch(world, thug, world.Player);
        world.Combat.ApplyHit(thug, light);
        Assert.Equal(ActorState.Stunned, thug.State);
        world.Combat.ApplyHit(thug, light); // dazed by the first one now
        Assert.Equal(ActorState.KnockedDown, thug.State);
    }

    [Fact]
    public void On_the_floor_or_getting_up_a_punch_floors_again()
    {
        GameWorld world = Duel("extreme");
        Actor thug = world.Actors[1];
        world.Combat.ApplyHit(thug, new Hit(0f, "thrown", true, 2f, Vector2.UnitX, 0f, null, HitMethod.Thrown));
        Punch(world, thug, world.Player);
        Assert.Equal(ActorState.KnockedDown, thug.State);
        thug.Rise();
        Assert.Equal(ActorState.GettingUp, thug.State);
        Punch(world, thug, world.Player);
        Assert.Equal(ActorState.KnockedDown, thug.State);
    }

    [Theory]
    [InlineData("normal")]
    [InlineData("extreme")]
    public void The_player_falls_at_the_second_punch_and_the_brute_never(string level)
    {
        GameWorld world = Create(Room(("thug", Front, "none"), ("brute", new Vector2(-4f, 0f), "none")), Level(level));
        Actor brute = world.Actors[2];
        Assert.Equal(StrikeValues.Standard with { Balance = 2f }, world.Player.Strike);
        Assert.Equal(StrikeValues.Standard, brute.Strike);
        Assert.Equal(2, PunchesToFloor(world, world.Player, world.Actors[1]));
        for (int n = 0; n < 10; n++) Punch(world, brute, world.Player);
        Assert.Equal(ActorState.Stunned, brute.State);
        Assert.False(brute.IsStaggered);
        Assert.Equal(brute.Definition.KnockdownResistStun, brute.StateTimer);
        Assert.Equal(0f, brute.BalanceLost);
    }

    [Fact]
    public void A_modifier_changes_nothing_to_the_number_of_punches()
    {
        foreach (ModifierDefinition modifier in Pack.Definitions.Modifiers.Values)
        {
            GameWorld world = Create(Room(("thug", Front, "none")), Level("extreme"), modifier: modifier);
            Assert.Equal(4, PunchesToFloor(world, world.Actors[1], world.Player));
        }
    }

    // ---------------- T27: the layer of the styles ----------------

    [Fact]
    public void The_punch_values_go_individual_then_style_then_difficulty_and_the_player_never_gets_the_last()
    {
        CombatStyle style = Style((CombatStyle.Impact, 2f), (CombatStyle.Balance, 1.5f), (CombatStyle.Stagger, 2f));
        GameWorld world = Duel("extreme", styles: _ => style);
        Assert.Equal(new StrikeValues(2f, 3f, 2f), world.Player.Strike);
        Assert.Equal(new StrikeValues(2f, 6f, 2f), world.Actors[1].Strike);
        Assert.Equal(world.Ground!.Settings.ValuesOf("player"), world.Ground.ValuesOf(world.Player));
        Punch(world, world.Actors[1], world.Player);
        Assert.Equal(0.9f, world.Actors[1].StateTimer, 4);

        // A style multiplies the balance of the player too: a future class, in Normal too.
        world = Duel("normal", styles: a => a.IsPlayer ? Style((CombatStyle.Balance, 2f)) : null);
        Assert.Equal(4, PunchesToFloor(world, world.Player, world.Actors[1]));
        Assert.Equal(1, PunchesToFloor(world, world.Actors[1], world.Player));
    }

    [Fact]
    public void A_weaker_puncher_still_floors_at_once_where_nobody_resists()
    {
        GameWorld world = Duel("normal", styles: _ => Style((CombatStyle.Impact, 0.5f)));
        Assert.Equal(1, PunchesToFloor(world, world.Actors[1], world.Player));
    }

    // ---------------- The scenes ----------------

    [Theory]
    [InlineData("a04_poing", "thug")]
    [InlineData("a04_poings_deux", "thug", "thug")]
    [InlineData("a04_poings_temoins", "guard", "dog", "brute")]
    public void The_scenes_are_bare_handed_on_both_sides(string scene, params string[] enemies)
    {
        GameWorld world = Create(Pack.Levels[scene], Level("extreme"));
        Assert.Null(world.Player.Weapon);
        Assert.Empty(world.Weapons);
        Assert.Equal(enemies, world.Actors.Skip(1).Select(a => a.Definition.Id));
        Assert.All(world.Actors, a => Assert.Null(a.Weapon));
    }

    [Fact]
    public void In_the_witness_scene_a_punch_wakes_only_the_one_it_hits()
    {
        for (int hit = 1; hit <= 3; hit++)
        {
            GameWorld world = Create(Pack.Levels["a04_poings_temoins"], Level("extreme"));
            Punch(world, world.Actors[hit], world.Player);
            for (int i = 1; i <= 3; i++) Assert.Equal(i == hit, world.Actors[i].Brain!.State != AiState.Dormant);
        }
    }

    [Theory]
    [InlineData("normal", 1)]
    [InlineData("hard", 2)]
    [InlineData("extreme", 4)]
    public void In_the_first_scene_the_thug_comes_and_falls_at_the_expected_punch(string level, int punches)
    {
        GameWorld world = Create(Pack.Levels["a04_poing"], Level(level));
        Actor thug = world.Actors[1];
        while (Vector2.Distance(thug.Position, world.Player.Position) > 36f)
        {
            world.Step(Dt, new PlayerCommands { AimTarget = thug.Position });
            Assert.True(world.Time < 5f, "it never came");
        }

        (_, int landed, bool fell) = Fight(world, thug, 4.5f, world.Time + 4f);
        Assert.Equal((punches, false), (landed, fell));
    }
}
