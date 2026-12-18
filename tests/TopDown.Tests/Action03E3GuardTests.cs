using System.Numerics;
using TopDown.Content;
using TopDown.Core.Ground;
using TopDown.Core.Presentation.Impacts;
using TopDown.Core.World;
using static TopDown.Tests.Action03E1Support;
using static TopDown.Tests.Action03E2Support;
using static TopDown.Tests.Action03E3Support;
using static TopDown.Tests.TestContent;

namespace TopDown.Tests;

/// <summary>
/// ACTION-03/E3: finer guards of the presentation, written after the first pass of mutations
/// (docs/review/action-03-e3/mesures/mutations_1_premiere_passe.txt): each closes a way the director could go wrong
/// unseen by the broader tests.
/// </summary>
public class Action03E3GuardTests
{
    private const float Step = 1f / 120f;

    [Fact]
    public void Nothing_is_drawn_at_a_time_before_the_event_even_once_the_sequence_exists()
    {
        (Pair pair, Show show, float at) = Action03E3ReleaseTests.LowBlow();
        Assert.False(show.Director.Of(pair.Defender, at).IsNone);
        Assert.True(show.Director.Of(pair.Defender, at - Step).IsNone);
        Assert.True(show.Director.Of(pair.First, at - Step).IsNone);
    }

    [Fact]
    public void A_pair_thrown_off_at_once_is_struck_towards_the_first_one()
    {
        var pair = new Pair(configuration: DuoSettings.LateralPair, configure: E2(ReversalSettings.Off));
        pair.Begin();
        var show = new Show(pair.World);
        List<CounterAttack> counters = [];
        Fight(pair, show, 0f, 0f, 8f, until: () => counters.Count == 2, each: () => counters = show.Last.OfType<CounterAttack>().ToList());
        Assert.Equal(2, counters.Count);
        Vector2 towards = Vector2.Normalize(counters[0].Target.Position - pair.Defender.Position);
        Vector2 other = Vector2.Normalize(counters[1].Target.Position - pair.Defender.Position);
        Assert.True(Vector2.Dot(towards, other) < 0.5f, "the two attackers stand on different sides");
        // One lunge only, at the first one (the second impact follows, it does not restart the strike).
        Assert.True(Vector2.Dot(Vector2.Normalize(show.Director.Of(pair.Defender, pair.World.Time).Offset), towards) > 0.99f);
    }

    [Fact]
    public void A_later_counter_of_the_same_striker_starts_at_once_with_its_own_strike()
    {
        (Pair pair, Show show, _) = Action03E3ReleaseTests.LowBlow();
        show.Steps(60);
        var director = show.Director;
        director.Observe(pair.World, new CounterAttack(pair.Defender, pair.First, CounterSettings.KneelName));
        director.Update(pair.World);
        Assert.Contains(director.Motions, m => m.Actor == pair.Defender && m.Kind == FxMotion.Strike && m.Start == pair.World.Time);
        Assert.Contains(director.Drain(), c => c.Kind == FxKind.Flash && c.Actor == pair.First);
    }

