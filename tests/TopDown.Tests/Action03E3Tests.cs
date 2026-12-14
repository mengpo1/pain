using System.Numerics;
using TopDown.Core.Definitions;
using TopDown.Core.Ground;
using TopDown.Core.Presentation.Impacts;
using TopDown.Core.World;
using static TopDown.Tests.Action03E1Support;
using static TopDown.Tests.Action03E2Support;
using static TopDown.Tests.Action03E3Support;
using static TopDown.Tests.TestContent;

namespace TopDown.Tests;

/// <summary>
/// ACTION-03/E3 (docs/review/action-03-e3): the releases drawn as short sequences, started by the event that decides
/// them and never before, held a few hundredths at the contact while the game goes on, and cut at once.
/// </summary>
public class Action03E3ReleaseTests
{
    private const float Step = 1f / 120f;

    /// <summary>The player wins a duel against an attacker beside it (the low blow), watched step by step.</summary>
    internal static (Pair Pair, Show Show, float At) LowBlow(ImpactCharter? charter = null, Action<GroundSettings>? more = null)
    {
        var pair = new Pair(join: false, configure: E2(ReversalSettings.Off, more));
        pair.Begin();
        var show = new Show(pair.World, charter);
        float at = float.NaN;
        Fight(pair, show, 0f, 0f, 8f, until: () => !float.IsNaN(at), each: () =>
        {
            if (show.Last.OfType<CounterAttack>().Any()) at = pair.World.Time;
        });
        Assert.False(float.IsNaN(at), "the defender won");
        return (pair, show, at);
    }

    [Fact]
    public void The_low_blow_strikes_recoils_and_holds_from_the_step_that_decides_it()
    {
        (Pair pair, Show show, float at) = LowBlow();
        ImpactClass counter = show.Director.Charter.Classes[ImpactCharter.Counter];
        Assert.Equal(CounterSettings.KneelName, Assert.Single(pair.World.Events.OfType<CounterAttack>()).Kind);
        Assert.Contains((pair.Defender, FxMotion.Strike), show.Started());
        Assert.Contains((pair.First, FxMotion.Kneel), show.Started());

        // Drawn at the very step of the event (no delay), at full reach and full recoil until the end of the accent.
        ActorFx strike = show.Director.Of(pair.Defender, at), recoil = show.Director.Of(pair.First, at);
        Assert.Equal(counter.Lunge, strike.Offset.Length(), 3);
        Assert.Equal(counter.Recoil, recoil.Offset.Length(), 3);
        Vector2 towards = Vector2.Normalize(pair.First.Position - pair.Defender.Position);
        Assert.True(Vector2.Dot(Vector2.Normalize(strike.Offset), towards) > 0.99f, "the strike goes at the attacker");
        Assert.True(Vector2.Dot(Vector2.Normalize(recoil.Offset), towards) > 0.99f, "the attacker is pushed back");
        Assert.Equal(counter.Lunge, show.Director.Of(pair.Defender, at + counter.Accent - 0.001f).Offset.Length(), 3);
        float half = show.Director.Of(pair.Defender, at + counter.Accent + counter.Motion / 2f).Offset.Length();
        Assert.InRange(half, 0.1f, counter.Lunge - 0.1f);

        show.Steps((int)MathF.Ceiling((counter.Accent + counter.Motion) / Step) + 1);
        Assert.True(show.Director.Of(pair.Defender, pair.World.Time).IsNone);
        Assert.True(show.Director.Of(pair.First, pair.World.Time).IsNone);
    }

    [Fact]
    public void Nothing_of_the_release_is_drawn_before_the_simulation_decides_it()
    {
        var pair = new Pair(join: false, configure: E2(ReversalSettings.Off));
        pair.Begin();
        var show = new Show(pair.World);
        bool decided = false;
        Fight(pair, show, 0f, 0f, 8f, until: () => decided, each: () =>
        {
            decided = show.Last.OfType<CounterAttack>().Any();
            if (decided) return;
            Assert.DoesNotContain(show.Director.Motions, m => m.Kind is not (FxMotion.Jab or FxMotion.Hold or FxMotion.Oppose));
        });
        Assert.True(decided);
    }

