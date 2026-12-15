using System.Numerics;
using TopDown.Core.Definitions;
using TopDown.Core.Ground;
using TopDown.Core.World;
using static TopDown.Tests.Action03E1Support;
using static TopDown.Tests.Action03Support;
using static TopDown.Tests.TestContent;

namespace TopDown.Tests;

/// <summary>
/// ACTION-03/E1 (mengpo1/pain#31): getting up in 3 presses, 1 after a won struggle; net advantages 3/4/5/6; the E1
/// values on the E0 code paths (docs/review/action-03-e1).
/// </summary>
public class Action03E1GetUpTests
{
    private static GameWorld Room(Action<GroundSettings>? configure = null) =>
        World(new LevelDefinitionBuilder(TestContent.Room(16, 9), new Vector2(6, 4)).With(Enemy("dummy", 10f, 4)).Build(),
            Action03E1Support.Definitions(configure));

    [Theory]
    [InlineData(HitMethod.Thrown, "thrown", 0f)]
    [InlineData(HitMethod.Door, "door", 2.6f)]
    public void Three_distinct_presses_get_the_player_up_after_a_fall_or_after_coming_to(HitMethod method, string type, float knockedOut)
    {
        GameWorld world = Room();
        Actor player = world.Player;
        Floor(world, player, method, type, knockedOut > 0f ? knockedOut : 2f);

        // Nothing without an effort, however long.
        Steps(world, 120 * 10);
        Assert.Equal(ActorState.KnockedDown, player.State);
        Assert.True(player.Ground!.Conscious);

        PressOnce(world);
        Steps(world, 20);
        PressOnce(world);
        Steps(world, 20);
        Assert.Equal(ActorState.KnockedDown, player.State);
        PressOnce(world);
        Assert.Equal(ActorState.GettingUp, player.State);
        Assert.Equal(3, player.Ground.Counted);
    }

    [Fact]
    public void The_AI_also_gets_up_in_three_presses_at_its_rate()
    {
        GameWorld world = Room(s => s.Actors["default"] = new ActorGroundSettings { PressRate = 2f, Reaction = 0.3f });
        Actor enemy = world.Actors[1];
        Floor(world, enemy, HitMethod.Thrown, "thrown");

        float t = Mash(world, 10f, until: () => enemy.State != ActorState.KnockedDown);

        // Reaction 0.3 s, then a press at once and one every 0.5 s: up at 0.3 + 1.0 s.
        Assert.Equal(1.3f, t, 1);
        Assert.Equal(3, enemy.Ground!.Counted);
    }

    [Fact]
    public void Presses_made_while_knocked_out_still_do_not_count()
    {
        GameWorld world = Room();
        Floor(world, world.Player, HitMethod.Door, "door", 1f);

        Mash(world, 0.9f, playerRate: 9f);

        Assert.Equal(0f, world.Player.Ground!.Effort);
        Assert.Equal(0, world.Player.Ground.Counted);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void After_a_won_struggle_one_press_gets_the_defender_up(bool playerDefends)
    {
        var pair = new Pair(playerDefends, join: false);
        pair.Begin();
        pair.Fight(0f, 0f, 8f);

        Assert.Equal(StruggleOutcome.DefenderBrokeFree, pair.Outcome);
        GroundState state = pair.Defender.Ground!;
        Assert.Equal(1f, state.EffortNeeded);
        Assert.Equal(ActorState.KnockedDown, pair.Defender.State);
        // Still no automatic get-up.
        Steps(pair.World, 120 * 3);
        Assert.Equal(ActorState.KnockedDown, pair.Defender.State);
        pair.Fight(0f, 0f, 1f, seconds: 0.05f);
        Assert.Equal(ActorState.GettingUp, pair.Defender.State);
    }

    [Fact]
    public void An_attacker_that_lets_go_is_no_win_three_presses_are_needed()
    {
        var pair = new Pair(playerDefends: false, join: false, configure: s => s.Struggle.LetGo = LetGoInput.Throw);
        pair.Begin();
        // An AI attacker that lets go: drive it through the AI rule (spent, not winning).
        pair.Ground.Settings.Ai.LetGoBelowEndurance = 0.99f;
        pair.First.Ground!.Endurance = 0.5f;
        Steps(pair.World, 2);

        Assert.Equal(StruggleOutcome.AttackerLetGo, pair.Outcome);
        Assert.Equal(3f, pair.Defender.Ground!.EffortNeeded);
    }

    [Theory]
    [InlineData(ExecutionAnimation.Stomp, 3)]
    [InlineData(ExecutionAnimation.Bite, 4)]
    [InlineData(ExecutionAnimation.HeadBash, 5)]
    public void The_net_advantage_is_three_four_or_five_presses_by_position(ExecutionAnimation animation, int net)
    {
        // The defender alone presses: it needs exactly the net advantage of the position.
        var pair = new Pair(join: false, first: animation);
        Struggle struggle = pair.Begin();
        for (int i = 1; i <= net; i++)
        {
            Assert.Same(struggle, pair.Struggle);
            pair.Fight(0f, 0f, 1f, seconds: 0.2f);
            Assert.Equal(i, struggle.DefenderPresses);
        }

        Assert.Null(pair.Struggle);
        Assert.Equal(StruggleOutcome.DefenderBrokeFree, pair.Outcome);
    }

    [Theory]
    [InlineData(ExecutionAnimation.Stomp, 3)]
    [InlineData(ExecutionAnimation.HeadBash, 5)]
    public void At_equal_strength_and_cadence_the_defender_needs_the_net_advantage_on_top_of_the_attacker_s_presses(ExecutionAnimation animation, int net)
    {
        var pair = new Pair(join: false, first: animation);
        Struggle struggle = pair.Begin();

        // Both press 4 times a second for 2 s: nothing moves. Then the attacker stops: the defender needs `net` more presses.
        pair.Fight(4f, 0f, 4f, seconds: 2f);
        Assert.Equal(struggle.StartGauge, struggle.Gauge, 4);
        int before = struggle.DefenderPresses;
        pair.Fight(0f, 0f, 4f, seconds: 5f);
        Assert.Equal(net, struggle.DefenderPresses - before);
    }

    [Fact]
    public void Against_a_pair_the_net_advantage_is_six_presses()
    {
        var pair = new Pair();
        Struggle struggle = pair.Begin();
        Assert.Equal(0.6f, struggle.Gauge, 4);

        pair.Fight(0f, 0f, 2f);

        Assert.Equal(6, struggle.DefenderPresses);
        Assert.Equal(StruggleOutcome.DefenderBrokeFree, pair.Outcome);
    }
}

/// <summary>ACTION-03/E1: two attackers on one victim (S06–S07).</summary>
public class Action03E1PairTests
{
    public static TheoryData<bool> BothRoles => new() { true, false };

