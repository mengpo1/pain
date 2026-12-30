using System.Globalization;
using System.Numerics;
using System.Text;
using TopDown.Content;
using TopDown.Core.Ai;
using TopDown.Core.Definitions;
using TopDown.Core.Ground;
using TopDown.Core.World;
using TopDown.Desktop;

namespace TopDown.Tests;

/// <summary>
/// ACTION-04/E3b R4 (docs/review/action-04-e3b, § 14): in Easy and Normal, one press executes a human on the floor, conscious or
/// knocked out, unless the player lets go or is interrupted. T1 to T9 of the mandate; T10 is played in the measures of R3.
/// "Without" is R3: the same pack, the rule taken out in memory.
/// </summary>
public class Action04E3bSinglePressTests
{
    private const float Dt = 1f / 120f;
    private static readonly string[] AllLevels = ["easy", "normal", "hard", "extreme"];

    private static readonly Lazy<ContentDatabase> With = new(() => Action04Support.Chain(withAction04: true));
    private static readonly Lazy<ContentDatabase> Without = new(() => AsR3(Action04Support.Chain(withAction04: true)));

    private static ContentDatabase AsR3(ContentDatabase pack)
    {
        pack.Definitions.Ground!.Struggle.SinglePress.Clear();
        return pack;
    }

    private static readonly Vector2 Front = new(0.65f, 0f);
    private static readonly (string, Vector2, string) Asleep = ("guard", new Vector2(9f, 4f), "none"); // so that the level does not end

    /// <summary>A bare room, the player at (8, 5) with a weapon, the others where asked, asleep.</summary>
    private static LevelDefinition Room(string weapon, params (string Definition, Vector2 Offset, string Weapon)[] others)
    {
        LevelDefinition room = BodyWidthTests.Copy(With.Value.Levels["a04_poing"]);
        room.Actors.Clear();
        room.Weapons.Clear();
        room.Player.Position = new Vector2(8f, 5f);
        room.Player.WeaponId = weapon;
        foreach ((string definition, Vector2 offset, string held) in others)
            room.Actors.Add(new LevelActor { Id = $"a{room.Actors.Count}", Definition = definition, Behavior = AiBehavior.Dormant, WeaponId = held, FacingDegrees = 180f, Position = room.Player.Position + offset });
        return room;
    }

    private static GameWorld Create(LevelDefinition room, string? level, bool rule = true, int seed = 1)
    {
        ContentDatabase pack = rule ? With.Value : Without.Value;
        return DifficultySelection.CreateWorld(room, pack.Definitions, seed, null, level is null ? null : pack.Difficulty!.Level(level));
    }

    private static void Floor(GameWorld world, Actor target, bool knockedOut, float seconds = 3f)
    {
        world.Combat.ApplyHit(target, knockedOut
            ? new Hit(0f, "door", true, seconds, Vector2.UnitX, 0f, null, HitMethod.Door)
            : new Hit(0f, "thrown", true, 2f, Vector2.UnitX, 0f, null, HitMethod.Thrown));
        Assert.Equal(!knockedOut, world.Ground!.StateOf(target).Conscious);
    }

    /// <summary>A thug on the floor in front of the player; nothing asked yet.</summary>
    private static (GameWorld World, Actor Thug) Floored(string? level, bool knockedOut, string weapon = "none", string? position = null, bool rule = true,
        params (string, Vector2, string)[] others)
    {
        GameWorld world = Create(Room(weapon, [("thug", Front, "none"), .. others, Asleep]), level, rule);
        world.Ground!.PreferOverride = position;
        Floor(world, world.Actors[1], knockedOut);
        return (world, world.Actors[1]);
    }

    private static PlayerCommands Aim(GameWorld world) => new() { AimTarget = world.Player.Position + Vector2.UnitX * 40f };
    private static PlayerCommands Space(GameWorld world) => Aim(world) with { InteractPressed = true, StrugglePressed = true };
    private static PlayerCommands LetGo(GameWorld world) => Aim(world) with { PickupOrThrowPressed = true };

    private static void Press(GameWorld world, Actor expected)
    {
        world.Step(Dt, Space(world));
        Assert.Equal((ActorState.Executing, ActorState.BeingExecuted), (world.Player.State, expected.State));
        Assert.Same(expected, world.Player.ExecutionTarget);
    }

    private static void Wait(GameWorld world, float seconds, Func<GameWorld, PlayerCommands>? commands = null)
    {
        for (int i = 0; i < (int)MathF.Round(seconds / Dt); i++) world.Step(Dt, (commands ?? Aim)(world));
    }

    private static void StepWhile(GameWorld world, Func<bool> condition, Func<GameWorld, PlayerCommands> commands)
    {
        for (int i = 0; condition(); i++) { Assert.True(i < 600, "never happened"); world.Step(Dt, commands(world)); }
    }

    private static List<T> All<T>(GameWorld world) where T : GameEvent => world.Events.OfType<T>().ToList();