    [Fact]
    public void The_knees_hit_the_floor_once_at_the_fall_and_the_E2_cue_keeps_the_blow_and_the_voice()
    {
        (Pair pair, Show show, float at) = LowBlow();
        show.Steps(120);
        var knees = show.Sounds("sound.a03e3.knees").ToList();
        (float time, FxCue cue) = Assert.Single(knees);
        Assert.Equal(at + show.Director.Charter.Classes[ImpactCharter.Counter].Fall, time, 2);
        Assert.Same(pair.First, cue.Actor);
        // The E2 cue (ground.json "feedback") is the screen's: the charter plays no blow and no voice of its own.
        Assert.Empty(show.Sounds("sound.a03e3.hit_"));
        Assert.Empty(show.Sounds("sound.a03e3.oof"));
        Assert.Single(show.Of(FxKind.Flash, pair.First), c => c.Time == at);
    }

    [Fact]
    public void Without_the_E2_cue_the_charter_plays_the_blow_and_then_the_voice()
    {
        (Pair pair, Show show, float at) = LowBlow(more: s => s.Feedback.Clear());
        show.Steps(60);
        (float hit, _) = Assert.Single(show.Sounds("sound.a03e3.hit_heavy"));
        (float voice, _) = Assert.Single(show.Sounds("sound.a03e3.oof"));
        Assert.Equal(at, hit);
        Assert.Equal(at + show.Director.Charter.Audio.VoiceDelay, voice, 2);
    }

    [Fact]
    public void A_projection_flies_turning_lands_heavily_and_ends_as_the_game_lays_it()
    {
        Pair pair = Astride(reversal: ReversalSettings.Off);
        pair.Begin();
        var show = new Show(pair.World);
        float at = float.NaN;
        Fight(pair, show, 0f, 0f, 8f, until: () => !float.IsNaN(at), each: () =>
        {
            if (show.Last.OfType<CounterAttack>().Any(c => c.Kind == CounterSettings.ProjectionName)) at = pair.World.Time;
        });
        Assert.False(float.IsNaN(at), "projection");
        ImpactClass projection = show.Director.Charter.Classes[ImpactCharter.Projection];
        Assert.Contains((pair.First, FxMotion.Fly), show.Started());

        ActorFx flight = show.Director.Of(pair.First, at + projection.Fall / 2f);
        Assert.NotEqual(0f, flight.Turn);
        Assert.True(flight.Scale > 1.05f, "lifted in the air");
        ActorFx landed = show.Director.Of(pair.First, at + projection.Fall + 0.001f);
        Assert.Equal(0f, landed.Turn);
        Assert.True(landed.Scale < 1f, "flattened when it lands");

        show.Steps(80);
        Assert.Single(show.Sounds("sound.a03e3.whoosh"), c => c.Time == at);
        (float fall, _) = Assert.Single(show.Sounds("sound.a03e3.fall"));
        Assert.Equal(at + projection.Fall, fall, 2);
        Assert.Single(show.Of(FxKind.Dust, pair.First));
        // The player is in it: a jolt at the blow, a smaller one at the landing.
        Assert.Equal(2, show.Of(FxKind.Shake, pair.First).Count());
        Assert.True(show.Director.Of(pair.First, pair.World.Time).IsNone);
    }

