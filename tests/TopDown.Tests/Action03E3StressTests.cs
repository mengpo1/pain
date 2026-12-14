using System.Numerics;
using TopDown.Core.Ground;
using TopDown.Core.Presentation.Impacts;
using TopDown.Core.World;
using static TopDown.Tests.Action03E1Support;
using static TopDown.Tests.Action03E2Support;
using static TopDown.Tests.Action03E3Support;
using static TopDown.Tests.TestContent;

namespace TopDown.Tests;

/// <summary>
/// ACTION-03/E3, the porteur's request of 2026-12-14: the player's stress on the floor (heartbeat, red edges, tremor
/// of the whole image). Read from the game, never fed back; deterministic; off without the pack's "stress".
/// </summary>
public class Action03E3StressTests
{
    private static StressSettings Settings() => Charter().Stress;

    /// <summary>The player pinned in a duel, the attacker pressing at <paramref name="attacker"/>/s, the player at <paramref name="player"/>/s.</summary>
    private static (Pair Pair, Show Show, StressMeter Meter, List<float> Beats) Pinned(float attacker, float player, float seconds,
        string? configuration = null)
    {
        var pair = configuration is null ? new Pair(join: false, configure: E2(ReversalSettings.Off)) : new Pair(configuration: configuration, configure: E2(ReversalSettings.Off));
        pair.Begin();
        var show = new Show(pair.World);
        var meter = new StressMeter(Settings());
        var beats = new List<float>();
        Fight(pair, show, attacker, configuration is null ? 0f : attacker, player, seconds: seconds, each: () =>
        {
            meter.Update(pair.World, Dt);
            if (meter.Beat) beats.Add(pair.World.Time);
        });
        return (pair, show, meter, beats);
    }

    [Fact]
    public void Pinned_on_the_floor_the_stress_rises_and_the_heart_beats()
    {
        (Pair pair, _, StressMeter meter, List<float> beats) = Pinned(2f, 1f, 1.5f);
        Assert.NotNull(pair.Struggle);
        Assert.True(meter.Level >= Settings().Pinned - 0.01f, $"{meter.Level}");
        Assert.NotEmpty(beats);
        Assert.True(meter.Vignette(pair.World.Time) > 0f);
        Assert.NotEqual(Vector2.Zero, meter.Tremor(pair.World.Time));
    }

    [Fact]
    public void Losing_the_struggle_quickens_the_heart_and_deepens_the_red()
    {
        // While the struggle lasts: the highest stress reached, and the shortest gap between two beats.
        (float Level, float Gap) Losing(float attacker)
        {
            var pair = new Pair(join: false, configure: E2(ReversalSettings.Off));
            pair.Begin();
            var show = new Show(pair.World);
            var meter = new StressMeter(Settings());
            float most = 0f, gap = float.PositiveInfinity, last = float.NaN;
            Fight(pair, show, attacker, 0f, 0.5f, seconds: 4f, each: () =>
            {
                if (pair.Struggle is null) return;
                meter.Update(pair.World, Dt);
                most = MathF.Max(most, meter.Level);
                if (!meter.Beat) return;
                if (!float.IsNaN(last)) gap = MathF.Min(gap, pair.World.Time - last);
                last = pair.World.Time;
            });
            return (most, gap);
        }

        (float calmLevel, float calmGap) = Losing(1f);
        (float hardLevel, float hardGap) = Losing(6f);
        Assert.True(hardLevel > calmLevel, $"{calmLevel} then {hardLevel}");
        Assert.True(hardGap < calmGap, $"{calmGap} then {hardGap}");
        Assert.InRange(hardGap, Settings().FastBeat - 0.01f, Settings().SlowBeat + 0.01f);
    }

