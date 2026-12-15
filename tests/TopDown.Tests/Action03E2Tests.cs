using System.Numerics;
using TopDown.Core.Definitions;
using TopDown.Core.Ground;
using TopDown.Core.Presentation;
using TopDown.Core.World;
using static TopDown.Tests.Action03E1Support;
using static TopDown.Tests.Action03E2Support;
using static TopDown.Tests.Action03Support;
using static TopDown.Tests.TestContent;

namespace TopDown.Tests;

/// <summary>ACTION-03/E2 (mengpo1/pain#35), part 1: the double hold is gone from the playable configurations.</summary>
public class Action03E2PairTests
{
    [Theory]
    [InlineData(ExecutionAnimation.Stomp, DuoSettings.LateralPair)]
    [InlineData(ExecutionAnimation.HeadBash, DuoSettings.HoldAndStrike)]
    public void The_double_hold_is_never_chosen_even_when_the_settings_prefer_it(ExecutionAnimation first, string expected)
    {
        var pair = new Pair(first: first, configure: E2(more: s => s.Duo.Prefer = DuoSettings.DoubleHold));

        Assert.Equal(expected, pair.Duo!.Configuration);
    }

    [Fact]
    public void The_double_hold_is_skipped_when_a_test_key_or_a_scene_asks_for_it()
    {
        // The override of the V key / --ground-duo, then a scene's preference: both skipped, the next allowed one is used.
        var keyed = new Pair(join: false, configure: E2());
        keyed.Ground.PreferDuoOverride = DuoSettings.DoubleHold;
        Assert.True(keyed.World.Combat.TryExecute(keyed.Second));
        Assert.Equal(DuoSettings.LateralPair, keyed.Duo!.Configuration);

        var scene = new Pair(configure: E2(more: s => s.Duo.PreferByLevel["test"] = DuoSettings.DoubleHold));
        Assert.Equal(DuoSettings.LateralPair, scene.Duo!.Configuration);
    }

    [Fact]
    public void A_listed_double_hold_from_E1_data_is_skipped_and_the_next_allowed_one_is_used()
    {
        // Old data: the E1 lists still name the double hold first; only "allowed" changed.
        var pair = new Pair(first: ExecutionAnimation.HeadBash, configure: E2(more: s =>
        {
            s.Duo.Configurations["mounted"] = [DuoSettings.DoubleHold, DuoSettings.HoldAndStrike];
            s.Duo.Configurations["lateral"] = [DuoSettings.DoubleHold, DuoSettings.LateralPair];
        }));
        Assert.Equal(DuoSettings.HoldAndStrike, pair.Duo!.Configuration);

        var lateral = new Pair(configure: E2(more: s => s.Duo.Configurations["lateral"] = [DuoSettings.DoubleHold, DuoSettings.LateralPair]));
        Assert.Equal(DuoSettings.LateralPair, lateral.Duo!.Configuration);
    }

    [Fact]
    public void The_E1_comparator_still_forms_a_double_hold()
    {
        // Without "allowed" (E1, and E2's preset "e1"), every known configuration remains possible.
        Assert.Equal(DuoSettings.Known, new DuoSettings().Allowed);
        var pair = new Pair(configuration: DuoSettings.DoubleHold);
        Assert.Equal(DuoSettings.DoubleHold, pair.Duo!.Configuration);
    }

    [Fact]
    public void Against_a_wall_the_pair_still_falls_back_on_hold_and_strike()
    {
        var pair = new Pair(at: new Vector2(7, 1), firstAt: new Vector2(7, 2), secondAt: new Vector2(8.2f, 2.2f), configure: E2());

        Assert.Equal(DuoSettings.HoldAndStrike, pair.Duo!.Configuration);
        Assert.Equal(DuoRole.Holder, pair.Duo.AssistantRole);
        pair.AssertConsistent();
    }

    [Fact]
    public void In_a_corridor_without_any_allowed_place_the_second_waits()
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
            join: false, configure: E2(more: s => s.Duo.Prefer = DuoSettings.DoubleHold));

        Assert.False(pair.World.Combat.TryExecute(pair.Second));
        Assert.Null(pair.Duo);
        Assert.Equal(ActorState.Active, pair.Second.State);
    }

    [Fact]
    public void The_pair_struggles_and_counters_as_in_E1()
    {
        // Same gauge, same counters: only the choice of configuration changed.
        var e1 = new Pair();
        var e2 = new Pair(configure: E2());
        e1.Begin();
        e2.Begin();
        float t1 = e1.Fight(2f, 2f, 6f), t2 = e2.Fight(2f, 2f, 6f);

        Assert.Equal(t1, t2);
        Assert.Equal(e1.Outcome, e2.Outcome);
        Assert.Equal(Events<CounterAttack>(e1.World).Select(c => c.Kind), Events<CounterAttack>(e2.World).Select(c => c.Kind));
        Assert.Empty(Events<Reversed>(e2.World));
    }
}