    [Fact]
    public void A_leg_hurt_for_good_collapses_with_its_own_blow_its_voice_and_its_fall()
    {
        (Pair pair, Show show, float at) = LowBlow(more: s => s.Counters.Leg.Chance = 1f);
        Assert.Equal(CounterSettings.LegName, Assert.Single(pair.World.Events.OfType<CounterAttack>()).Kind);
        Assert.Contains((pair.First, FxMotion.Collapse), show.Started());
        ImpactClass heavy = show.Director.Charter.Classes[ImpactCharter.Heavy];
        Assert.True(show.Director.Of(pair.First, at + heavy.Fall).Scale < 1f, "it gives way");
        show.Steps(60);
        Assert.Equal(at, Assert.Single(show.Sounds("sound.a03e3.leg")).Time);
        Assert.Equal(at + show.Director.Charter.Audio.VoiceDelay, Assert.Single(show.Sounds("sound.a03e2.pain")).Time, 2);
        Assert.Equal(at + heavy.Fall, Assert.Single(show.Sounds("sound.a03e3.fall")).Time, 2);
        Assert.Empty(show.Sounds("sound.a03e3.hit_"));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void A_reversal_rolls_both_from_the_other_s_place_to_their_own_the_same_for_player_and_AI(bool playerDefends)
    {
        Pair pair = Astride(playerDefends);
        pair.Begin();
        var show = new Show(pair.World);
        Reversed? reversed = null;
        Fight(pair, show, 0f, 0f, 8f, until: () => reversed is not null, each: () => reversed = show.Last.OfType<Reversed>().FirstOrDefault());
        Assert.NotNull(reversed);
        float at = pair.World.Time;
        Actor winner = reversed.NewAttacker, loser = reversed.NewDefender;
        ImpactClass roll = show.Director.Charter.Classes[ImpactCharter.Reversal];
        Assert.Contains((winner, FxMotion.Roll), show.Started());
        Assert.Contains((loser, FxMotion.Roll), show.Started());

        // The game swapped them at once: drawn where the other one is, then gliding to its own place.
        ActorFx w = show.Director.Of(winner, at), l = show.Director.Of(loser, at);
        Assert.Equal(loser.Position - winner.Position, w.Offset);
        Assert.Equal(winner.Position - loser.Position, l.Offset);
        Assert.Equal(MathF.PI * roll.Spin, MathF.Abs(l.Turn), 3);
        Assert.Equal(0f, w.Turn);

        show.Steps((int)MathF.Ceiling(roll.Motion / Step) + 1);
        Assert.True(show.Director.Of(winner, pair.World.Time).IsNone);
        Assert.True(show.Director.Of(loser, pair.World.Time).IsNone);
        show.Steps(30);
        Assert.Equal(at, Assert.Single(show.Sounds("sound.a03e3.roll")).Time);
        Assert.Equal(at + roll.Fall, Assert.Single(show.Sounds("sound.a03e3.fall")).Time, 2);
    }

    [Fact]
    public void A_pair_thrown_off_at_once_gets_two_distinct_impacts_close_together()
    {
        var pair = new Pair(configuration: DuoSettings.LateralPair, configure: E2(ReversalSettings.Off));
        pair.Begin();
        var show = new Show(pair.World);
        float at = float.NaN;
        Fight(pair, show, 0f, 0f, 8f, until: () => !float.IsNaN(at), each: () =>
        {
            if (show.Last.OfType<CounterAttack>().Count() == 2) at = pair.World.Time;
        });
        Assert.False(float.IsNaN(at), "both thrown off at once");
        List<CounterAttack> counters = show.Last.OfType<CounterAttack>().ToList();
        // Both react from the same step (they move in the game at once)...
        Assert.Contains(show.Started(), s => s.Actor == counters[0].Target);
        Assert.Contains(show.Started(), s => s.Actor == counters[1].Target);
        // ... a single strike of the defender, and the second impact a little later.
        Assert.Single(show.Started(), s => s.Kind == FxMotion.Strike);
        show.Steps(30);
        float first = Assert.Single(show.Of(FxKind.Flash, counters[0].Target)).Time;
        float second = Assert.Single(show.Of(FxKind.Flash, counters[1].Target)).Time;
        Assert.Equal(at, first);
        // At the first step from the stagger on (steps of 1/120 s).
        Assert.InRange(second - at, show.Director.Charter.DuoStagger - 1e-4f, show.Director.Charter.DuoStagger + Step);
    }
}

/// <summary>ACTION-03/E3: the rhythm of a struggle follows the presses the game counts, and only them.</summary>
public class Action03E3RhythmTests
{
    [Fact]
    public void Each_counted_press_shows_one_try_or_one_push_back_and_a_lost_press_shows_nothing()
    {
        var pair = new Pair(join: false, configure: E2(ReversalSettings.Off));
        pair.Begin();
        var show = new Show(pair.World);
        int opposes = 0, jabs = 0, counted = 0, attackerCounted = 0;
        // The player presses at every step (far over the cadence limit): most presses are lost.
        Fight(pair, show, 3f, 0f, 0f, seconds: 1.5f, everyStep: true, each: () =>
        {
            StruggleExchange? exchange = show.Last.OfType<StruggleExchange>().SingleOrDefault();
            // The press that decides the struggle shows the release instead (its own sequence).
            if (show.Last.OfType<StruggleEnded>().Any()) return;
            counted += exchange is { DefenderPressed: true } ? 1 : 0;
            attackerCounted += exchange is { AttackerPressed: true } ? 1 : 0;
            opposes += show.Started().Count(s => s.Kind == FxMotion.Oppose && s.Actor == pair.Defender);
            jabs += show.Started().Count(s => s.Kind == FxMotion.Jab && s.Actor == pair.First);
        });
        Assert.True(counted >= 2);
        Assert.Equal(counted, opposes);
        Assert.Equal(attackerCounted, jabs);
        Assert.True(pair.Defender.Ground!.Lost > counted, "presses were lost, and showed nothing");
    }