    [Theory]
    [MemberData(nameof(BothRoles))]
    public void A_second_attacker_joins_and_a_third_cannot(bool playerDefends)
    {
        var pair = new Pair(playerDefends, third: true);

        Duo duo = Assert.IsType<Duo>(pair.Duo);
        Assert.Same(pair.First, duo.Leader);
        Assert.Same(pair.Second, duo.Assistant);
        Assert.Same(pair.First, pair.Defender.Executioner);
        Assert.Same(pair.Second, pair.First.ExecutionPartner);
        Assert.True(pair.Second.IsAssistingExecution);
        Assert.Contains(Events<DuoFormed>(pair.World), e => e.Configuration == DuoSettings.LateralPair);

        // Two at most: the third stays free to act.
        pair.Third!.Position = pair.Defender.Position + new Vector2(0f, 30f);
        Assert.False(pair.World.Combat.TryExecute(pair.Third));
        Assert.False(pair.Ground.CouldJoin(pair.Third, pair.Defender));
        Assert.Equal(ActorState.Active, pair.Third.State);
        pair.AssertConsistent();
    }

    [Fact]
    public void Only_the_leader_s_side_joins_and_never_a_loaded_gun_or_an_animal()
    {
        var gun = new Pair(join: false, secondWeapon: "pistol");
        Assert.False(gun.World.Combat.TryExecute(gun.Second));
        Assert.Null(gun.Duo);

        // A victim that is not human (a dog) is not held by a pair.
        var dog = new Pair(join: false, configure: s => s.Duo.Anatomies = ["dogs only"]);
        Assert.False(dog.Ground.CouldJoin(dog.Second, dog.Defender));
    }

    [Theory]
    [InlineData(DuoSettings.LateralPair, ExecutionAnimation.Stomp, DuoRole.Striker, DuoRole.Striker)]
    [InlineData(DuoSettings.HoldAndStrike, ExecutionAnimation.HeadBash, DuoRole.Holder, DuoRole.Striker)]
    [InlineData(DuoSettings.HoldAndStrike, ExecutionAnimation.Stomp, DuoRole.Striker, DuoRole.Holder)]
    [InlineData(DuoSettings.DoubleHold, ExecutionAnimation.Stomp, DuoRole.Holder, DuoRole.Holder)]
    public void Each_configuration_has_its_roles_and_places_and_nobody_sticks_to_the_other(string configuration, ExecutionAnimation first,
        DuoRole leaderRole, DuoRole assistantRole)
    {
        var pair = new Pair(configuration: configuration, first: first);
        Duo duo = pair.Duo!;
        Assert.Equal(configuration, duo.Configuration);
        Assert.Equal(leaderRole, duo.LeaderRole);
        Assert.Equal(assistantRole, duo.AssistantRole);

        pair.Begin();
        Steps(pair.World, 60);

        // Each one is at its place (bodies that touch push each other a little), the two bodies apart (they may
        // touch, never overlap by more than a quarter).
        foreach (Actor member in new[] { pair.First, pair.Second })
        {
            (Vector2 place, _) = pair.Ground.PlaceOf(member, pair.Defender)!.Value;
            Assert.True(Vector2.Distance(member.Position, place) < 4f, $"{member.Id} at {member.Position}, place {place}");
        }

        float apart = Vector2.Distance(pair.First.Position, pair.Second.Position);
        Assert.True(apart >= (pair.First.Radius + pair.Second.Radius) * 0.75f, $"{apart}");
        if (configuration != DuoSettings.HoldAndStrike) Assert.Equal(-duo.LeaderSide, duo.AssistantSide);
        pair.AssertConsistent();
    }