    private static void NoStruggle(GameWorld world)
    {
        Assert.Empty(All<StruggleStarted>(world));
        Assert.Empty(All<StruggleExchange>(world));
        Assert.Empty(All<Reversed>(world));
        Assert.Empty(All<CounterAttack>(world));
    }

    public static TheoryData<string?, bool, string, string?> Cases()
    {
        var data = new TheoryData<string?, bool, string, string?>();
        foreach (string? level in new[] { null, "easy", "normal" })
        foreach (bool knockedOut in new[] { false, true })
        {
            data.Add(level, knockedOut, "none", GroundSettings.Mounted);
            data.Add(level, knockedOut, "none", GroundSettings.Lateral);
            foreach (string weapon in new[] { "knife", "pipe", "bat", "machete" }) data.Add(level, knockedOut, weapon, null);
        }

        return data;
    }

    // ---------------- T1: nothing without a press ----------------

    [Fact]
    public void T1_without_a_press_nobody_is_executed_and_the_enemy_gets_up_as_before()
    {
        foreach (string level in AllLevels)
        foreach (bool knockedOut in new[] { false, true })
        {
            (float Rose, int Executions) Play(bool rule)
            {
                (GameWorld world, Actor thug) = Floored(level, knockedOut, rule: rule);
                for (int i = 0; i < 120 * 15 && !All<ActorRose>(world).Any(r => r.Actor == thug); i++) world.Step(Dt, Aim(world));
                Assert.True(thug.IsAlive && All<ActorRose>(world).Any(r => r.Actor == thug));
                return (world.Time, All<ExecutionStarted>(world).Count);
            }

            Assert.Equal(0, Play(true).Executions);
            Assert.Equal(Play(false), Play(true));
        }
    }

    // ---------------- T2, T3: one press, the usual animation and times ----------------

    /// <summary>Time since the press, kind and index of every blow, end of the recovery, and the path of the player and the body.</summary>
    private static (string Blows, string Path) Finish(string? level, bool knockedOut, string weapon, string? position, bool rule, bool pressEveryStep)
    {
        (GameWorld world, Actor thug) = Floored(level, knockedOut, weapon, position, rule);
        Press(world, thug);
        var blows = new StringBuilder();
        var path = new StringBuilder();
        int steps = 0;
        while (world.Player.State == ActorState.Executing)
        {
            world.ClearEvents();
            // The witness R3 needs a press for each blow of the fists; its weapons none.
            world.Step(Dt, Aim(world) with { AttackPressed = pressEveryStep });
            Assert.True(++steps < 600);
            NoStruggle(world);
            foreach (GameEvent e in world.Events)
            {
                if (e is ExecutionStrike s) blows.Append(CultureInfo.InvariantCulture, $"{steps}:{s.Animation}:{s.Index}:{s.Final};");
                if (e is ActorKilled k) blows.Append(CultureInfo.InvariantCulture, $"{steps}:dead:{k.Killer?.IsPlayer}:{k.Method};");
            }

            path.Append(CultureInfo.InvariantCulture, $"{world.Player.Position} {world.Player.Facing} {thug.Position} {thug.Health};");
        }

        blows.Append(CultureInfo.InvariantCulture, $"{steps}:free");
        return (blows.ToString(), path.ToString());
    }

    [Theory]
    [MemberData(nameof(Cases))]
    public void T2_T3_one_press_kills_once_at_the_times_of_an_execution_without_a_struggle(string? level, bool knockedOut, string weapon, string? position)
    {
        var alone = Finish(level, knockedOut, weapon, position, rule: true, pressEveryStep: false);
        var witness = Finish("normal", knockedOut: true, weapon, position, rule: false, pressEveryStep: true);
        Assert.Equal(witness, alone);
        Assert.Equal(1, alone.Blows.Split(":dead:True:Execution").Length - 1);

        // Never dead from the place taken: the first blow lands after the wind-up, the last one kills.
        ExecutionDefinition execution = With.Value.Definitions.Weapon(weapon == "none" ? "unarmed" : weapon).Execution;
        int first = int.Parse(alone.Blows.Split(':')[0], CultureInfo.InvariantCulture);
        Assert.InRange(first * Dt, execution.WindUp - Dt, execution.WindUp + 2f * Dt);
        Assert.Equal(execution.Strikes, alone.Blows.Split(":False;").Length - 1 + (alone.Blows.Split(":True;").Length - 1));
        Assert.Equal(1, alone.Blows.Split(":True;").Length - 1);
        // Extra presses change nothing.
        Assert.Equal(alone, Finish(level, knockedOut, weapon, position, rule: true, pressEveryStep: true));
    }

    [Fact]
    public void T2_a_victim_that_wakes_up_in_the_middle_still_does_not_struggle()
    {
        foreach (string level in new[] { "easy", "normal" })
        {
            GameWorld world = Create(Room("none", ("thug", Front, "none"), Asleep), level);
            Actor thug = world.Actors[1];
            Floor(world, thug, knockedOut: true, seconds: 0.3f);
            Press(world, thug);
            Wait(world, 0.45f);
            Assert.True(world.Ground!.StateOf(thug).Conscious && thug.IsAlive);
            Wait(world, 0.2f);
            Assert.Single(All<ActorKilled>(world));
            NoStruggle(world);
        }
    }