    [Fact]
    public void The_try_is_stronger_when_the_presses_come_faster()
    {
        float Peak(float rate)
        {
            var pair = new Pair(join: false, configure: E2(ReversalSettings.Off));
            pair.Begin();
            var show = new Show(pair.World, Charter(c => c.Rhythm.Tremble = 0f));
            float peak = 0f;
            int jabs = 0;
            // The reach of the third try (the rate is known from the second press on).
            Fight(pair, show, rate, 0f, 0f, seconds: 2f, until: () => jabs == 3, each: () =>
            {
                foreach (var started in show.Started().Where(s => s.Kind == FxMotion.Jab))
                {
                    jabs++;
                    peak = show.Director.Of(started.Actor, pair.World.Time + show.Director.Charter.Rhythm.Rise).Offset.Length();
                }
            });
            Assert.Equal(3, jabs);
            return peak;
        }

        float slow = Peak(2f), fast = Peak(7f);
        Assert.True(slow > 0f);
        Assert.True(fast > slow * 1.5f, $"{slow} then {fast}");
        Assert.True(fast <= Charter().Rhythm.Jab + 1e-4f);
    }

    [Fact]
    public void In_hold_and_strike_the_holder_heaves_and_the_striker_tries_a_blow()
    {
        var pair = new Pair(configuration: DuoSettings.HoldAndStrike, configure: E2(ReversalSettings.Off));
        pair.Begin();
        Duo duo = Assert.IsType<Duo>(pair.Duo);
        Actor holder = duo.RoleOf(duo.Leader) == DuoRole.Holder ? duo.Leader : duo.Assistant;
        Actor striker = duo.Other(holder);
        var show = new Show(pair.World);
        var kinds = new HashSet<(Actor, FxMotion)>();
        Fight(pair, show, 3f, 3f, 0f, seconds: 1f, each: () => kinds.UnionWith(show.Started()));
        Assert.Contains((holder, FxMotion.Hold), kinds);
        Assert.Contains((striker, FxMotion.Jab), kinds);
        Assert.DoesNotContain((holder, FxMotion.Jab), kinds);
    }

    [Fact]
    public void The_sounds_of_a_struggle_at_full_cadence_stay_under_the_ceiling_and_never_queue()
    {
        var pair = new Pair(configuration: DuoSettings.LateralPair, configure: E2(ReversalSettings.Off));
        pair.Begin();
        var show = new Show(pair.World);
        ImpactAudioBudget budget = show.Director.Charter.Audio;
        // Everybody at the cadence ceiling as long as the struggle lasts.
        Fight(pair, show, 30f, 30f, 30f, seconds: 6f);
        show.Steps(240);
        Assert.True(show.Director.Stats.Requested > 0);
        Assert.InRange(show.Director.Stats.MostInWindow, 1, budget.MaxPerWindow);
        Assert.True(show.MostPending <= 8, $"{show.MostPending} cues waiting at most");
        var sounds = show.Cues.Where(c => c.Cue.Kind == FxKind.Sound).ToList();
        foreach ((float time, _) in sounds)
        {
            Assert.True(sounds.Count(s => s.Time > time - budget.Window + 1e-4f && s.Time <= time) <= budget.MaxPerWindow);
        }

        // The same grunt never twice in a row.
        List<string> grunts = sounds.Select(s => s.Cue.Sound!).Where(s => s.Contains("grunt")).ToList();
        for (int i = 1; i < grunts.Count; i++) Assert.NotEqual(grunts[i - 1], grunts[i]);
    }
}

/// <summary>ACTION-03/E3: a sequence stops at once when its character dies, is hit by somebody else or changes state.</summary>
public class Action03E3InterruptionTests
{
    [Fact]
    public void A_shot_from_a_third_party_cuts_the_reaction_and_its_cues_at_once()
    {
        (Pair pair, Show show, float at) = Action03E3ReleaseTests.LowBlow();
        Assert.True(show.Director.PendingCount > 0, "the knees are still to come");
        pair.World.Combat.ApplyHit(pair.First, new Hit(5f, "bullet", false, 0f, Vector2.UnitY, 0f, pair.Second, HitMethod.Firearm));
        show.Step();
        Assert.True(show.Director.Of(pair.First, pair.World.Time).IsNone);
        Assert.DoesNotContain(show.Director.Motions, m => m.Actor == pair.First);
        show.Steps(60);
        Assert.Empty(show.Sounds("sound.a03e3.knees"));
        Assert.True(show.Director.Stats.Cancelled > 0);
    }