/// <summary>ACTION-03/E2, part 2: the low blow's feedback (one cue at the event, recovery at the end, no simulated noise).</summary>
public class Action03E2LowBlowTests
{
    /// <summary>The player wins a duel against an attacker beside it: the low blow (kneel).</summary>
    private static Pair LowBlow(Action<GroundSettings>? configure)
    {
        var pair = new Pair(join: false, configure: configure);
        pair.Begin();
        pair.Fight(0f, 0f, 8f);
        Assert.Equal(StruggleOutcome.DefenderBrokeFree, pair.Outcome);
        return pair;
    }

    [Fact]
    public void The_low_blow_is_announced_once_and_its_end_once_three_seconds_later()
    {
        Pair pair = LowBlow(E2());
        CounterAttack kneel = Assert.Single(Events<CounterAttack>(pair.World));
        Assert.Equal(CounterSettings.KneelName, kneel.Kind);
        float at = pair.World.Time;

        Steps(pair.World, (int)(2.9f / Dt));
        Assert.Empty(Events<CounterRecovered>(pair.World));
        Assert.Equal(ActorState.Stunned, pair.First.State);
        Steps(pair.World, (int)(0.2f / Dt));

        CounterRecovered recovered = Assert.Single(Events<CounterRecovered>(pair.World));
        Assert.Same(pair.First, recovered.Actor);
        Assert.Equal(CounterSettings.KneelName, recovered.Kind);
        Assert.NotEqual(ActorState.Stunned, pair.First.State);
        // Still once, however long afterwards.
        Steps(pair.World, 240);
        Assert.Single(Events<CounterRecovered>(pair.World));
        Assert.True(pair.World.Time - at > 3f);
    }

    [Fact]
    public void The_feedback_adds_no_noise_and_changes_nothing_in_the_simulation()
    {
        // E1 and E2 (feedback, recovery phase) run the same duel to the same events, noises included: the sounds of
        // the cue are the presentation's only, the AI hears nothing more.
        Pair e1 = LowBlow(null), e2 = LowBlow(E2(ReversalSettings.Off));
        Steps(e1.World, 480);
        Steps(e2.World, 480);

        string Simulated(GameWorld w) => string.Join("\n", Trace(w).Split('\n').Where(l => !l.StartsWith("recovered")));
        Assert.Equal(Simulated(e1.World), Simulated(e2.World));
        Assert.Equal(Events<NoiseMade>(e1.World).Count(), Events<NoiseMade>(e2.World).Count());
        Assert.Equal(e1.First.Position, e2.First.Position);
        Assert.Equal(e1.First.State, e2.First.State);
        Assert.Equal(e1.Defender.Position, e2.Defender.Position);
    }

    [Fact]
    public void The_last_moments_on_its_knees_show_the_recovery_pose_without_changing_the_time()
    {
        Pair pair = LowBlow(E2());
        GroundSystem ground = pair.Ground;
        Assert.Equal(["pain.kneel"], ground.PoseKeys(pair.First));
        Assert.False(ground.Recovering(pair.First));

        Steps(pair.World, (int)(2.3f / Dt));
        Assert.Equal(["pain.kneel"], ground.PoseKeys(pair.First));
        Assert.False(ground.Recovering(pair.First));
        Steps(pair.World, (int)(0.15f / Dt));
        Assert.True(ground.Recovering(pair.First));
        Assert.Equal(["pain.recover"], ground.PoseKeys(pair.First));
        Assert.Equal(ActorState.Stunned, pair.First.State);
        Assert.Equal(3f, pair.First.Ground!.CounterSeconds);
    }

    [Fact]
    public void A_second_low_blow_on_the_same_attacker_is_announced_again()
    {
        Pair pair = LowBlow(E2());
        Steps(pair.World, (int)(3.2f / Dt));
        Assert.Single(Events<CounterRecovered>(pair.World));

        // It comes back (after its re-engage delay), the player wins again: a second kneel, a second end.
        Steps(pair.World, (int)(1.5f / Dt));
        Assert.True(pair.World.Combat.TryExecute(pair.First));
        for (int i = 0; i < 60 && pair.Struggle is null; i++) pair.World.Step(Dt, default);
        pair.Fight(0f, 0f, 8f);
        Steps(pair.World, (int)(3.2f / Dt));

        Assert.Equal(2, Events<CounterAttack>(pair.World).Count(c => c.Kind == CounterSettings.KneelName));
        Assert.Equal(2, Events<CounterRecovered>(pair.World).Count());
    }

    [Fact]
    public void Without_a_recovery_phase_E1_shows_the_kneeling_pose_to_the_end()
    {
        Pair pair = LowBlow(null);
        Steps(pair.World, (int)(2.9f / Dt));

        Assert.False(pair.Ground.Recovering(pair.First));
        Assert.Equal(["pain.kneel"], pair.Ground.PoseKeys(pair.First));
    }