    [Fact]
    public void A_thrown_body_spins_a_whole_turn_in_the_air()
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
        Assert.True(show.Director.Of(pair.First, at - Step).IsNone, "nothing before the throw");
        // Halfway through the flight the turn is past half a turn (eased out towards one whole turn).
        Assert.True(MathF.Abs(show.Director.Of(pair.First, at + projection.Fall / 2f).Turn) > MathF.PI);
        Assert.InRange(MathF.Abs(show.Director.Of(pair.First, at + projection.Fall - 0.001f).Turn), 1.9f * MathF.PI, 2f * MathF.PI);
    }

    [Fact]
    public void The_counter_of_a_reversal_is_drawn_only_by_the_reversal_itself()
    {
        (Pair pair, Show show, _) = Action03E3ReleaseTests.LowBlow();
        show.Steps(60);
        int before = show.Director.ActiveCount;
        show.Director.Observe(pair.World, new CounterAttack(pair.Defender, pair.First, CounterSettings.ReversalName));
        show.Director.Update(pair.World);
        Assert.Equal(before, show.Director.ActiveCount);
        Assert.Equal(0, show.Director.PendingCount);
    }

    [Fact]
    public void Only_the_attacker_whose_press_the_game_counted_shows_a_try()
    {
        var pair = new Pair(configuration: DuoSettings.LateralPair, configure: E2(ReversalSettings.Off));
        pair.Begin();
        var show = new Show(pair.World);
        var started = new List<(Actor Actor, FxMotion Kind)>();
        Fight(pair, show, 4f, 0f, 0f, seconds: 2f, each: () => started.AddRange(show.Started()));
        Assert.Contains((pair.First, FxMotion.Jab), started);
        Assert.DoesNotContain(started, s => s.Actor == pair.Second);
    }

    [Fact]
    public void Between_presses_the_struggling_bodies_tremble_then_settle()
    {
        var pair = new Pair(join: false, configure: E2(ReversalSettings.Off));
        pair.Begin();
        var show = new Show(pair.World);
        float jab = float.NaN;
        Fight(pair, show, 2f, 0f, 0f, seconds: 2f, until: () => !float.IsNaN(jab), each: () =>
        {
            if (show.Started().Any(s => s.Kind == FxMotion.Jab)) jab = pair.World.Time;
        });
        Assert.False(float.IsNaN(jab));
        RhythmSettings rhythm = show.Director.Charter.Rhythm;
        float after = jab + rhythm.Rise + rhythm.Settle + 0.05f;
        Assert.False(show.Director.Of(pair.First, after).IsNone, "trembling after the try");
        Assert.True(show.Director.Of(pair.First, jab + 0.7f).IsNone, "still once the presses stop");
    }

    [Fact]
    public void Scuffles_and_efforts_keep_their_spacing_at_full_cadence_and_variants_never_repeat_back_to_back()
    {
        var pair = new Pair(configuration: DuoSettings.LateralPair, configure: E2(ReversalSettings.Off));
        pair.Begin();
        var show = new Show(pair.World);
        RhythmSettings rhythm = show.Director.Charter.Rhythm;
        Fight(pair, show, 30f, 30f, 30f, seconds: 6f);
        var sounds = show.Cues.Where(c => c.Cue.Kind == FxKind.Sound).ToList();

        void Spaced(string what, float interval)
        {
            foreach (var group in sounds.Where(s => s.Cue.Sound!.Contains(what)).GroupBy(s => s.Cue.Actor))
            {
                List<float> times = group.Select(s => s.Time).ToList();
                for (int i = 1; i < times.Count; i++) Assert.True(times[i] - times[i - 1] >= interval - 1e-4f, $"{what}: {times[i - 1]} then {times[i]}");
            }
        }

        Assert.Contains(sounds, s => s.Cue.Sound!.Contains("scuffle"));
        Spaced("scuffle", rhythm.ScuffleInterval);
        Spaced("grunt", rhythm.EffortInterval);
        Spaced("strain", rhythm.EffortInterval);

        foreach (string layer in new[] { "scuffle", "grunt", "strain", "breath" })
        {
            List<string> heard = sounds.Select(s => s.Cue.Sound!).Where(s => s.Contains(layer)).ToList();
            for (int i = 1; i < heard.Count; i++) Assert.NotEqual(heard[i - 1], heard[i]);
        }

        Assert.True(sounds.Count(s => s.Cue.Sound!.Contains("scuffle")) >= 6, "enough scuffles to tell");
    }

    [Fact]
    public void Efforts_leave_the_reserve_to_the_impacts()
    {
        var pair = new Pair(configuration: DuoSettings.LateralPair, configure: E2(ReversalSettings.Off));
        pair.Begin();
        ImpactCharter charter = Charter(c =>
        {
            c.Audio.MaxPerWindow = 3;
            c.Audio.Reserve = 2;
        });
        var show = new Show(pair.World, charter);
        Fight(pair, show, 10f, 10f, 10f, seconds: 4f);
        string[] rhythm = ["scuffle", "grunt", "strain", "breath"];
        var efforts = show.Cues.Where(c => c.Cue.Kind == FxKind.Sound && rhythm.Any(r => c.Cue.Sound!.Contains(r))).ToList();
        Assert.NotEmpty(efforts);
        foreach ((float time, _) in efforts)
            Assert.True(efforts.Count(s => s.Time > time - charter.Audio.Window + 1e-4f && s.Time <= time) <= charter.Audio.MaxPerWindow - charter.Audio.Reserve);
    }

    [Fact]
    public void A_hit_a_death_or_the_end_of_a_struggle_cut_at_the_event_before_any_update()
    {
        (Pair pair, Show show, _) = Action03E3ReleaseTests.LowBlow();
        Assert.Contains(show.Director.Motions, m => m.Actor == pair.First);
        show.Director.Observe(pair.World, new ActorHit(pair.First, pair.Second, Vector2.UnitY, HitMethod.Firearm, "bullet", 1f, null));
        Assert.DoesNotContain(show.Director.Motions, m => m.Actor == pair.First);
        Assert.Contains(show.Director.Motions, m => m.Actor == pair.Defender);
        show.Director.Observe(pair.World, new ActorKilled(pair.Defender, pair.Second, Vector2.UnitY, HitMethod.Firearm, "bullet"));
        Assert.DoesNotContain(show.Director.Motions, m => m.Actor == pair.Defender);

        var duel = new Pair(join: false, configure: E2(ReversalSettings.Off));
        duel.Begin();
        var watched = new Show(duel.World);
        Fight(duel, watched, 0f, 0f, 6f, seconds: 1f, until: () => watched.Director.Motions.Any(m => m.Kind == FxMotion.Oppose));
        Assert.NotNull(duel.Struggle);
        watched.Director.Observe(duel.World, new StruggleEnded(duel.First, duel.Defender, StruggleOutcome.AttackerLetGo, 0.5f));
        Assert.DoesNotContain(watched.Director.Motions, m => m.Kind == FxMotion.Oppose);
    }

    [Fact]
    public void A_struggle_gone_or_a_character_dead_stops_its_drawing_even_without_the_event()
    {
        var pair = new Pair(join: false, configure: E2(ReversalSettings.Off));
        pair.Begin();
        var show = new Show(pair.World);
        Fight(pair, show, 0f, 0f, 6f, seconds: 1f, until: () => show.Director.Motions.Any(m => m.Kind == FxMotion.Oppose));
        // Dead while its struggle is still listed (the game removes it at its next step): the push back stops.
        pair.Defender.Kill();
        Assert.NotNull(pair.Struggle);
        show.Director.Update(pair.World);
        Assert.DoesNotContain(show.Director.Motions, m => m.Actor == pair.Defender);

        var duel = new Pair(join: false, configure: E2(ReversalSettings.Off));
        duel.Begin();
        var watched = new Show(duel.World);
        Fight(duel, watched, 0f, 0f, 6f, seconds: 1f, until: () => watched.Director.Motions.Any(m => m.Kind == FxMotion.Oppose));
        // The attacker dies; the game ends the struggle; the director is updated without being shown the events.
        duel.First.Kill();
        duel.World.Step(Dt, new PlayerCommands());
        Assert.Null(duel.Struggle);
        Assert.True(duel.Defender.IsAlive);
        watched.Director.Update(duel.World);
        Assert.DoesNotContain(watched.Director.Motions, m => m.Kind == FxMotion.Oppose);
    }

    [Fact]
    public void The_visual_switch_stops_the_drawing_at_once_and_the_sound_switch_gives_the_older_sound_back()
    {
        (Pair pair, Show show, float at) = Action03E3ReleaseTests.LowBlow();
        Assert.True(show.Director.Covers("counter.projection"));
        show.Director.Visual = false;
        Assert.True(show.Director.Of(pair.Defender, at).IsNone);
        show.Director.Visual = true;
        Assert.False(show.Director.Of(pair.Defender, at).IsNone);
        show.Director.Sound = false;
        Assert.False(show.Director.Covers("counter.projection"));
    }

    [Fact]
    public void The_charters_of_several_packs_are_merged_in_order()
    {
        string root = Path.Combine(Path.GetTempPath(), "pain-a03e3-" + Guid.NewGuid().ToString("N"));
        try
        {
            void Pack(string id, string dependency, string impacts)
            {
                string dir = Path.Combine(root, id);
                Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "manifest.json"),
                    $$"""{ "id": "{{id}}", "name": "{{id}}", "version": "0.0.1", "formatVersion": 1, "dependencies": ["{{dependency}}"] }""");
                File.WriteAllText(Path.Combine(dir, "impacts.json"), impacts);
            }

            Pack("premier", "base", """{ "classes": { "light": { "motion": 0.11 } }, "duoStagger": 0.05 }""");
            Pack("second", "premier", """{ "classes": { "light": { "accent": 0.03 } }, "duoStagger": 0.09 }""");
            ContentDatabase content = ContentLoader.Load(new ContentLoadOptions
            {
                ContentRoot = Path.Combine(RepositoryRoot, "Content"),
                ModsRoot = root,
                EnabledMods = ["premier", "second"],
            });
            ImpactCharter charter = Assert.IsType<ImpactCharter>(content.Impacts);
            Assert.Equal(0.09f, charter.DuoStagger, 4);
            Assert.Equal(0.11f, charter.Classes["light"].Motion, 4);
            Assert.Equal(0.03f, charter.Classes["light"].Accent, 4);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }
}