    // ---------------- T4: letting go ----------------

    [Theory]
    [InlineData("easy", false, "none", 0.1f)] // getting into position
    [InlineData("easy", true, "none", 0.1f)]
    [InlineData("normal", false, "none", 0.1f)]
    [InlineData("normal", true, "none", 0.1f)]
    [InlineData("easy", false, "none", 0.3f)] // between two blows
    [InlineData("easy", true, "none", 0.3f)]
    [InlineData("normal", false, "none", 0.5f)]
    [InlineData("normal", true, "none", 0.5f)]
    [InlineData("normal", false, "pipe", 0.05f)]
    [InlineData("normal", false, "pipe", 0.18f)]
    [InlineData("normal", true, "pipe", 0.18f)]
    public void T4_the_pick_up_key_lets_go_and_does_nothing_else(string level, bool knockedOut, string weapon, float after)
    {
        LevelDefinition room = Room(weapon, ("thug", Front, "none"), Asleep);
        room.Weapons.Add(new LevelWeapon { Definition = "knife", Position = new Vector2(8.3f, 5f) }); // within reach all along
        GameWorld world = Create(room, level);
        Actor thug = world.Actors[1];
        Floor(world, thug, knockedOut);
        Press(world, thug);
        Wait(world, after);
        int blows = All<ExecutionStrike>(world).Count;
        float left = world.Ground!.StateOf(thug).KnockedOutLeft;
        world.Step(Dt, LetGo(world));
        Assert.True(world.Player.CanAct);
        Assert.Null(world.Player.ExecutionTarget);
        Assert.Null(thug.Executioner);
        Assert.Equal(ActorState.KnockedDown, thug.State);
        Assert.Equal(!knockedOut, world.Ground.StateOf(thug).Conscious);
        if (knockedOut) Assert.InRange(world.Ground.StateOf(thug).KnockedOutLeft, left - 2.5f * Dt, left);

        // Space again at once: the wait of the struggles (0.5 s; a press is kept 0.15 s). And nothing left over from the execution.
        // A click in the first 0.2 s belongs to the effort, it does not strike.
        for (int i = 0; i < 18; i++)
        {
            world.Step(Dt, Aim(world) with { AttackPressed = true, StrugglePressed = true });
            Assert.Null(world.Player.CurrentAttack);
        }

        Wait(world, 0.18f, Space);
        Assert.True(thug.IsAlive);
        Assert.Equal(blows, All<ExecutionStrike>(world).Count);
        Assert.Single(All<ExecutionStarted>(world));
        Assert.Empty(All<WeaponPickedUp>(world));
        Assert.Empty(All<WeaponThrown>(world));
        Assert.Equal(weapon, world.Player.Weapon?.Definition.Id ?? "none");
        Assert.Equal(thug.Definition.Health, thug.Health);

        // It gets up by the usual rules, and a new press may start again.
        for (int i = 0; i < 120 * 15 && !All<ActorRose>(world).Any(r => r.Actor == thug); i++) world.Step(Dt, Aim(world));
        Assert.Contains(All<ActorRose>(world), r => r.Actor == thug);
        Assert.Empty(All<ActorKilled>(world));
    }

    [Fact]
    public void T4_after_letting_go_a_new_press_starts_a_whole_new_execution()
    {
        (GameWorld world, Actor thug) = Floored("normal", knockedOut: true);
        Press(world, thug);
        Wait(world, 0.5f);
        Assert.Equal(2, All<ExecutionStrike>(world).Count);
        world.Step(Dt, LetGo(world));
        Wait(world, 0.55f);
        world.ClearEvents();
        Press(world, thug);
        Wait(world, 0.55f);
        Assert.True(thug.IsAlive); // three blows again
        Wait(world, 0.1f);
        Assert.Equal([1, 2, 3], All<ExecutionStrike>(world).Select(s => s.Index));
        Assert.Single(All<ActorKilled>(world));
    }

    [Theory]
    [InlineData("none")]
    [InlineData("knife")]
    [InlineData("pipe")]
    public void T4_letting_go_just_too_late_neither_throws_nor_picks_up_and_the_key_works_again_afterwards(string weapon)
    {
        int recovery = 0;
        for (int late = 1; late == 1 || late < recovery; late++)
        {
            LevelDefinition room = Room(weapon, ("thug", Front, "none"), Asleep);
            room.Weapons.Add(new LevelWeapon { Definition = "bat", Position = new Vector2(8.3f, 5f) });
            GameWorld world = Create(room, "normal");
            Actor thug = world.Actors[1];
            Floor(world, thug, knockedOut: false);
            Press(world, thug);
            StepWhile(world, () => thug.IsAlive, Aim);
            for (int i = 1; world.Player.State == ActorState.Executing; i++)
            {
                world.Step(Dt, i == late ? LetGo(world) : Aim(world));
                recovery = i;
            }

            Assert.InRange(recovery, 10, 20);
            Wait(world, 0.3f);
            Assert.Single(All<ActorKilled>(world));
            Assert.Empty(All<WeaponThrown>(world));
            Assert.Empty(All<WeaponPickedUp>(world));
            Assert.Equal(weapon, world.Player.Weapon?.Definition.Id ?? "none");
            world.Step(Dt, LetGo(world));
            Assert.Equal(1, All<WeaponThrown>(world).Count + All<WeaponPickedUp>(world).Count);
        }
    }