    [Fact]
    public void Against_a_wall_the_pair_falls_back_on_a_configuration_that_fits()
    {
        // The victim lies along the top wall: nobody can stand or kneel on that side.
        var pair = new Pair(at: new Vector2(7, 1), firstAt: new Vector2(7, 2), secondAt: new Vector2(8.2f, 2.2f));

        Duo duo = pair.Duo!;
        Assert.Equal(DuoSettings.HoldAndStrike, duo.Configuration);
        Assert.Equal(DuoRole.Holder, duo.AssistantRole);

        // Asked for a double hold, it falls back too.
        var preferred = new Pair(configuration: DuoSettings.DoubleHold, at: new Vector2(7, 1), firstAt: new Vector2(7, 2), secondAt: new Vector2(8.2f, 2.2f));
        Assert.NotEqual(DuoSettings.DoubleHold, preferred.Duo!.Configuration);
    }

    [Fact]
    public void The_second_joins_only_in_reach_and_in_clear_view()
    {
        // Too far: beyond the join range.
        var far = new Pair(join: false, secondAt: new Vector2(12, 4));
        Assert.False(far.World.Combat.TryExecute(far.Second));
        Assert.Null(far.Duo);

        // In reach, but behind a wall.
        string[] walled =
        [
            "################",
            "#..............#",
            "#..............#",
            "#..............#",
            "#..............#",
            "#..............#",
            "#######.########",
            "#..............#",
            "################",
        ];
        // A longer reach, so that only the wall stands in the way.
        var hidden = new Pair(join: false, map: walled, at: new Vector2(4, 5), firstAt: new Vector2(4, 4.2f), secondAt: new Vector2(4, 7),
            configure: s => s.Duo.JoinRange = 80f);
        Assert.True(hidden.Ground.CouldJoin(hidden.Second, hidden.Defender));
        Assert.False(hidden.World.Combat.TryExecute(hidden.Second));
        Assert.Null(hidden.Duo);
    }

    [Fact]
    public void The_configuration_key_overrides_the_scene_s_choice()
    {
        var pair = new Pair(join: false);
        pair.Ground.PreferDuoOverride = DuoSettings.DoubleHold;
        Assert.True(pair.World.Combat.TryExecute(pair.Second));
        Assert.Equal(DuoSettings.DoubleHold, pair.Duo!.Configuration);
    }

    [Fact]
    public void A_victim_that_is_not_of_the_pair_s_anatomies_is_never_held_by_two()
    {
        var pair = new Pair(playerDefends: false, join: false);
        pair.Defender.Definition.Anatomy = "beast";
        Assert.False(pair.Ground.CouldJoin(pair.Second, pair.Defender));
        Assert.False(pair.World.Combat.TryExecute(pair.Second));
    }

    [Fact]
    public void In_a_corridor_where_no_place_is_free_the_second_does_not_join()
    {
        string[] corridor =
        [
            "################",
            "################",
            "#..............#",
            "################",
            "################",
        ];
        var pair = new Pair(map: corridor, at: new Vector2(7, 2), first: ExecutionAnimation.HeadBash, firstAt: new Vector2(6.3f, 2), secondAt: new Vector2(8.2f, 2),
            join: false);

        Assert.False(pair.World.Combat.TryExecute(pair.Second));
        Assert.Null(pair.Duo);
        Assert.Equal(ActorState.Active, pair.Second.State);
    }

    [Fact]
    public void Two_attackers_pressing_like_one_push_a_quarter_harder_not_twice_as_hard()
    {
        var pair = new Pair();
        Struggle struggle = pair.Begin();
        float alone = pair.Ground.Settings.Struggle.AttackerStep * pair.Ground.Settings.Position(struggle.Position).Attacker;

        Assert.Equal(alone * 1.25f / 2f, pair.Ground.AttackerStep(struggle, pair.First), 5);
        Assert.Equal(alone * 1.25f / 2f, pair.Ground.AttackerStep(struggle, pair.Second), 5);

        // Both press once in the same step: the gauge moves by 1.25 lone presses.
        float before = struggle.Gauge;
        pair.Ground.Press(pair.First);
        pair.Ground.Press(pair.Second);
        pair.World.Step(Dt, default);
        Assert.Equal(before + alone * 1.25f, struggle.Gauge, 4);
    }