    [Fact]
    public void The_variants_never_repeat_twice_in_a_row_and_are_all_used()
    {
        var picker = new CuePicker();
        var cue = new FeedbackCueSettings { Impact = ["a", "b", "c"], Voice = ["x", "y", "z"], Recover = ["r1", "r2"], MinInterval = 0.6f };
        var impacts = new List<string>();
        var voices = new List<string>();
        for (int i = 0; i < 300; i++)
        {
            IReadOnlyList<string> ids = picker.Pick("counter.kneel", cue, recover: false, time: i);
            Assert.Equal(2, ids.Count);
            impacts.Add(ids[0]);
            voices.Add(ids[1]);
        }

        for (int i = 1; i < impacts.Count; i++)
        {
            Assert.NotEqual(impacts[i - 1], impacts[i]);
            Assert.NotEqual(voices[i - 1], voices[i]);
        }

        Assert.Equal(["a", "b", "c"], impacts.Distinct().Order());
        Assert.Equal(["x", "y", "z"], voices.Distinct().Order());
        // Spread evenly enough (each variant between a quarter and a half of the picks).
        foreach (string id in new[] { "a", "b", "c" }) Assert.InRange(impacts.Count(v => v == id), 75, 150);
    }

    [Fact]
    public void A_cue_does_not_pile_up_when_several_low_blows_come_close_together()
    {
        var picker = new CuePicker();
        var cue = new FeedbackCueSettings { Impact = ["a", "b"], Voice = ["x"], Recover = ["r"], MinInterval = 0.6f };

        Assert.Equal(2, picker.Pick("counter.kneel", cue, false, 10f).Count);
        Assert.Empty(picker.Pick("counter.kneel", cue, false, 10.3f));
        Assert.Empty(picker.Pick("counter.kneel", cue, false, 10.59f));
        // The recovery has its own gate; another cue too.
        Assert.Equal(["r"], picker.Pick("counter.kneel", cue, true, 10.3f));
        Assert.Equal(2, picker.Pick("counter.other", cue, false, 10.3f).Count);
        Assert.Equal(2, picker.Pick("counter.kneel", cue, false, 10.6f).Count);
        // A single variant plays every time (it cannot avoid itself).
        Assert.Equal("x", picker.Pick("counter.kneel", cue, false, 20f)[1]);
    }

    [Fact]
    public void The_choice_of_variants_is_reproducible_and_reset_with_each_attempt()
    {
        var cue = new FeedbackCueSettings { Impact = ["a", "b", "c"], Voice = ["x", "y", "z"] };
        var one = new CuePicker();
        var two = new CuePicker();
        string Run(CuePicker p) => string.Join(",", Enumerable.Range(0, 20).SelectMany(i => p.Pick("k", cue, false, i)));

        string first = Run(one);
        Assert.Equal(first, Run(two));
        one.Reset();
        Assert.Equal(first, Run(one));
        Assert.Empty(new CuePicker().Pick("k", new FeedbackCueSettings(), false, 0f));
    }

    [Fact]
    public void A_kneeling_pair_member_is_announced_and_the_other_one_too()
    {
        // In a pair, the low blow goes to the leader beside the body, the other one is off balance; each end is announced once.
        var pair = new Pair(configure: E2());
        pair.Begin();
        pair.Fight(2f, 2f, 10f);
        Steps(pair.World, 480);

        Assert.Equal(new[] { CounterSettings.KneelName, CounterSettings.SecondName }.Order(), Events<CounterAttack>(pair.World).Select(c => c.Kind).Order());
        Assert.Equal(2, Events<CounterRecovered>(pair.World).Count());
        Assert.Empty(Events<Reversed>(pair.World));
    }
}