    [Fact]
    public void T4_after_the_final_blow_a_click_is_kept_for_the_next_attack_as_usual()
    {
        (GameWorld world, Actor thug) = Floored("normal", knockedOut: false);
        Press(world, thug);
        StepWhile(world, () => thug.IsAlive, Aim);
        StepWhile(world, () => world.Player.State == ActorState.Executing, w => Aim(w) with { AttackPressed = true, StrugglePressed = true });
        world.Step(Dt, Aim(world));
        Assert.NotNull(world.Player.CurrentAttack);
    }

    /// <summary>The preset "lacher-en-bougeant": a movement lets go, but not the one already held down at the press.</summary>
    [Fact]
    public void T4_with_the_move_setting_the_keys_must_be_released_first()
    {
        PlayerCommands Walk(GameWorld w) => Aim(w) with { Move = Vector2.UnitY };
        GroundSettings floor = With.Value.Definitions.Ground!;
        LetGoInput before = floor.Struggle.LetGo;
        floor.Struggle.LetGo = LetGoInput.Move;
        try
        {
            (GameWorld held, Actor first) = Floored("normal", knockedOut: false);
            held.Step(Dt, Space(held) with { Move = Vector2.UnitY });
            Wait(held, 0.7f, Walk);
            Assert.False(first.IsAlive);

            foreach (float after in new[] { 0.05f, 0.3f })
            {
                (GameWorld world, Actor thug) = Floored("normal", knockedOut: false);
                world.Step(Dt, Space(world) with { Move = Vector2.UnitY });
                Wait(world, after, Walk);
                world.Step(Dt, Aim(world));
                world.Step(Dt, LetGo(world)); // not the key of this setting
                Assert.Equal(ActorState.Executing, world.Player.State);
                world.Step(Dt, Walk(world));
                Assert.True(world.Player.CanAct);
                Wait(world, 1f, Walk);
                Assert.True(thug.IsAlive);

                // The release does not carry over to the next execution.
                (world, thug) = Floored("normal", knockedOut: true);
                Press(world, thug);
                Wait(world, 0.05f);
                world.Step(Dt, Walk(world));
                Assert.True(world.Player.CanAct);
                Wait(world, 0.55f);
                world.Step(Dt, Space(world) with { Move = Vector2.UnitY });
                Assert.Equal(ActorState.Executing, world.Player.State);
                Wait(world, 0.7f, Walk);
                Assert.False(thug.IsAlive);
            }

            floor.Struggle.LetGo = LetGoInput.None;
            (GameWorld bound, Actor last) = Floored("normal", knockedOut: false);
            Press(bound, last);
            Wait(bound, 0.7f, w => LetGo(w) with { Move = Vector2.UnitX });
            Assert.False(last.IsAlive);
        }
        finally
        {
            floor.Struggle.LetGo = before;
        }
    }

    [Fact]
    public void T4_with_the_pick_up_setting_no_movement_lets_go()
    {
        (GameWorld world, Actor thug) = Floored("normal", knockedOut: false);
        Press(world, thug);
        for (int i = 0; i < 84; i++) world.Step(Dt, Aim(world) with { Move = i % 10 < 5 ? Vector2.UnitY : Vector2.Zero, Run = true });
        Assert.False(thug.IsAlive);
    }

    // ---------------- T5: interrupted from outside ----------------

    [Theory]
    [InlineData("easy", false, 0.1f)]
    [InlineData("easy", true, 0.1f)]
    [InlineData("normal", false, 0.1f)]
    [InlineData("normal", true, 0.1f)]
    [InlineData("easy", false, 0.45f)]
    [InlineData("normal", true, 0.45f)]
    [InlineData("normal", false, 0.6083f)] // right before the step of the final blow (0.617 s)
    public void T5_a_blow_that_floors_the_player_stops_everything(string level, bool knockedOut, float after)
    {
        (GameWorld world, Actor thug) = Floored(level, knockedOut, others: ("guard", new Vector2(-0.8f, 0f), "none"));
        Press(world, thug);
        Wait(world, after);
        int blows = All<ExecutionStrike>(world).Count;
        world.Combat.ApplyHit(world.Player, new Hit(0f, "thrown", true, 2f, Vector2.UnitX, 0f, world.Actors[2], HitMethod.Thrown));
        Assert.Equal(ActorState.KnockedDown, world.Player.State);
        Assert.False(world.Player.ExecutesAlone);
        world.Step(Dt, Aim(world));
        Assert.Equal(ActorState.KnockedDown, thug.State);
        Assert.Null(thug.Executioner);

        // The thug gets up by its own rules, nobody dies late, and the player on its feet again starts nothing.
        for (int i = 0; i < 120 * 12; i++) world.Step(Dt, Aim(world) with { StrugglePressed = world.Player.IsDown && i % 20 == 0 });
        Assert.True(thug.IsAlive && world.Player.CanAct);
        Assert.Contains(All<ActorRose>(world), r => r.Actor == thug);
        Assert.Equal(blows, All<ExecutionStrike>(world).Count);
        Assert.Single(All<ExecutionStarted>(world));
        Assert.Empty(All<ActorKilled>(world));
    }