    [Fact]
    public void Against_a_pair_the_defender_uses_the_pair_s_coefficient_not_the_position_s()
    {
        var pair = new Pair(configure: s => s.Duo.Defender = 0.5f);
        Struggle struggle = pair.Begin();
        Assert.Equal(1f, pair.Ground.Settings.Position(struggle.Position).Defender);
        Assert.Equal(pair.Ground.Settings.Struggle.DefenderStep * 0.5f, pair.Ground.DefenderStep(struggle), 5);
    }

    [Fact]
    public void Against_a_pair_of_unequal_attackers_the_defender_meets_the_mean_resistance()
    {
        // The leader resists 1, the second (another kind of character) 3: the mean is 2.
        var pair = new Pair(secondKind: "heavy", configure: s => s.Actors["heavy"] = new ActorGroundSettings { PressRate = 0f, Reaction = 0f, Resistance = 3f });
        Struggle struggle = pair.Begin();
        Assert.Equal(pair.Ground.Settings.Struggle.DefenderStep / 2f, pair.Ground.DefenderStep(struggle), 5);
    }

    [Fact]
    public void A_holder_s_press_lands_no_blow_a_striker_s_does()
    {
        var pair = new Pair(configuration: DuoSettings.DoubleHold);
        Assert.Equal(DuoSettings.DoubleHold, pair.Duo!.Configuration);
        pair.Begin();
        int first = pair.First.ExecutionStrikesDone, second = pair.Second.ExecutionStrikesDone;
        pair.Fight(2f, 2f, 0f, seconds: 1f);
        Assert.Equal(first, pair.First.ExecutionStrikesDone);
        Assert.Equal(second, pair.Second.ExecutionStrikesDone);

        var strikers = new Pair(configuration: DuoSettings.LateralPair);
        strikers.Begin();
        int before = strikers.Second.ExecutionStrikesDone;
        strikers.Fight(0f, 2f, 0f, seconds: 1f);
        Assert.True(strikers.Second.ExecutionStrikesDone > before);
    }

    [Fact]
    public void Against_a_pair_the_defender_meets_the_mean_resistance_of_both()
    {
        var pair = new Pair(configure: s => s.Actors["dummy"] = new ActorGroundSettings { PressRate = 0f, Reaction = 0f, Resistance = 2f });
        Struggle struggle = pair.Begin();
        float lone = pair.Ground.Settings.Struggle.DefenderStep;
        Assert.Equal(lone / 2f, pair.Ground.DefenderStep(struggle), 5);
    }

    [Theory]
    [MemberData(nameof(BothRoles))]
    public void Presses_of_all_three_in_one_step_are_weighed_together(bool playerDefends)
    {
        var pair = new Pair(playerDefends);
        Struggle struggle = pair.Begin();
        float before = struggle.Gauge;
        float expected = before + pair.Ground.AttackerStep(struggle, pair.First) + pair.Ground.AttackerStep(struggle, pair.Second) - pair.Ground.DefenderStep(struggle);

        pair.Fight(1f, 1f, 1f, seconds: Dt);

        Assert.Equal(expected, struggle.Gauge, 4);
        Assert.Single(Events<StruggleExchange>(pair.World));
    }

    [Theory]
    [MemberData(nameof(BothRoles))]
    public void Nobody_dies_of_two_enemies_alone_the_presses_decide(bool playerDefends)
    {
        var pair = new Pair(playerDefends);
        Struggle struggle = pair.Begin();

        // Nobody presses: nothing happens.
        Steps(pair.World, 120 * 15);
        Assert.True(pair.Defender.IsAlive);
        Assert.Same(struggle, pair.Struggle);
        Assert.Empty(Events<ExecutionStrike>(pair.World));

        // Two attackers at the standard 2 presses a second against a defender at 5: the defender wins.
        pair.Fight(2f, 2f, 5f);
        Assert.Equal(StruggleOutcome.DefenderBrokeFree, pair.Outcome);
    }

    [Fact]
    public void The_player_and_the_AI_defend_by_the_same_rules_against_a_pair()
    {
        float Run(bool playerDefends)
        {
            var pair = new Pair(playerDefends);
            pair.Begin();
            return pair.Fight(2f, 3f, 6f);
        }

        Assert.Equal(Run(true), Run(false), 4);
    }

    [Theory]
    [MemberData(nameof(BothRoles))]
    public void The_pair_s_win_is_one_final_blow_by_the_leader_and_one_death(bool playerDefends)
    {
        var pair = new Pair(playerDefends);
        pair.Begin();

        pair.Fight(4f, 4f, 0f);
        Steps(pair.World, 60);

        Assert.False(pair.Defender.IsAlive);
        ActorKilled killed = Assert.Single(Events<ActorKilled>(pair.World));
        Assert.Same(pair.First, killed.Killer);
        Assert.Equal(HitMethod.Execution, killed.Method);
        Assert.Single(Events<ExecutionStrike>(pair.World), e => e.Final);
        Assert.Equal(ActorState.Active, pair.Second.State);
        Assert.Null(pair.Second.ExecutionPartner);
        Assert.Empty(pair.Ground.Duos);
        pair.AssertConsistent();
    }