/// <summary>ACTION-03/E2, part 3: the reversal astride (opt-in), its conditions, its fallbacks and its end.</summary>
public class Action03E2ReversalTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void The_winner_of_a_duel_astride_rolls_its_attacker_over_and_a_new_struggle_starts(bool playerDefends)
    {
        // A blow by hand would knock out here: the reversal still leaves the old attacker conscious (it can resist).
        Pair duel = Astride(playerDefends, more: s => s.Causes["melee"] = new DownCauseSettings { KnockedOut = true, Seconds = 2f });
        Struggle first = duel.Begin();
        Assert.Equal(GroundSettings.Mounted, first.Position);
        Actor attacker = duel.First, defender = duel.Defender;

        duel.Fight(0f, 0f, 8f);

        Reversed reversed = Assert.Single(Events<Reversed>(duel.World));
        Assert.Same(defender, reversed.NewAttacker);
        Assert.Same(attacker, reversed.NewDefender);
        Assert.Equal(1, reversed.Chain);
        Assert.Equal(StruggleOutcome.DefenderReversed, Events<StruggleEnded>(duel.World).Last().Outcome);
        Assert.Equal(ActorState.Executing, defender.State);
        Assert.Equal(ActorState.BeingExecuted, attacker.State);
        Assert.Same(defender, attacker.Executioner);
        Assert.True(ExecutionPose.IsAstride(defender.ExecutionAnimation));
        Assert.True(attacker.IsAlive && attacker.Ground!.Conscious);
        Assert.DoesNotContain(Events<CounterAttack>(duel.World), c => c.Kind != CounterSettings.ReversalName);
        duel.AssertConsistent();

        // Once in place, the new struggle: same rules, roles swapped, at the start of a struggle astride.
        for (int i = 0; i < 60 && duel.Ground.StruggleOf(attacker) is null; i++) duel.World.Step(Dt, default);
        Struggle second = Assert.IsType<Struggle>(duel.Ground.StruggleOf(attacker));
        Assert.Same(defender, second.Attacker);
        Assert.Same(attacker, second.Defender);
        Assert.Equal(GroundSettings.Mounted, second.Position);
        Assert.Equal(duel.Ground.Settings.Position(GroundSettings.Mounted).Start, second.StartGauge, 4);
        Assert.Equal(0, second.AttackerPresses + second.DefenderPresses);
        duel.AssertConsistent();
    }

    [Fact]
    public void Anchors_swap_the_old_attacker_lies_where_the_body_was()
    {
        Pair duel = Astride();
        duel.Begin();
        Vector2 floor = duel.Defender.Position;
        float facing = duel.Defender.Facing;
        duel.Fight(0f, 0f, 8f);

        Assert.Equal(floor, duel.First.Position);
        Assert.Equal(facing, duel.First.Facing);
        // The new attacker gets into its place astride on the new victim (the usual execution pose).
        Steps(duel.World, 30);
        Vector2 place = ExecutionPose.For(duel.Defender, duel.First, duel.Defender.ExecutionAnimation, duel.Defender.ExecutionSide).Position;
        Assert.True(Vector2.Distance(place, duel.Defender.Position) < 1f);
    }

    [Fact]
    public void Nobody_dies_of_a_reversal_the_new_defender_can_resist()
    {
        Pair duel = Astride();
        duel.Begin();
        duel.Fight(0f, 0f, 8f);

        // Nobody presses: the gauge stays where it starts, no blow lands.
        Steps(duel.World, 120 * 10);
        Assert.True(duel.First.IsAlive);
        Assert.Empty(Events<ActorKilled>(duel.World));
        Assert.NotNull(duel.Ground.StruggleOf(duel.First));

        // The new defender presses faster: it breaks free.
        float t = Mash(duel.World, 30f, playerRate: 0f, other: duel.First, otherRate: 8f, until: () => duel.Ground.StruggleOf(duel.First) is null);
        Assert.True(t < 30f);
        Assert.True(duel.First.IsAlive && duel.Defender.IsAlive);
    }

    [Fact]
    public void The_new_attacker_can_finish_off_by_the_usual_rules()
    {
        Pair duel = Astride();
        duel.Begin();
        duel.Fight(0f, 0f, 8f);

        Mash(duel.World, 30f, playerRate: 8f, until: () => !duel.First.IsAlive);

        Assert.False(duel.First.IsAlive);
        Assert.Single(Events<ActorKilled>(duel.World));
        Assert.True(duel.Defender.IsAlive);
    }

    [Fact]
    public void The_player_and_the_AI_reverse_by_the_same_rules_and_timings()
    {
        // The player defends against an AI, then the AI (a rival) defends against an AI: same presses, same steps.
        Pair player = Astride(playerDefends: true), ai = Astride(playerDefends: false);
        player.Begin();
        ai.Begin();
        float tp = player.Fight(0f, 0f, 6f), ta = ai.Fight(0f, 0f, 6f);

        Assert.Equal(tp, ta, 2);
        Assert.Single(Events<Reversed>(player.World));
        Assert.Single(Events<Reversed>(ai.World));
        // And the other way round: the player attacks astride, the AI wins and reverses the player.
        GameWorld world = World(new LevelDefinitionBuilder(Room(16, 9), new Vector2(6, 4)).With(Enemy("dummy", 7f, 4f)).Build(),
            Definitions(E2()));
        world.Definitions.Weapons["unarmed"].Execution.Animations = [ExecutionAnimation.HeadBash];
        Actor enemy = world.Actors[1];
        Floor(world, enemy, HitMethod.Thrown, "thrown");
        enemy.Velocity = Vector2.Zero;
        Assert.True(world.Combat.TryExecute(world.Player));
        Mash(world, 2f, until: () => world.Ground!.StruggleOf(enemy) is not null);
        Mash(world, 10f, other: enemy, otherRate: 6f, until: () => Events<Reversed>(world).Any());

        Reversed reversed = Assert.Single(Events<Reversed>(world));
        Assert.Same(enemy, reversed.NewAttacker);
        Assert.Same(world.Player, reversed.NewDefender);
        Assert.Equal(ActorState.BeingExecuted, world.Player.State);
        Assert.True(world.Player.IsAlive);
        AssertConsistent(world);
    }

    [Fact]
    public void Off_by_default_a_win_astride_gives_the_E1_projection()
    {
        Pair e1 = new(first: ExecutionAnimation.HeadBash, join: false), off = Astride(reversal: ReversalSettings.Off);
        foreach (Pair p in new[] { e1, off })
        {
            p.Begin();
            p.Fight(0f, 0f, 8f);
        }

        Assert.Equal(ReversalSettings.Off, new ReversalSettings().Mode);
        Assert.Equal(CounterSettings.ProjectionName, Assert.Single(Events<CounterAttack>(off.World)).Kind);
        Assert.Empty(Events<Reversed>(off.World));
        Assert.Empty(Events<ReversalDeclined>(off.World));
        Assert.Equal(Trace(e1.World), Trace(off.World));
    }

    [Fact]
    public void Counters_off_means_no_reversal_whatever_the_mode()
    {
        Pair duel = Astride(more: s => s.Counters.Enabled = false);
        duel.Begin();
        duel.Fight(0f, 0f, 8f);

        Assert.Equal(ReversalSettings.Off, duel.Ground.ReversalMode);
        Assert.Empty(Events<Reversed>(duel.World));
        Assert.Equal(StruggleOutcome.DefenderBrokeFree, duel.Outcome);
    }

    [Fact]
    public void The_mode_can_come_from_the_scene_or_from_a_test_key()
    {
        Pair scene = Astride(reversal: ReversalSettings.Off, more: s => s.Counters.Reversal.ModeByLevel["test"] = ReversalSettings.Explicit);
        Assert.Equal(ReversalSettings.Explicit, scene.Ground.ReversalMode);
        scene.Ground.ReversalOverride = ReversalSettings.Contextual;
        Assert.Equal(ReversalSettings.Contextual, scene.Ground.ReversalMode);
        scene.Ground.ReversalOverride = "nonsense";
        Assert.Equal(ReversalSettings.Off, scene.Ground.ReversalMode);
    }

    [Fact]
    public void A_set_reversal_start_moves_only_the_struggle_that_follows_a_reversal()
    {
        Pair duel = Astride(more: s => s.Counters.Reversal.Start = 0.7f);
        Struggle first = duel.Begin();
        Assert.Equal(0.5f, first.StartGauge, 4);
        duel.Fight(0f, 0f, 8f);
        Mash(duel.World, 2f, until: () => duel.Ground.StruggleOf(duel.First) is not null);

        Assert.Equal(0.7f, duel.Ground.StruggleOf(duel.First)!.StartGauge, 4);
    }

    [Fact]
    public void A_request_does_not_outlive_the_execution_it_was_made_in()
    {
        // The player asks, then the attacker is knocked off by somebody else: the next execution starts without the request.
        Pair duel = Astride(reversal: ReversalSettings.Explicit);
        duel.Begin();
        duel.World.Step(Dt, new PlayerCommands { PickupOrThrowPressed = true });
        Assert.True(duel.Defender.Ground!.ReversalIntent);
        duel.World.Combat.ApplyHit(duel.First, new Hit(0f, "thrown", false, 0f, Vector2.UnitY, 0f, null, HitMethod.Thrown, null, 0.5f));
        Steps(duel.World, 2);
        Assert.NotEqual(ActorState.BeingExecuted, duel.Defender.State);
        Assert.False(duel.Defender.Ground.ReversalIntent);
    }

    [Fact]
    public void In_explicit_mode_the_player_asks_with_the_throw_key_and_that_press_does_nothing_else()
    {
        // Without asking: the E1 projection.
        Pair silent = Astride(reversal: ReversalSettings.Explicit);
        silent.Begin();
        silent.Fight(0f, 0f, 8f);
        Assert.Empty(Events<Reversed>(silent.World));
        Assert.Equal(CounterSettings.ProjectionName, Events<CounterAttack>(silent.World).Single().Kind);

        // Asking (one press of the throw key while held down): the reversal. Twice: asked, then no longer.
        Pair asked = Astride(reversal: ReversalSettings.Explicit);
        asked.Begin();
        asked.World.Step(Dt, new PlayerCommands { PickupOrThrowPressed = true });
        Assert.True(asked.Defender.Ground!.ReversalIntent);
        asked.Fight(0f, 0f, 8f);
        Assert.Single(Events<Reversed>(asked.World));
        // The key press was taken by the floor rules: no throw, no pick-up came out of it.
        Assert.Empty(Events<WeaponThrown>(asked.World));
        Assert.Empty(Events<WeaponPickedUp>(asked.World));

        Pair twice = Astride(reversal: ReversalSettings.Explicit);
        twice.Begin();
        twice.World.Step(Dt, new PlayerCommands { PickupOrThrowPressed = true });
        twice.World.Step(Dt, new PlayerCommands { PickupOrThrowPressed = true });
        Assert.False(twice.Defender.Ground!.ReversalIntent);
        twice.Fight(0f, 0f, 8f);
        Assert.Empty(Events<Reversed>(twice.World));
    }

    [Theory]
    [InlineData(0f, false)]
    [InlineData(1f, true)]
    public void In_explicit_mode_the_AI_asks_by_its_chance(float chance, bool reverses)
    {
        Pair duel = Astride(playerDefends: false, reversal: ReversalSettings.Explicit, more: s => s.Counters.Reversal.AiChance = chance);
        duel.Begin();
        Assert.Equal(reverses, duel.Defender.Ground!.ReversalIntent);
        duel.Fight(0f, 0f, 8f);

        Assert.Equal(reverses, Events<Reversed>(duel.World).Any());
    }

    [Fact]
    public void A_pair_is_never_reversed_the_E1_counters_apply()
    {
        var pair = new Pair(first: ExecutionAnimation.HeadBash, configure: E2());
        pair.Begin();
        pair.Fight(2f, 2f, 10f);

        Assert.Empty(Events<Reversed>(pair.World));
        Assert.Equal(GroundSystem.BlockPair, Assert.Single(Events<ReversalDeclined>(pair.World)).Reason);
        Assert.Contains(Events<CounterAttack>(pair.World), c => c.Kind == CounterSettings.SecondName);
        pair.AssertConsistent();
    }

    [Fact]
    public void From_beside_the_body_there_is_no_reversal_but_the_low_blow()
    {
        var duel = new Pair(join: false, configure: E2());
        duel.Begin();
        duel.Fight(0f, 0f, 8f);

        Assert.Empty(Events<Reversed>(duel.World));
        Assert.Equal(GroundSystem.BlockPosition, Assert.Single(Events<ReversalDeclined>(duel.World)).Reason);
        Assert.Equal(CounterSettings.KneelName, Events<CounterAttack>(duel.World).Single().Kind);
    }

    [Fact]
    public void A_third_party_close_by_means_no_reversal()
    {
        // The third stands 2.5 tiles away (a gap of 60 units).
        Pair duel = Astride(third: true, more: s => s.Counters.Reversal.ThirdPartyRange = 64f);
        duel.Begin();
        duel.Fight(0f, 0f, 8f);

        Assert.Empty(Events<Reversed>(duel.World));
        Assert.Equal(GroundSystem.BlockThirdParty, Assert.Single(Events<ReversalDeclined>(duel.World)).Reason);
        Assert.Equal(CounterSettings.ProjectionName, Events<CounterAttack>(duel.World).Single().Kind);

        // On the floor, it is no third party.
        Pair floored = Astride(third: true, more: s => s.Counters.Reversal.ThirdPartyRange = 64f);
        Floor(floored.World, floored.Third!, HitMethod.Thrown, "thrown", 30f);
        floored.Begin();
        floored.Fight(0f, 0f, 8f);
        Assert.Single(Events<Reversed>(floored.World));

        // Farther than the range (48 by default), it is a duel again.
        Pair far = Astride(third: true);
        far.Begin();
        far.Fight(0f, 0f, 8f);
        Assert.Single(Events<Reversed>(far.World));
    }

    [Fact]
    public void An_ally_close_by_is_no_third_party()
    {
        DefinitionSet set = Definitions(E2());
        ((Dictionary<string, ActorDefinition>)set.Actors)["ally"] = new ActorDefinition
        {
            Id = "ally", Faction = "player", Health = 100, Radius = 10, Ai = new AiDefinition { Behavior = AiBehavior.Dormant },
        };
        set.Weapons["unarmed"].Execution.Animations = [ExecutionAnimation.HeadBash];
        GameWorld world = World(new LevelDefinitionBuilder(Room(16, 9), new Vector2(7, 4)).With(Enemy("dummy", 7f, 3.2f, facing: 90f), Enemy("ally", 8.3f, 4.6f)).Build(), set);
        world.Player.Facing = 0f;
        Floor(world, world.Player, HitMethod.Thrown, "thrown");
        world.Player.Velocity = Vector2.Zero;
        Assert.True(world.Combat.TryExecute(world.Actors[1]));

        Mash(world, 10f, playerRate: 8f, until: () => Events<StruggleEnded>(world).Any());

        Assert.Single(Events<Reversed>(world));
        Assert.Empty(Events<ReversalDeclined>(world));
    }

    [Fact]
    public void An_attacker_that_cannot_fall_or_is_not_of_a_listed_anatomy_is_not_reversed()
    {
        Pair brute = Astride(attackers: "brute"), e1 = Astride(attackers: "brute", reversal: ReversalSettings.Off);
        foreach (Pair p in new[] { brute, e1 })
        {
            p.Begin();
            p.Fight(0f, 0f, 10f);
        }

        Assert.Empty(Events<Reversed>(brute.World));
        Assert.Equal(GroundSystem.BlockAnatomy, Events<ReversalDeclined>(brute.World).Single().Reason);
        // The E1 counter, exactly.
        Assert.Equal(Events<CounterAttack>(e1.World).Select(c => c.Kind), Events<CounterAttack>(brute.World).Select(c => c.Kind));

        Pair other = Astride(more: s => s.Counters.Reversal.Anatomies = ["quadruped"]);
        other.Begin();
        other.Fight(0f, 0f, 8f);
        Assert.Equal(GroundSystem.BlockAnatomy, Events<ReversalDeclined>(other.World).Single().Reason);
    }

    [Fact]
    public void A_weapon_that_cannot_be_used_astride_means_no_reversal()
    {
        // The defender's only execution blows are from the side: it cannot take the place astride.
        Pair duel = Astride();
        duel.World.Definitions.Weapons["unarmed"].Execution.Against["human"] = new ExecutionVariant { Animations = [ExecutionAnimation.Stomp] };
        duel.Begin();
        duel.Fight(0f, 0f, 8f);

        Assert.Empty(Events<Reversed>(duel.World));
        Assert.Equal(GroundSystem.BlockWeapon, Events<ReversalDeclined>(duel.World).Single().Reason);
    }

    [Fact]
    public void Without_room_to_roll_over_there_is_no_reversal()
    {
        // A corridor one tile high: no room on either side of the body to roll the attacker over.
        string[] corridor =
        [
            "################",
            "################",
            "#..............#",
            "################",
            "################",
        ];
        Pair duel = Astride(map: corridor, at: new Vector2(7, 2), firstAt: new Vector2(6.3f, 2), secondAt: new Vector2(1.5f, 2));
        duel.Begin();
        duel.Fight(0f, 0f, 8f);

        Assert.Empty(Events<Reversed>(duel.World));
        Assert.Equal(GroundSystem.BlockRoom, Events<ReversalDeclined>(duel.World).Single().Reason);
        duel.AssertConsistent();

        // With less room needed, it rolls over.
        Pair narrow = Astride(map: corridor, at: new Vector2(7, 2), firstAt: new Vector2(6.3f, 2), secondAt: new Vector2(1.5f, 2),
            more: s => s.Counters.Reversal.Room = 4f);
        narrow.Begin();
        narrow.Fight(0f, 0f, 8f);
        Assert.Single(Events<Reversed>(narrow.World));
    }

    [Fact]
    public void A_third_reversal_in_a_row_gives_the_E1_counter_the_see_saw_ends()
    {
        Pair duel = Astride();
        duel.Begin();
        // A wins (reversal 1), B wins back (reversal 2), A wins again: chain 3 > 2, projection.
        duel.Fight(0f, 0f, 8f);
        Assert.Single(Events<Reversed>(duel.World));
        Mash(duel.World, 10f, other: duel.First, otherRate: 8f, until: () => Events<Reversed>(duel.World).Count() == 2);
        Assert.Equal(2, Events<Reversed>(duel.World).Last().Chain);
        Assert.Same(duel.First, duel.Defender.Executioner);
        Mash(duel.World, 10f, playerRate: 8f, until: () => duel.Ground.StruggleOf(duel.Defender) is null && duel.Defender.State != ActorState.BeingExecuted);

        Assert.Equal(2, Events<Reversed>(duel.World).Count());
        Assert.Equal(GroundSystem.BlockChain, Events<ReversalDeclined>(duel.World).Single().Reason);
        Assert.Equal(CounterSettings.ProjectionName, Events<CounterAttack>(duel.World).Last().Kind);
        Assert.True(duel.First.IsAlive && duel.Defender.IsAlive);
        duel.AssertConsistent();
    }

    [Fact]
    public void The_chain_starts_again_after_its_window()
    {
        Pair duel = Astride(more: s => s.Counters.Reversal.ChainWindow = 1f);
        duel.Begin();
        duel.Fight(0f, 0f, 8f);
        // The second reversal comes more than 1 s after the first: a new chain.
        Steps(duel.World, 180);
        Mash(duel.World, 10f, other: duel.First, otherRate: 8f, until: () => Events<Reversed>(duel.World).Count() == 2);

        Assert.Equal(1, Events<Reversed>(duel.World).Last().Chain);
    }

    [Fact]
    public void Without_a_limit_the_see_saw_goes_on_as_long_as_each_one_wins()
    {
        Pair duel = Astride(more: s => s.Counters.Reversal.MaxChain = 0);
        duel.Begin();
        duel.Fight(0f, 0f, 8f);
        for (int i = 0; i < 4; i++)
        {
            bool aiTurn = i % 2 == 0;
            int before = Events<Reversed>(duel.World).Count();
            Mash(duel.World, 10f, playerRate: aiTurn ? 0f : 8f, other: duel.First, otherRate: aiTurn ? 8f : 0f,
                until: () => Events<Reversed>(duel.World).Count() > before);
        }

        Assert.Equal(5, Events<Reversed>(duel.World).Count());
        Assert.Equal([1, 2, 3, 4, 5], Events<Reversed>(duel.World).Select(r => r.Chain));
        Assert.Empty(Events<ReversalDeclined>(duel.World));
    }

    [Fact]
    public void No_press_carries_over_from_one_role_to_the_other()
    {
        // The player keeps pressing through the reversal: the presses made before the new struggle starts count
        // for nothing (they are not stored), and the new struggle begins at its start gauge.
        Pair duel = Astride();
        duel.Begin();
        duel.Fight(0f, 0f, 10f);
        int counted = duel.Defender.Ground!.Counted;
        Struggle? next = null;
        Mash(duel.World, 2f, playerRate: 10f, until: () => (next = duel.Ground.StruggleOf(duel.First)) is not null);

        Assert.NotNull(next);
        Assert.Equal(next!.StartGauge, next.Gauge, 4);
        Assert.Equal(0, next.AttackerPresses);
        Assert.Equal(counted, duel.Defender.Ground.Counted);
    }

    [Fact]
    public void Just_after_a_reversal_the_let_go_key_does_not_release_the_new_victim()
    {
        Pair duel = Astride(more: s => s.Struggle.LetGo = LetGoInput.Throw);
        duel.Begin();
        duel.Fight(0f, 0f, 8f);
        Mash(duel.World, 2f, until: () => duel.Ground.StruggleOf(duel.First) is not null);

        // Within the guard (0.4 s after the reversal): ignored. The struggle started after the wind-up (0.1 s).
        duel.World.Step(Dt, new PlayerCommands { PickupOrThrowPressed = true });
        Assert.Equal(ActorState.Executing, duel.Defender.State);
        Steps(duel.World, 60);
        duel.World.Step(Dt, new PlayerCommands { PickupOrThrowPressed = true });
        Assert.NotEqual(ActorState.Executing, duel.Defender.State);
        Assert.Equal(StruggleOutcome.AttackerLetGo, duel.Outcome);
    }

    [Fact]
    public void A_reversal_gives_no_invulnerability_a_third_party_can_still_strike()
    {
        Pair duel = Astride(more: s => s.Counters.Reversal.ThirdPartyRange = 0f, third: true);
        duel.Begin();
        duel.Fight(0f, 0f, 8f);
        Assert.Single(Events<Reversed>(duel.World));

        duel.World.Combat.ApplyHit(duel.Defender, new Hit(0f, "thrown", true, 2f, Vector2.UnitY, 0f, duel.Third, HitMethod.Thrown));
        Steps(duel.World, 2);

        Assert.Equal(ActorState.KnockedDown, duel.Defender.State);
        Assert.NotEqual(ActorState.BeingExecuted, duel.First.State);
        Assert.Null(duel.Ground.StruggleOf(duel.First));
        duel.AssertConsistent();
    }

    [Fact]
    public void A_third_party_killing_the_new_victim_makes_one_death_and_no_orphan_lock()
    {
        Pair duel = Astride(more: s => s.Counters.Reversal.ThirdPartyRange = 0f, third: true);
        duel.Begin();
        duel.Fight(0f, 0f, 8f);
        Mash(duel.World, 2f, until: () => duel.Ground.StruggleOf(duel.First) is not null);

        duel.World.Combat.ApplyHit(duel.First, new Hit(1000f, "bullet", false, 0f, Vector2.UnitY, 0f, duel.Third, HitMethod.Firearm));
        Steps(duel.World, 30);

        Assert.False(duel.First.IsAlive);
        Assert.Single(Events<ActorKilled>(duel.World));
        Assert.NotEqual(ActorState.Executing, duel.Defender.State);
        Assert.Empty(duel.Ground.Struggles);
        duel.AssertConsistent();
    }

    [Fact]
    public void The_reversal_is_deterministic()
    {
        string Run()
        {
            Pair duel = Astride(playerDefends: false, more: s =>
            {
                s.Actors["default"] = new ActorGroundSettings { PressRate = 2f, Reaction = 0.3f };
                s.Actors["rival"] = new ActorGroundSettings { PressRate = 5f };
                s.Ai.Jitter = 0.15f;
            });
            duel.Begin();
            Steps(duel.World, 120 * 20);
            return Trace(duel.World) + $"\n{duel.World.Time} {duel.First.Position} {duel.Defender.Position}";
        }

        string one = Run();
        Assert.Contains("reversed", one);
        Assert.Equal(one, Run());
    }
}