    [Fact]
    public void T5_one_punch_that_leaves_the_player_standing_frees_the_victim_too()
    {
        foreach (string level in new[] { "easy", "normal" })
        {
            GameWorld world = Create(Room("none", ("thug", Front, "none"), ("thug", new Vector2(-0.8f, 0f), "none"), Asleep), level);
            Actor thug = world.Actors[1];
            Floor(world, thug, knockedOut: true, seconds: 5f);
            Press(world, thug);
            Hit punch = new(0f, "unarmed", true, 2.2f, Vector2.UnitX, 0f, world.Actors[2], HitMethod.Melee, With.Value.Definitions.Weapon("unarmed"));
            world.Combat.ApplyHit(world.Player, punch); // R3: the first one staggers, and a stagger interrupts
            Assert.True(world.Player.IsStaggered);
            world.Step(Dt, Aim(world));
            Assert.Equal(ActorState.KnockedDown, thug.State);
            Wait(world, 1f);
            Assert.True(thug.IsAlive);
            Assert.Empty(All<ExecutionStrike>(world));
        }
    }

    [Theory]
    [InlineData("easy")]
    [InlineData("normal")]
    public void T5_a_second_thug_that_comes_and_punches_by_itself_interrupts_the_execution(string level)
    {
        int interrupted = 0;
        for (int seed = 1; seed <= 5; seed++)
        {
            GameWorld world = Create(Room("none", ("thug", Front, "none"), ("thug", new Vector2(-1.2f, 0f), "none"), Asleep), level, seed: seed);
            Actor thug = world.Actors[1], other = world.Actors[2];
            Floor(world, thug, knockedOut: true, seconds: 9f);
            other.Brain!.AlertTo(world.Player);
            Wait(world, 0.15f);
            Press(world, thug);
            StepWhile(world, () => world.Player.State == ActorState.Executing, Aim);
            if (!thug.IsAlive) continue;
            interrupted++;
            Assert.Contains(All<ActorHit>(world), h => h.Target.IsPlayer && h.Source == other);
            Wait(world, 1f);
            Assert.True(thug.IsAlive);
        }

        Assert.True(interrupted > 0);
    }

    [Fact]
    public void T5_floored_just_after_the_final_blow_one_death_remains()
    {
        (GameWorld world, Actor thug) = Floored("normal", knockedOut: false, others: ("thug", new Vector2(-0.8f, 0f), "none"));
        Press(world, thug);
        StepWhile(world, () => thug.IsAlive, Aim);
        world.Combat.ApplyHit(world.Player, new Hit(0f, "thrown", true, 2f, Vector2.UnitX, 0f, world.Actors[2], HitMethod.Thrown));
        Wait(world, 3f, w => Space(w));
        ActorKilled death = Assert.Single(All<ActorKilled>(world));
        Assert.Same(world.Player, death.Killer);
        Assert.False(world.Player.ExecutesAlone);
    }

    [Fact]
    public void T5_a_victim_killed_by_someone_else_is_counted_once_and_frees_the_player()
    {
        (GameWorld world, Actor thug) = Floored("normal", knockedOut: false, others: ("a03e1_rival", new Vector2(-3f, 0f), "none"));
        Press(world, thug);
        Wait(world, 0.3f);
        world.Combat.ApplyHit(thug, new Hit(1000f, "bullet", false, 0f, Vector2.UnitX, 0f, world.Actors[2], HitMethod.Firearm));
        Wait(world, 1f);
        Assert.Same(world.Actors[2], Assert.Single(All<ActorKilled>(world)).Killer);
        Assert.True(world.Player.CanAct);
    }

    // ---------------- T6: holding, repeating, two targets, no target ----------------

    [Fact]
    public void T6_the_target_is_locked_and_mashing_up_to_0_2_s_after_the_final_blow_does_not_chain_a_second_one()
    {
        foreach (string level in new[] { "easy", "normal" })
        foreach (bool knockedOut in new[] { false, true })
        {
            (GameWorld world, Actor thug) = Floored(level, knockedOut, others: ("thug", new Vector2(0.4f, 0.8f), "none"));
            Actor second = world.Actors[2];
            Floor(world, second, knockedOut: true, seconds: 8f);
            world.Step(Dt, Space(world) with { AimTarget = thug.Position });
            Actor chosen = world.Player.ExecutionTarget!;
            Actor other = chosen == thug ? second : thug;
            // Every key, every step, aiming at the other one, up to the last step of the recovery.
            int steps = 0;
            while (world.Player.State == ActorState.Executing)
            {
                world.Step(Dt, Space(world) with { AimTarget = other.Position, AttackPressed = !world.Player.ExecutionFinished, AttackHeld = true });
                Assert.True(++steps < 200);
            }

            Assert.InRange(steps * Dt, 0.7f, 0.75f); // 0.6 s and the recovery, as with one press
            Wait(world, 0.06f, Space); // 0.2 s after the final blow, as after a struggle
            Wait(world, 1f);
            Assert.Single(All<ExecutionStarted>(world));
            Assert.Same(chosen, Assert.Single(All<ActorKilled>(world)).Victim);
            Assert.Equal(3, All<ExecutionStrike>(world).Count);
            Assert.True(other.IsAlive);
            // A press of its own does it.
            world.Step(Dt, Space(world) with { AimTarget = other.Position });
            Assert.Same(other, world.Player.ExecutionTarget);
        }
    }