    [Fact]
    public void Against_a_pair_the_stress_takes_the_pair_s_share()
    {
        (Pair pair, _, StressMeter meter, _) = Pinned(1f, 1f, 0.6f, DuoSettings.LateralPair);
        Struggle struggle = Assert.IsType<Struggle>(pair.World.Ground!.StruggleOf(pair.Defender));
        Assert.NotNull(struggle.Assistant);
        StressSettings s = Settings();
        Assert.Equal(s.Pinned + s.Gauge * struggle.Gauge + s.Pair, meter.Target, 3);
    }

    [Fact]
    public void The_red_edges_swell_with_each_beat()
    {
        (Pair pair, _, StressMeter meter, List<float> beats) = Pinned(2f, 1f, 1.5f);
        float beat = beats[^1];
        Assert.True(meter.Vignette(beat) > meter.Vignette(beat + 0.34f) * 1.3f);
    }

    [Fact]
    public void Free_and_on_its_feet_the_player_calms_down_and_the_heart_stops()
    {
        (Pair pair, Show show, StressMeter meter, _) = Pinned(2f, 8f, 3f);
        Assert.Null(pair.Struggle);
        int beats = 0;
        for (int i = 0; i < 120 * 6; i++)
        {
            show.Step();
            meter.Update(pair.World, Dt);
            if (i > 120 * 3 && meter.Beat) beats++;
        }

        // Still lying there at most (no struggle): under the heartbeat's threshold, no beat, no visible tremor.
        Assert.True(meter.Level <= Settings().Down + 1e-3f, $"{meter.Level}");
        Assert.True(meter.Level < Settings().Threshold);
        Assert.Equal(0, beats);
        Assert.True(meter.Tremor(pair.World.Time).Length() < 0.5f, "less than half a pixel");
    }

    [Fact]
    public void A_blow_kicks_the_whole_image_briefly()
    {
        var meter = new StressMeter(Settings());
        meter.Kick(Vector2.UnitX, 1f, 10f);
        Assert.Equal(Settings().Kick, meter.Tremor(10f).Length(), 2);
        Assert.True(meter.Tremor(10.5f).Length() < 0.1f, "gone half a second later");
    }

    [Fact]
    public void Off_the_stress_shows_nothing_and_the_game_is_the_same_with_it()
    {
        var off = new StressMeter(new StressSettings());
        var pair = new Pair(join: false, configure: E2(ReversalSettings.Off));
        pair.Begin();
        off.Kick(Vector2.UnitX, 1f, pair.World.Time);
        Assert.Equal(Vector2.Zero, off.Tremor(pair.World.Time));
        for (int i = 0; i < 120; i++)
        {
            pair.World.Step(Dt, new PlayerCommands());
            off.Update(pair.World, Dt);
            Assert.False(off.Beat);
        }

        Assert.Equal(0f, off.Level);
        Assert.Equal(Vector2.Zero, off.Tremor(pair.World.Time));
        Assert.Equal(0f, off.Vignette(pair.World.Time));

        string Run(bool watched)
        {
            var duel = new Pair(join: false, configure: E2(ReversalSettings.Off));
            duel.Begin();
            var meter = new StressMeter(Settings());
            var trace = new List<string>();
            float a = 1f, d = 1f;
            for (int i = 0; i < 120 * 6; i++)
            {
                var commands = new PlayerCommands();
                if ((a += 3f * Dt) >= 1f) { a -= 1f; duel.Ground.Press(duel.First); }
                if ((d += 4f * Dt) >= 1f) { d -= 1f; commands.StrugglePressed = true; }
                int from = duel.World.Events.Count;
                duel.World.Step(Dt, commands);
                if (watched) meter.Update(duel.World, Dt);
                trace.Add(State(duel.World, from));
            }

            return string.Join("\n", trace);
        }

        Assert.Equal(Run(false), Run(true));
    }

    [Fact]
    public void The_same_game_gives_the_same_heartbeats()
    {
        Assert.Equal(Pinned(3f, 2f, 3f).Beats, Pinned(3f, 2f, 3f).Beats);
    }
}