    [Fact]
    public void A_knocked_out_victim_is_finished_off_without_a_struggle_by_the_leader_s_usual_blows()
    {
        var pair = new Pair(knockedOut: 20f);

        Steps(pair.World, 120 * 3);

        Assert.False(pair.Defender.IsAlive);
        Assert.Empty(Events<StruggleStarted>(pair.World));
        Assert.Same(pair.First, Assert.Single(Events<ActorKilled>(pair.World)).Killer);
        // The leader's blows are all visible: three strikes of its weapon, the last one final.
        Assert.Equal(3, Events<ExecutionStrike>(pair.World).Count(e => e.Executioner == pair.First));
    }

    [Fact]
    public void A_victim_that_comes_to_under_a_pair_starts_struggling_from_the_pair_s_start_and_the_blows_landed()
    {
        var pair = new Pair(knockedOut: 0.35f);

        Steps(pair.World, 60);

        StruggleStarted started = Assert.Single(Events<StruggleStarted>(pair.World));
        Struggle struggle = pair.Struggle!;
        Assert.Same(pair.Second, struggle.Assistant);
        int done = pair.First.ExecutionStrikesDone;
        Assert.Equal(0.6f + 0.4f * done / 3f, started.Gauge, 3);
        Assert.True(pair.Defender.IsAlive);
        // It can win from there.
        pair.Fight(0f, 0f, 8f);
        Assert.Equal(StruggleOutcome.DefenderBrokeFree, pair.Outcome);
    }

    [Fact]
    public void A_second_that_joins_a_struggle_in_progress_moves_the_gauge_by_the_gap_of_the_starts_capped()
    {
        var pair = new Pair(join: false);
        Struggle struggle = pair.Begin();
        Assert.Equal(0.3f, struggle.Gauge, 4);

        Assert.True(pair.World.Combat.TryExecute(pair.Second));
        Steps(pair.World, 2);
        Assert.Equal(0.6f, struggle.Gauge, 4);

        // Near the end already: never past the cap.
        var late = new Pair(join: false);
        Struggle other = late.Begin();
        late.Fight(5f, 0f, 0f, seconds: 1.2f);
        Assert.True(other.Gauge > 0.8f);
        float gauge = other.Gauge;
        Assert.True(late.World.Combat.TryExecute(late.Second));
        Steps(late.World, 2);
        Assert.Equal(MathF.Max(gauge, 0.85f), other.Gauge, 4);
    }

    [Theory]
    [MemberData(nameof(BothRoles))]
    public void When_the_leader_is_killed_the_second_takes_the_victim_over_and_the_struggle_goes_on(bool playerDefends)
    {
        var pair = new Pair(playerDefends);
        Struggle struggle = pair.Begin();
        pair.Fight(1f, 1f, 0f, seconds: 0.3f);
        float gauge = struggle.Gauge;

        pair.World.Combat.ApplyHit(pair.First, new Hit(100f, "bullet", false, 0f, Vector2.UnitX, 0f, null, HitMethod.Firearm));
        Steps(pair.World, 1);

        Assert.False(pair.First.IsAlive);
        Assert.Same(pair.Second, pair.Defender.Executioner);
        Assert.Same(struggle, pair.Struggle);
        Assert.Same(pair.Second, struggle.Attacker);
        Assert.Null(struggle.Assistant);
        Assert.Equal(gauge, struggle.Gauge, 4);
        Assert.Null(pair.Duo);
        Assert.Contains(Events<DuoBroken>(pair.World), e => e.Left == pair.First && e.Remaining == pair.Second);
        pair.AssertConsistent();

        // The one left alone can still win; one death only.
        pair.Fight(0f, 5f, 0f);
        Assert.False(pair.Defender.IsAlive);
        Assert.Equal(2, Events<ActorKilled>(pair.World).Count());
        Assert.Same(pair.Second, Events<ActorKilled>(pair.World).Last().Killer);
    }

    [Fact]
    public void When_the_second_is_floored_the_leader_goes_on_alone_and_the_gauge_does_not_jump()
    {
        var pair = new Pair();
        Struggle struggle = pair.Begin();
        float gauge = struggle.Gauge;

        Floor(pair.World, pair.Second, HitMethod.Thrown, "thrown");
        Steps(pair.World, 1);

        Assert.Same(struggle, pair.Struggle);
        Assert.Same(pair.First, struggle.Attacker);
        Assert.Null(struggle.Assistant);
        Assert.Equal(gauge, struggle.Gauge, 4);
        // One against one again: a lone attacker's weight.
        Assert.Equal(pair.Ground.Settings.Struggle.AttackerStep, pair.Ground.AttackerStep(struggle), 5);
        pair.AssertConsistent();
    }