    [Fact]
    public void A_death_cuts_everything_drawn_on_the_dead()
    {
        (Pair pair, Show show, _) = Action03E3ReleaseTests.LowBlow();
        pair.World.Combat.ApplyHit(pair.Defender, new Hit(1000f, "bullet", false, 0f, Vector2.UnitY, 0f, pair.Second, HitMethod.Firearm));
        show.Step();
        Assert.False(pair.Defender.IsAlive);
        Assert.True(show.Director.Of(pair.Defender, pair.World.Time).IsNone);
    }

    [Fact]
    public void A_struggle_that_ends_takes_its_rhythm_with_it()
    {
        var pair = new Pair(join: false, configure: E2(ReversalSettings.Off));
        pair.Begin();
        var show = new Show(pair.World);
        Fight(pair, show, 0f, 0f, 6f, seconds: 1f, until: () => show.Director.Motions.Any(m => m.Kind == FxMotion.Oppose));
        Assert.Contains(show.Director.Motions, m => m.Kind == FxMotion.Oppose);
        // The attacker is shot dead: released, the defender's push back stops with the struggle.
        pair.World.Combat.ApplyHit(pair.First, new Hit(1000f, "bullet", false, 0f, Vector2.UnitY, 0f, null, HitMethod.Firearm));
        show.Step();
        Assert.Null(pair.Struggle);
        Assert.DoesNotContain(show.Director.Motions, m => m.Kind is FxMotion.Oppose or FxMotion.Jab);
        Assert.True(show.Director.Of(pair.Defender, pair.World.Time + 0.3f).IsNone, "no tremble either");
    }

    [Fact]
    public void A_character_that_changes_state_is_drawn_where_it_is_at_once()
    {
        (Pair pair, Show show, float at) = Action03E3ReleaseTests.LowBlow();
        ImpactClass counter = show.Director.Charter.Classes[ImpactCharter.Counter];
        ActorState before = pair.Defender.State;
        // The player keeps pressing: free, it gets up, and the strike it was drawn in stops with the change.
        for (int i = 0; i < 20 && pair.Defender.State == before; i++) show.Step(new PlayerCommands { StrugglePressed = true });
        Assert.NotEqual(before, pair.Defender.State);
        Assert.True(pair.World.Time < at + counter.Accent + counter.Motion, "still within the strike");
        Assert.DoesNotContain(show.Director.Motions, m => m.Actor == pair.Defender);
        Assert.True(show.Director.Of(pair.Defender, pair.World.Time).IsNone);
    }
}

/// <summary>ACTION-03/E3: the presentation never touches the game; its accents can be turned off.</summary>
public class Action03E3IsolationTests
{
    [Fact]
    public void The_same_duel_runs_step_for_step_the_same_with_or_without_the_director_whatever_its_seed()
    {
        string Run(int? seed)
        {
            Pair pair = Astride();
            pair.Begin();
            var show = new Show(pair.World, seed: seed ?? 0);
            var trace = new List<string>();
            float a = 1f, d = 1f;
            for (int i = 0; i < 120 * 12; i++)
            {
                var commands = new PlayerCommands();
                if ((a += 4f * Dt) >= 1f) { a -= 1f; pair.Ground.Press(pair.First); }
                if ((d += 6f * Dt) >= 1f) { d -= 1f; commands.StrugglePressed = true; }
                int from = pair.World.Events.Count;
                if (seed is null) pair.World.Step(Dt, commands);
                else show.Step(commands);
                trace.Add(State(pair.World, from));
            }

            return string.Join("\n", trace);
        }

        string without = Run(null);
        Assert.Contains("Reversed", without);
        Assert.Equal(without, Run(41));
        Assert.Equal(without, Run(7));
    }