    [Fact]
    public void T6_one_press_kept_from_the_recovery_does_not_start_a_second_execution()
    {
        for (int at = 1; at <= 14; at++)
        {
            (GameWorld world, Actor thug) = Floored("normal", knockedOut: false, others: ("thug", new Vector2(0.4f, 0.8f), "none"));
            Floor(world, world.Actors[2], knockedOut: true, seconds: 8f);
            Press(world, world.Combat.FindExecutionTarget(world.Player)!);
            Actor first = world.Player.ExecutionTarget!;
            StepWhile(world, () => first.IsAlive, Aim);
            for (int i = 1; i < 60; i++) world.Step(Dt, i == at ? Space(world) : Aim(world));
            Assert.Single(All<ExecutionStarted>(world));
        }
    }

    [Fact]
    public void T4_let_go_the_victim_needs_as_many_presses_to_get_up_as_when_a_struggle_is_let_go()
    {
        float Needed(bool rule)
        {
            (GameWorld world, Actor thug) = Floored("normal", knockedOut: false, rule: rule);
            Press(world, thug);
            Wait(world, 0.3f);
            world.Step(Dt, LetGo(world));
            Assert.Equal(ActorState.KnockedDown, thug.State);
            return world.Ground!.StateOf(thug).EffortNeeded;
        }

        Assert.Equal(Needed(false), Needed(true));
    }

    [Fact]
    public void T6_no_target_no_execution()
    {
        GameWorld Try(Action<GameWorld, Actor> prepare, Vector2? at = null)
        {
            GameWorld world = Create(Room("none", ("thug", at ?? Front, "none"), Asleep), "normal");
            prepare(world, world.Actors[1]);
            world.ClearEvents();
            Wait(world, 0.3f, Space);
            return world;
        }

        Assert.Empty(All<ExecutionStarted>(Try((_, _) => { }))); // standing
        Assert.Empty(All<ExecutionStarted>(Try((w, t) => Floor(w, t, true), new Vector2(4f, 0f)))); // out of reach
        Assert.Empty(All<ExecutionStarted>(Try((w, t) => w.Combat.ApplyHit(t, new Hit(1000f, "bullet", false, 0f, Vector2.UnitX, 0f, null, HitMethod.Firearm))))); // dead
        Assert.Single(All<ExecutionStarted>(Try((w, t) => Floor(w, t, true)))); // the witness
    }

    [Fact]
    public void T6_a_wall_between_them_still_prevents_it()
    {
        foreach (bool rule in new[] { true, false })
        {
            LevelDefinition room = Room("none", ("thug", new Vector2(0.75f, 0f), "none"), Asleep);
            char wall = room.Map[0][0];
            room.Player.Position = new Vector2(8.6f, 5.5f);
            GameWorld open = Create(room, "normal", rule);
            Floor(open, open.Actors[1], true);
            open.Step(Dt, Space(open));
            room.Actors[0].Position = new Vector2(10.4f, 5.5f);
            string row = room.Map[5];
            room.Map[5] = row[..9] + wall + row[10..];
            GameWorld world = Create(room, "normal", rule);
            Floor(world, world.Actors[1], true);
            Wait(world, 0.3f, Space);
            Assert.Empty(All<ExecutionStarted>(world));
        }
    }

    // ---------------- T7, T8, T9: everything else as in R3 ----------------

    private static string State(GameWorld world)
    {
        var text = new StringBuilder();
        foreach (Actor a in world.Actors)
            text.Append(CultureInfo.InvariantCulture, $"{a.Position}{a.Velocity}{a.Facing}{a.Health}{a.State}{a.StateTimer}{a.Weapon?.Definition.Id}{world.Ground!.StateOf(a).KnockedOutLeft}|");
        foreach (GameEvent e in world.Events) text.Append(e.GetType().Name).Append(e is StruggleExchange x ? x.Gauge.ToString("R", CultureInfo.InvariantCulture) : "").Append(',');
        return text.ToString();
    }

    /// <summary>The same scene with the rule and without, step by step; the events of the run with it.</summary>
    private static List<GameEvent> Identical(Func<bool, GameWorld> create, Func<GameWorld, int, PlayerCommands> commands, float seconds)
    {
        GameWorld with = create(true), without = create(false);
        var events = new List<GameEvent>();
        for (int i = 0; i < seconds * 120f; i++)
        {
            with.ClearEvents();
            without.ClearEvents();
            with.Step(Dt, commands(with, i));
            without.Step(Dt, commands(without, i));
            Assert.Equal(State(without), State(with));
            Assert.False(with.Player.ExecutesAlone);
            events.AddRange(with.Events);
        }

        return events;
    }