    [Fact]
    public void A_member_moved_away_from_its_place_leaves_the_pair()
    {
        var pair = new Pair();
        pair.Begin();
        Steps(pair.World, 60);

        pair.Second.Position += new Vector2(0f, 60f);
        Steps(pair.World, 1);

        Assert.Null(pair.Duo);
        Assert.Equal(ActorState.Active, pair.Second.State);
        Assert.Same(pair.First, pair.Defender.Executioner);
        pair.AssertConsistent();
    }

    [Fact]
    public void When_both_are_taken_out_the_victim_is_free_on_the_floor_and_gets_up_in_three_presses()
    {
        var pair = new Pair();
        pair.Begin();

        pair.World.Combat.ApplyHit(pair.Second, new Hit(100f, "bullet", false, 0f, Vector2.UnitX, 0f, null, HitMethod.Firearm));
        pair.World.Combat.ApplyHit(pair.First, new Hit(100f, "bullet", false, 0f, Vector2.UnitX, 0f, null, HitMethod.Firearm));
        Steps(pair.World, 2);

        Assert.Equal(ActorState.KnockedDown, pair.Defender.State);
        Assert.Null(pair.Defender.Executioner);
        Assert.Empty(pair.Ground.Struggles);
        Assert.Empty(pair.Ground.Duos);
        Assert.Equal(3f, pair.Defender.Ground!.EffortNeeded);
        pair.AssertConsistent();
    }

    [Fact]
    public void A_direct_shot_on_the_victim_kills_it_in_a_pair_struggle_once()
    {
        var pair = new Pair();
        pair.Begin();

        pair.World.Combat.ApplyHit(pair.Defender, new Hit(100f, "bullet", false, 0f, Vector2.UnitX, 0f, null, HitMethod.Firearm));
        Steps(pair.World, 3);

        Assert.False(pair.Defender.IsAlive);
        Assert.Equal(HitMethod.Firearm, Assert.Single(Events<ActorKilled>(pair.World)).Method);
        Assert.Equal(ActorState.Active, pair.First.State);
        Assert.Equal(ActorState.Active, pair.Second.State);
        Assert.Empty(pair.Ground.Duos);
        pair.AssertConsistent();
    }

    [Fact]
    public void A_spent_AI_second_lets_go_and_the_leader_goes_on()
    {
        var pair = new Pair(configure: s => s.Ai.LetGoBelowEndurance = 0.3f);
        Struggle struggle = pair.Begin();
        pair.Second.Ground!.Endurance = 0.1f;

        Steps(pair.World, 2);

        Assert.Same(struggle, pair.Struggle);
        Assert.Null(struggle.Assistant);
        Assert.Equal(ActorState.Active, pair.Second.State);
        pair.AssertConsistent();
    }

    [Fact]
    public void The_rules_switched_off_in_play_end_the_pairs()
    {
        var pair = new Pair();
        pair.Begin();

        pair.Ground.Settings.Enabled = false;
        Steps(pair.World, 2);

        Assert.Empty(pair.Ground.Duos);
        Assert.Empty(pair.Ground.Struggles);
    }

    [Fact]
    public void Without_pairs_the_second_waits_as_in_E0()
    {
        var pair = new Pair(join: false, configure: s => s.Duo.Enabled = false);
        Assert.False(pair.World.Combat.TryExecute(pair.Second));
        Assert.False(pair.Ground.CouldJoin(pair.Second, pair.Defender));
    }