    [Fact]
    public void The_same_inputs_give_the_same_sequences_and_sounds()
    {
        string Cues()
        {
            (_, Show show, _) = Action03E3ReleaseTests.LowBlow(more: s => s.Feedback.Clear());
            show.Steps(120);
            return string.Join("\n", show.Cues.Select(c => $"{c.Time:R} {c.Cue.Kind} {c.Cue.Sound} {c.Cue.Actor.Id}"));
        }

        Assert.Equal(Cues(), Cues());
    }

    [Fact]
    public void Visual_accents_and_sounds_turn_off_separately_and_a_disabled_charter_does_nothing()
    {
        (Pair pair, Show show, float at) = Action03E3ReleaseTests.LowBlow(Charter());
        Assert.False(show.Director.Of(pair.Defender, at).IsNone);

        (Pair quiet, Show silent, float at2) = LowBlowWith(d => d.Sound = false);
        Assert.False(silent.Director.Of(quiet.Defender, at2).IsNone);
        silent.Steps(60);
        Assert.DoesNotContain(silent.Cues, c => c.Cue.Kind == FxKind.Sound);
        Assert.Contains(silent.Cues, c => c.Cue.Kind == FxKind.Flash);

        (Pair still, Show blind, float at3) = LowBlowWith(d => d.Visual = false);
        blind.Steps(60);
        Assert.True(blind.Director.Of(still.Defender, at3).IsNone);
        Assert.DoesNotContain(blind.Cues, c => c.Cue.Kind is FxKind.Shake or FxKind.Dust or FxKind.Flash);
        Assert.Contains(blind.Cues, c => c.Cue.Kind == FxKind.Sound);

        (Pair none, Show off, float at4) = Action03E3ReleaseTests.LowBlow(Charter(c => c.Enabled = false));
        off.Steps(60);
        Assert.Empty(off.Cues);
        Assert.Equal(0, off.Director.ActiveCount);
        Assert.True(off.Director.Of(none.Defender, at4).IsNone);
        Assert.False(off.Director.Covers("counter.projection"));
    }

    private static (Pair, Show, float) LowBlowWith(Action<ImpactDirector> set)
    {
        var pair = new Pair(join: false, configure: E2(ReversalSettings.Off));
        pair.Begin();
        var show = new Show(pair.World);
        set(show.Director);
        float at = float.NaN;
        Fight(pair, show, 0f, 0f, 8f, until: () => !float.IsNaN(at), each: () =>
        {
            if (show.Last.OfType<CounterAttack>().Any()) at = pair.World.Time;
        });
        return (pair, show, at);
    }

    [Fact]
    public void The_contact_curve_holds_for_the_accent_then_settles_over_the_motion()
    {
        var c = new ImpactClass { Accent = 0.03f, Motion = 0.12f };
        Assert.Equal(0f, ImpactDirector.Hit(c, -0.001f));
        Assert.Equal(1f, ImpactDirector.Hit(c, 0f));
        Assert.Equal(1f, ImpactDirector.Hit(c, 0.03f));
        Assert.Equal(0.5f, ImpactDirector.Hit(c, 0.09f), 3);
        Assert.Equal(0f, ImpactDirector.Hit(c, 0.15f), 3);
    }

    [Fact]
    public void A_class_without_a_sound_borrows_its_fallback_s_and_a_cycle_ends()
    {
        ImpactCharter charter = Charter(c =>
        {
            c.Classes["a"] = new ImpactClass { Fallback = "b" };
            c.Classes["b"] = new ImpactClass { Fallback = "a", Sounds = new CueSounds { Impact = ["x"] } };
            c.Events["counter.push"] = new ImpactEvent { Class = "a" };
        });
        Assert.Equal(2, charter.Chain("counter.push").Count);
        Assert.True(new ImpactDirector(charter).Covers("counter.push"));
        Assert.Empty(charter.Chain("counter.unknown"));
        Assert.True(new ImpactDirector(charter).Covers("counter.projection"), "the projection borrows heavy's blow");
        // The low blow's class borrows heavy's blow too; the screen asks only when there is no E2 cue.
        Assert.True(new ImpactDirector(charter).Covers("counter.kneel"));
    }
}