    [Theory]
    [InlineData("easy")]
    [InlineData("normal")]
    [InlineData("hard")]
    [InlineData("extreme")]
    public void T7_on_the_floor_the_player_defends_itself_as_before_against_one_and_two(string level)
    {
        int struggles = 0, escaped = 0, lost = 0;
        foreach (int enemies in new[] { 1, 2 })
        foreach (int rate in new[] { 0, 4, 8 })
        for (int seed = 1; seed <= 5; seed++)
        {
            GameWorld Start(bool rule)
            {
                LevelDefinition room = Room("none", [("thug", Front, "none"), .. enemies == 2 ? new[] { ("thug", -Front, "none") } : [], Asleep]);
                for (int i = 0; i < enemies; i++) room.Actors[i].Behavior = AiBehavior.Guard;
                GameWorld world = Create(room, level, rule, seed);
                world.Combat.ApplyHit(world.Player, new Hit(0f, "thrown", true, 2f, Vector2.UnitX, 0f, null, HitMethod.Thrown));
                return world;
            }

            List<GameEvent> events = Identical(Start, (w, i) => Aim(w) with { StrugglePressed = rate > 0 && i % (120 / rate) == 0 }, 6f);
            struggles += events.OfType<StruggleStarted>().Count(s => s.Defender.IsPlayer);
            escaped += events.OfType<StruggleEnded>().Count(s => s.Defender.IsPlayer && s.Outcome == StruggleOutcome.DefenderBrokeFree);
            lost += events.OfType<ActorKilled>().Count(k => k.Victim.IsPlayer);
        }

        Assert.True(struggles >= 20 && escaped > 0 && lost > 0, $"{struggles} {escaped} {lost}");
    }

    [Fact]
    public void T7_a_player_that_turns_the_struggle_over_goes_on_struggling()
    {
        // It pressed to defend itself, not to execute: R3 as it is (documented choice).
        GameWorld Start(bool rule)
        {
            LevelDefinition room = Room("none", ("thug", Front, "none"), Asleep);
            room.Actors[0].Behavior = AiBehavior.Guard;
            GameWorld world = Create(room, "normal", rule);
            world.Ground!.PreferOverride = GroundSettings.Mounted;
            world.Ground.ReversalOverride = ReversalSettings.Contextual;
            world.Combat.ApplyHit(world.Player, new Hit(0f, "thrown", true, 2f, Vector2.UnitX, 0f, null, HitMethod.Thrown));
            return world;
        }

        List<GameEvent> events = Identical(Start, (w, i) => Aim(w) with { StrugglePressed = i % 12 == 0 }, 6f);
        Assert.Contains(events.OfType<Reversed>(), r => r.NewAttacker.IsPlayer);
        Assert.Contains(events.OfType<StruggleStarted>(), s => s.Attacker.IsPlayer);
    }

    [Theory]
    [InlineData("hard", false)]
    [InlineData("hard", true)]
    [InlineData("extreme", false)]
    [InlineData("extreme", true)]
    public void T8_in_hard_and_extreme_the_enemy_struggles_as_before(string level, bool knockedOut)
    {
        foreach (string weapon in new[] { "none", "pipe", "knife" })
        foreach (int rate in new[] { 0, 5, 10 })
        {
            List<GameEvent> events = Identical(rule => Floored(level, knockedOut, weapon, rule: rule).World,
                (w, i) => i == 0 ? Space(w) : Aim(w) with { StrugglePressed = rate > 0 && i % (120 / rate) == 0 }, 5f);
            Assert.NotEmpty(events.OfType<StruggleStarted>());
            if (rate == 10) Assert.Single(events.OfType<ActorKilled>());
            if (rate == 0) Assert.Empty(events.OfType<ActorKilled>());
        }
    }

    [Fact]
    public void T9_the_dog_a_shot_and_a_wounded_enemy_are_as_before_at_every_level()
    {
        foreach (string level in AllLevels)
        {
            GameWorld Start(bool rule, string enemy, string weapon, bool knockedOut, bool wounded)
            {
                GameWorld world = Create(Room(weapon, (enemy, Front, "none"), Asleep), level, rule);
                if (weapon == "none") world.Ground!.PreferOverride = GroundSettings.Mounted;
                if (wounded) world.Combat.WoundBy(world.Actors[1], new Hit(1f, "blunt", false, 0f, Vector2.UnitX, 0f, world.Player, HitMethod.Melee));
                else Floor(world, world.Actors[1], knockedOut);
                return world;
            }

            foreach (bool knockedOut in new[] { false, true })
            {
                foreach ((string enemy, string weapon) in new[] { ("dog", "none"), ("dog", "pipe"), ("dog", "knife"), ("thug", "pistol") })
                {
                    List<GameEvent> events = Identical(rule => Start(rule, enemy, weapon, knockedOut, wounded: false), (w, i) => i == 0 ? Space(w) : Aim(w) with { StrugglePressed = i % 30 == 0 }, 3f);
                    Assert.NotEmpty(events.OfType<ExecutionStarted>());
                    // Beside a conscious dog, its struggle.
                    if (enemy == "dog" && weapon == "pipe" && !knockedOut) Assert.NotEmpty(events.OfType<StruggleStarted>());
                }
            }

            List<GameEvent> crawling = Identical(rule => Start(rule, "thug", "none", false, wounded: true), (w, i) => i == 0 ? Space(w) : Aim(w), 3f);
            Assert.Single(crawling.OfType<ActorKilled>());
        }
    }