    [Fact]
    public void The_real_AI_joins_by_itself_and_waits_when_it_cannot()
    {
        DefinitionSet set = Action03E1Support.Definitions(s => s.Actors["brawler"] = new ActorGroundSettings { PressRate = 2f, Reaction = 0.3f });
        GameWorld world = World(new LevelDefinitionBuilder(TestContent.Room(18, 11), new Vector2(6, 5), playerFacing: 0f)
            .With(Enemy("brawler", 9f, 4), Enemy("brawler", 9f, 6), Enemy("brawler", 10f, 5)).Build(), set);
        Floor(world, world.Player, HitMethod.Thrown, "thrown");

        Mash(world, 6f, until: () => world.Ground!.DuoOf(world.Player) is not null);

        Duo duo = Assert.IsType<Duo>(world.Ground!.DuoOf(world.Player));
        Actor third = world.Actors.Skip(1).Single(a => !duo.Has(a));
        Steps(world, 60);
        Assert.NotEqual(ActorState.Executing, third.State);
        AssertConsistent(world);
    }
}

/// <summary>ACTION-03/E1: the defender's counter-attack when it wins (S07).</summary>
public class Action03E1CounterTests
{
    private static Pair Won(bool playerDefends = true, ExecutionAnimation first = ExecutionAnimation.Stomp, bool join = false,
        Action<GroundSettings>? configure = null, string attackers = "dummy", string? configuration = null, Vector2? at = null)
    {
        var pair = new Pair(playerDefends, first: first, join: join, configure: configure, attackers: attackers, configuration: configuration, at: at);
        pair.Begin();
        pair.Fight(0f, 0f, 8f);
        Assert.Equal(StruggleOutcome.DefenderBrokeFree, pair.Outcome);
        return pair;
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Against_a_lateral_attacker_the_counter_puts_it_on_its_knees_for_three_seconds(bool playerDefends)
    {
        Pair pair = Won(playerDefends);

        CounterAttack counter = Assert.Single(Events<CounterAttack>(pair.World));
        Assert.Equal(CounterSettings.KneelName, counter.Kind);
        Assert.Same(pair.First, counter.Target);
        Assert.Equal(ActorState.Stunned, pair.First.State);
        Steps(pair.World, (int)(2.9f * 120));
        Assert.Equal(ActorState.Stunned, pair.First.State);
        Steps(pair.World, 24);
        Assert.Equal(ActorState.Active, pair.First.State);
    }

    [Fact]
    public void Against_a_mounted_attacker_the_counter_throws_it_off_knocked_out_two_seconds()
    {
        Pair pair = Won(first: ExecutionAnimation.HeadBash);

        Assert.Equal(CounterSettings.ProjectionName, Assert.Single(Events<CounterAttack>(pair.World)).Kind);
        Assert.Equal(ActorState.KnockedDown, pair.First.State);
        Assert.False(pair.First.Ground!.Conscious);
        Assert.Equal(2f, pair.First.Ground.KnockedOutTotal, 3);
        Assert.Equal(GroundSystem.CounterCause, pair.First.Ground.Cause);
        // Then it gets up by effort like anybody: it does not get up by itself.
        Steps(pair.World, 120 * 5);
        Assert.Equal(ActorState.KnockedDown, pair.First.State);
        Assert.True(pair.First.Ground.Conscious);
    }

    [Fact]
    public void A_thrown_off_attacker_drops_its_weapon_by_the_usual_rule()
    {
        Pair pair = Won(first: ExecutionAnimation.HeadBash, configure: null);
        Assert.Null(pair.First.Weapon);
    }

    [Fact]
    public void An_attacker_that_cannot_be_knocked_down_is_not_thrown_but_put_on_its_knees()
    {
        DefinitionSet set = Action03E1Support.Definitions();
        Assert.True(set.Actors["brute"].KnockdownImmune);
        Pair pair = Won(first: ExecutionAnimation.HeadBash, attackers: "brute");
        Assert.Equal(CounterSettings.KneelName, Events<CounterAttack>(pair.World).Single().Kind);
    }

    [Fact]
    public void An_attacker_that_does_not_kneel_is_thrown_instead()
    {
        Pair pair = Won(configure: s => s.Counters.Kneel.Anatomies = ["none of them"]);
        Assert.Equal(CounterSettings.ProjectionName, Events<CounterAttack>(pair.World).Single().Kind);
    }

    [Fact]
    public void With_no_room_behind_it_the_attacker_is_not_thrown()
    {
        // Mounted, its back to the wall: no projection; the next counter of the list.
        Pair pair = Won(first: ExecutionAnimation.HeadBash, configure: s => s.Counters.Projection.Room = 400f);
        Assert.Equal(CounterSettings.KneelName, Events<CounterAttack>(pair.World).Single().Kind);
    }

    [Fact]
    public void A_leg_hurt_for_good_is_the_wounded_state_and_no_effort_gets_it_up()
    {
        Pair pair = Won(configure: s => s.Counters.Leg.Chance = 1f);

        Assert.Equal(CounterSettings.LegName, Events<CounterAttack>(pair.World).Single().Kind);
        Assert.Equal(ActorState.Wounded, pair.First.State);
        Assert.True(pair.First.IsAlive);
        Assert.Contains(Events<ActorWounded>(pair.World), e => e.Target == pair.First);
        for (int i = 0; i < 20; i++)
        {
            pair.Ground.Press(pair.First);
            Steps(pair.World, 12);
        }

        Assert.Equal(ActorState.Wounded, pair.First.State);
    }

    [Fact]
    public void Without_lasting_injury_the_leg_is_never_hurt()
    {
        Pair pair = Won(configure: s => s.Counters.Leg.Chance = 0f);
        Assert.Equal(CounterSettings.KneelName, Events<CounterAttack>(pair.World).Single().Kind);
    }

    [Fact]
    public void The_leg_is_hurt_only_by_its_chance_and_only_in_the_positions_listed()
    {
        // A tiny chance: this seed draws above it, the usual counter applies.
        Pair rare = Won(configure: s => s.Counters.Leg.Chance = 1e-6f);
        Assert.Equal(CounterSettings.KneelName, Events<CounterAttack>(rare.World).Single().Kind);

        // A certain chance, but listed for the mounted position only: a lateral attacker keeps its legs.
        Pair elsewhere = Won(configure: s =>
        {
            s.Counters.Leg.Chance = 1f;
            s.Counters.Leg.Positions = [GroundSettings.Mounted];
        });
        Assert.Equal(CounterSettings.KneelName, Events<CounterAttack>(elsewhere.World).Single().Kind);
    }

    [Fact]
    public void Against_a_pair_one_is_countered_and_the_other_shoved_off_balance_for_a_second_and_a_half()
    {
        Pair pair = Won(join: true, first: ExecutionAnimation.HeadBash);

        var counters = Events<CounterAttack>(pair.World).ToList();
        Assert.Equal(2, counters.Count);
        Assert.Contains(counters, c => c.Target == pair.First && c.Kind == CounterSettings.ProjectionName);
        Assert.Contains(counters, c => c.Target == pair.Second && c.Kind == CounterSettings.SecondName);
        Assert.Equal(ActorState.Stunned, pair.Second.State);
        Steps(pair.World, 170);
        Assert.Equal(ActorState.Stunned, pair.Second.State);
        Steps(pair.World, 12);
        Assert.Equal(ActorState.Active, pair.Second.State);
        Assert.Empty(pair.Ground.Duos);
        pair.AssertConsistent();
    }

    [Fact]
    public void In_a_hold_and_strike_the_holder_takes_the_counter()
    {
        Pair pair = Won(join: true, configuration: DuoSettings.HoldAndStrike, first: ExecutionAnimation.Stomp);
        // The second sits astride (it holds): it is thrown; the leader who struck from the side is shoved.
        Assert.Contains(Events<CounterAttack>(pair.World), c => c.Target == pair.Second && c.Kind == CounterSettings.ProjectionName);
        Assert.Contains(Events<CounterAttack>(pair.World), c => c.Target == pair.First && c.Kind == CounterSettings.SecondName);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void The_defender_is_back_in_control_before_any_attacker_can_act_and_without_invulnerability(bool join)
    {
        Pair pair = Won(join: join);
        float won = pair.World.Time;

        // One press: up.
        pair.Fight(0f, 0f, 10f, until: () => pair.Defender.State == ActorState.Active);
        float up = pair.World.Time - won;
        Assert.Equal(ActorState.Active, pair.Defender.State);
        // The press waits for the cadence limit (0.1 s after the winning press), then the getting-up animation of the
        // test player (0.4 s): about half a second, against 1.5 s at least for the attackers.
        Assert.True(up < 0.6f, $"{up}");
        Assert.NotEqual(ActorState.Active, pair.First.State);
        if (join) Assert.NotEqual(ActorState.Active, pair.Second.State);

        // No invulnerability: a blow lands on the defender at once.
        pair.World.Combat.ApplyHit(pair.Defender, new Hit(100f, "blunt", false, 0f, Vector2.UnitX, 0f, null, HitMethod.Melee));
        Assert.False(pair.Defender.IsAlive);
    }

    [Fact]
    public void A_countered_attacker_cannot_engage_again_before_its_time_is_out()
    {
        Pair pair = Won();
        Assert.False(pair.World.Combat.TryExecute(pair.First));
        Steps(pair.World, (int)(3.6f * 120));
        // Its time out (3 s on its knees and the retry delay): it may again (the defender is still on the floor).
        Assert.Equal(ActorState.KnockedDown, pair.Defender.State);
        Assert.True(pair.World.Combat.TryExecute(pair.First));
    }

    [Fact]
    public void With_the_counters_off_the_E0_push_remains()
    {
        Pair pair = Won(configure: s => s.Counters.Enabled = false);
        Assert.Equal(CounterSettings.PushName, Events<CounterAttack>(pair.World).Single().Kind);
        Assert.Equal(ActorState.Stunned, pair.First.State);
        Assert.Equal(0.6f, pair.First.StateTimer, 2);
    }
}

/// <summary>ACTION-03/E1: placeholders replaceable by data mapping.</summary>
public class Action03E1PoseTests
{
    [Fact]
    public void The_mapped_keys_of_a_role_come_first_then_the_usual_ones()
    {
        var pair = new Pair(configuration: DuoSettings.DoubleHold);
        pair.Begin();

        TopDown.Core.Presentation.Pose holder = TopDown.Core.Presentation.ActorPose.Of(pair.Second, pair.World);
        Assert.Equal("struggle.hold", holder.Keys[0]);
        Assert.Contains(holder.Keys, k => k.StartsWith("execute.", StringComparison.Ordinal));

        // Without a mapping: the usual keys only.
        var plain = new Pair(configuration: DuoSettings.DoubleHold, configure: s => s.Animations.Clear());
        plain.Begin();
        Assert.StartsWith("execute.", TopDown.Core.Presentation.ActorPose.Of(plain.Second, plain.World).Keys[0]);
    }

    [Fact]
    public void A_character_on_its_knees_shows_the_pain_keys_first_while_it_lasts()
    {
        var pair = new Pair(join: false);
        pair.Begin();
        pair.Fight(0f, 0f, 8f);

        Assert.Equal("pain.kneel", TopDown.Core.Presentation.ActorPose.Of(pair.First, pair.World).Keys[0]);
        Steps(pair.World, 120 * 4);
        Assert.NotEqual("pain.kneel", TopDown.Core.Presentation.ActorPose.Of(pair.First, pair.World).Keys[0]);
    }
}