    [Fact]
    public void T9_the_AI_between_themselves_are_as_before()
    {
        foreach (string level in AllLevels)
        {
            GameWorld Start(bool rule)
            {
                ContentDatabase pack = rule ? With.Value : Without.Value;
                GameWorld world = Create(BodyWidthTests.Copy(pack.Levels["a03e2_retournement_ia"]), level, rule);
                Actor rival = world.Actors.Single(a => a.Definition.Id == "a03e2_rival"), thug = world.Actors.Single(a => a.Definition.Id == "thug");
                thug.Brain!.AlertTo(rival);
                world.Combat.ApplyHit(rival, new Hit(0f, "thrown", true, 2f, -Vector2.UnitX, 0f, null, HitMethod.Thrown));
                return world;
            }

            Assert.NotEmpty(Identical(Start, (w, _) => Aim(w), 10f).OfType<StruggleStarted>());
        }
    }

    // ---------------- The data ----------------

    [Fact]
    public void The_rule_is_in_the_pack_only_and_read_from_the_data()
    {
        StruggleSettings struggle = With.Value.Definitions.Ground!.Struggle;
        Assert.Equal(["easy", "normal"], struggle.SinglePress);
        Assert.Equal(["human"], struggle.SinglePressAnatomies);
        Assert.Empty(new GroundSettings().Struggle.SinglePress);
        Assert.Empty(Action04Support.Chain(withAction04: false).Definitions.Ground!.Struggle.SinglePress);
        Assert.Empty(With.Value.Diagnostics.Errors);

        bool Alone(ContentDatabase pack, string? level, string enemy = "thug")
        {
            GameWorld world = DifficultySelection.CreateWorld(Room("pipe", (enemy, Front, "none"), Asleep), pack.Definitions, 1, null, level is null ? null : pack.Difficulty!.Level(level));
            Floor(world, world.Actors[1], false);
            Press(world, world.Actors[1]);
            return world.Player.ExecutesAlone;
        }

        // Without a difficulty: the pack answers as in Normal; without the pack, never.
        Assert.Equal([true, true, true, false, false], new[] { null, "easy", "normal", "hard", "extreme" }.Select(l => Alone(With.Value, l)));
        Assert.False(Alone(Action04Support.Chain(withAction04: false), null));

        // Nor with the floor rules switched off, where the game is the one of before ACTION-03.
        ContentDatabase off = Action04Support.Chain(withAction04: true);
        off.Definitions.Ground!.Enabled = false;
        GameWorld old = DifficultySelection.CreateWorld(Room("pipe", ("thug", Front, "none"), Asleep), off.Definitions, 1, null, off.Difficulty!.Level("easy"));
        old.Combat.ApplyHit(old.Actors[1], new Hit(0f, "thrown", true, 2f, Vector2.UnitX, 0f, null, HitMethod.Thrown));
        Press(old, old.Actors[1]);
        Assert.False(old.Player.ExecutesAlone);

        ContentDatabase other = Action04Support.Chain(withAction04: true);
        other.Definitions.Ground!.Struggle.SinglePress = ["hard"];
        Assert.Equal([false, false, false, true, false], new[] { null, "easy", "normal", "hard", "extreme" }.Select(l => Alone(other, l)));
        Assert.False(Alone(other, "hard", "dog"));
        other.Definitions.Ground.Struggle.SinglePressAnatomies = ["quadruped"];
        Assert.Equal((false, true), (Alone(other, "hard"), Alone(other, "hard", "dog")));
    }

    [Theory]
    [InlineData("""{ "struggle": { "singlePress": ["facile"] } }""", Severity.Error, "'struggle.singlePress': unknown level 'facile'")]
    [InlineData("""{ "struggle": { "singlePress": null } }""", Severity.Error, "'struggle.singlePress' must be a list")]
    [InlineData("""{ "struggle": { "singlePressAnatomies": null } }""", Severity.Error, "'struggle.singlePressAnatomies' must be a list")]
    [InlineData("""{ "struggle": { "singlePressAnatomies": ["robot"] } }""", Severity.Warning, "no character has the anatomy 'robot'")]
    public void A_wrong_value_is_reported(string json, Severity severity, string expected) =>
        Assert.Contains(Action03E2PackTests.Load(json).Diagnostics.Items, d => d.Severity == severity && d.ToString().Contains(expected));
}
