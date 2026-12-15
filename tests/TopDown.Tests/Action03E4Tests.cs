using System.Numerics;
using System.Text.Json;
using TopDown.Content;
using TopDown.Content.Json;
using TopDown.Core.Definitions;
using TopDown.Core.Ground;
using TopDown.Core.Presentation.Impacts;
using TopDown.Core.World;
using static TopDown.Tests.Action03E1Support;
using static TopDown.Tests.Action03E2Support;
using static TopDown.Tests.Action03E3Support;

namespace TopDown.Tests;

/// <summary>
/// ACTION-03/E4 (mengpo1/pain#43): shorter struggles (the two steps only, symmetric, three presets to compare) and a red
/// that grows toward an imminent faint (presentation only). E3 stays the comparator, value for value and step for step.
/// </summary>
public class Action03E4Tests
{
    private const float Dt = 1f / 120f;

    private static readonly Lazy<ContentDatabase> E4Pack = new(() => Pack4());

    // Our own E3 load: a test of E3 changes a preset of the shared one for a moment (e3-jambe), in parallel.
    private static readonly Lazy<ContentDatabase> E3Pack = new(() => Load("action03", "action03e1", "action03e2", "action03e3"));

    private static ContentDatabase E3() => E3Pack.Value;

    /// <summary>A fresh load of the E4 pack (each test that changes the rules of a load takes its own).</summary>
    internal static ContentDatabase Pack4() => Load("action03", "action03e1", "action03e2", "action03e3", "action03e4");

    private static string Text<T>(T value) => JsonSerializer.Serialize(value, ContentJson.Options);

    private static T Copy<T>(T value) => JsonSerializer.Deserialize<T>(Text(value), ContentJson.Options)!;

    private static GroundSettings WithSteps(GroundSettings settings, float step)
    {
        GroundSettings copy = Copy(settings);
        copy.Struggle.AttackerStep = copy.Struggle.DefenderStep = step;
        return copy;
    }

    private static StressSettings E4Stress() => Copy(E4Pack.Value.Impacts!.Stress);

    private static StressSettings E3Stress() => Copy(E3().Impacts!.Stress);

    // ------------------------------------------------------------------ the pack

    [Fact]
    public void The_E4_pack_loads_without_error_and_adds_no_warning()
    {
        ContentDatabase e4 = E4Pack.Value, e3 = E3();
        Assert.DoesNotContain(e4.Diagnostics.Items, d => d.Severity == Severity.Error);
        var before = e3.Diagnostics.Items.Where(d => d.Severity == Severity.Warning).Select(d => d.ToString()).ToHashSet();
        Assert.All(e4.Diagnostics.Items.Where(d => d.Severity == Severity.Warning), d => Assert.Contains(d.ToString(), before));
    }

    [Fact]
    public void Only_the_two_steps_change_and_they_stay_symmetric()
    {
        GroundSettings e4 = E4Pack.Value.Ground!.Settings, e3 = E3().Ground!.Settings;
        Assert.Equal(0.1f, e3.Struggle.AttackerStep);
        Assert.Equal(e4.Struggle.AttackerStep, e4.Struggle.DefenderStep);
        // INTEGRATION-01/E1 (#48): e4-15 is the default on the integration branch (0.125 on the E4 head 8460f8b).
        Assert.Equal(0.15f, e4.Struggle.AttackerStep);
        Assert.Equal(Text(e3), Text(WithSteps(e4, 0.1f)));
        Assert.Equal(Text(E4Pack.Value.Definitions.Rules), Text(E3().Definitions.Rules));
    }

    [Theory]
    [InlineData("e3", 0.1f)]
    [InlineData("e4-125", 0.125f)]
    [InlineData("e4-15", 0.15f)]
    public void Each_variant_is_E3_with_its_two_steps(string preset, float step)
    {
        GroundSettings variant = E4Pack.Value.Ground!.Preset(preset)!;
        Assert.Equal(step, variant.Struggle.AttackerStep);
        Assert.Equal(step, variant.Struggle.DefenderStep);
        Assert.Equal(Text(WithSteps(E3().Ground!.Settings, step)), Text(variant));
    }

    [Fact]
    public void The_earlier_presets_keep_everything_but_take_the_default_steps()
    {
        ContentDatabase e4 = E4Pack.Value, e3 = E3();
        foreach ((string name, GroundSettings preset) in e3.Ground!.Presets)
            Assert.Equal(Text(WithSteps(preset, e4.Ground!.Settings.Struggle.AttackerStep)), Text(e4.Ground.Preset(name)));
        Assert.Equal(["e3", "e4-125", "e4-15"], e4.Ground!.Presets.Select(p => p.Name).Except(e3.Ground.Presets.Select(p => p.Name)));
    }

    [Fact]
    public void Starts_cap_AI_rates_and_counters_are_E3_s()
    {
        foreach ((string _, GroundSettings s) in E4Pack.Value.Ground!.Presets.Where(p => p.Name is "e3" or "e4-125" or "e4-15").Append(("", E4Pack.Value.Ground.Settings)))
        {
            Assert.Equal(0.3f, s.Position(GroundSettings.Lateral).Start);
            Assert.Equal(0.4f, s.Position(GroundSettings.LateralHold).Start);
            Assert.Equal(0.5f, s.Position(GroundSettings.Mounted).Start);
            Assert.Equal(0.6f, s.Duo.Start);
            Assert.Equal(10f, s.Presses.MaxPerSecond);
            Assert.Equal(2f, s.ValuesOf("thug").PressRate);
            Assert.Equal(Text(E3().Ground!.Settings.Counters), Text(s.Counters));
            Assert.Equal(Text(E3().Ground!.Settings.Fatigue), Text(s.Fatigue));
            Assert.Equal(Text(E3().Ground!.Settings.WeaponForce), Text(s.WeaponForce));
        }
    }

    [Fact]
    public void The_E4_pack_changes_no_definition_no_scene_and_the_charter_only_by_its_red()
    {
        ContentDatabase e4 = E4Pack.Value, e3 = E3();
        foreach ((string id, WeaponDefinition weapon) in e3.Definitions.Weapons) Assert.Equal(Text(weapon), Text(e4.Definitions.Weapons[id]));
        foreach ((string id, ActorDefinition actor) in e3.Definitions.Actors) Assert.Equal(Text(actor), Text(e4.Definitions.Actors[id]));
        foreach ((string id, LevelDefinition level) in e3.Levels) Assert.Equal(Text(level), Text(e4.Levels[id]));
        Assert.Equal(e3.Levels.Count, e4.Levels.Count);
        Assert.Equal(e3.Definitions.Actors.Count, e4.Definitions.Actors.Count);

        // E3's charter has no red of E4; E4's, with its new values set back to the defaults, is E3's.
        Assert.Equal(0f, e3.Impacts!.Stress.Deepen);
        Assert.Equal(0f, e3.Impacts.Stress.Spread);
        Assert.Equal(0f, e3.Impacts.Stress.Veil);
        ImpactCharter charter = Copy(e4.Impacts!);
        var neutral = new StressSettings();
        StressSettings s = charter.Stress;
        (s.DangerFrom, s.DangerPair, s.DangerExecuted, s.DangerRise, s.DangerFall) = (neutral.DangerFrom, neutral.DangerPair, neutral.DangerExecuted, neutral.DangerRise, neutral.DangerFall);
        (s.Deepen, s.Spread, s.Veil, s.VeilFrom, s.VeilColor) = (neutral.Deepen, neutral.Spread, neutral.Veil, neutral.VeilFrom, neutral.VeilColor);
        Assert.Equal(Text(e3.Impacts), Text(charter));
    }

    [Theory]
    [InlineData("""{ "stress": { "veil": 0.8 } }""")]
    [InlineData("""{ "stress": { "spread": 0.9 } }""")]
    [InlineData("""{ "stress": { "deepen": 1.5 } }""")]
    [InlineData("""{ "stress": { "dangerRise": 0 } }""")]
    [InlineData("""{ "stress": { "dangerFall": -1 } }""")]
    [InlineData("""{ "stress": { "dangerFrom": 1 } }""")]
    [InlineData("""{ "stress": { "veilFrom": 1 } }""")]
    [InlineData("""{ "stress": { "dangerPair": 2 } }""")]
    public void A_red_that_would_hide_the_scene_or_jump_is_refused(string impactsJson)
    {
        string root = Path.Combine(Path.GetTempPath(), "pain-a03e4-" + Guid.NewGuid().ToString("N"));
        string pack = Path.Combine(root, "essai");
        Directory.CreateDirectory(pack);
        try
        {
            File.WriteAllText(Path.Combine(pack, "manifest.json"), """{ "id": "essai", "name": "essai", "version": "0.0.1", "formatVersion": 1, "dependencies": ["base"] }""");
            File.WriteAllText(Path.Combine(pack, "impacts.json"), impactsJson);
            ContentDatabase content = ContentLoader.Load(new ContentLoadOptions { ContentRoot = Path.Combine(RepositoryRoot, "Content"), ModsRoot = root, EnabledMods = ["essai"] });
            Assert.Contains(content.Diagnostics.Items, d => d.Severity == Severity.Error && d.ToString().Contains("(stress)"));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    // ------------------------------------------------------------------ identities

    [Theory]
    [InlineData("a03e2_duo", 4f)]
    [InlineData("a03e2_coup_bas", 6f)]
    [InlineData("a03e2_retournement", 8f)]
    [InlineData("a03e2_armes", 3f)]
    public void With_the_E3_preset_the_game_is_E3_s_step_for_step(string scene, float rate)
    {
        ContentDatabase e4 = Pack4(), e3 = Load("action03", "action03e1", "action03e2", "action03e3");
        e4.Definitions.Ground = e4.Ground!.Preset("e3");
        Assert.Equal(Action03E3PackTests.Play(e3, scene, rate, watched: false), Action03E3PackTests.Play(e4, scene, rate, watched: false));
    }

    [Fact]
    public void The_default_steps_do_change_the_game()
    {
        ContentDatabase e4 = Pack4(), e3 = Load("action03", "action03e1", "action03e2", "action03e3");
        Assert.NotEqual(Action03E3PackTests.Play(e3, "a03e2_duo", 4f, watched: false), Action03E3PackTests.Play(e4, "a03e2_duo", 4f, watched: false));
    }

    [Theory]
    [InlineData("a03e2_duo", 4f)]
    [InlineData("a03e2_coup_bas", 0f)]
    [InlineData("a03e2_retournement", 6f)]
    public void The_game_is_the_same_with_or_without_the_red(string scene, float rate)
    {
        ContentDatabase e4 = Pack4();
        var meter = new StressMeter(Copy(e4.Impacts!.Stress));
        float most = 0f;
        string watched = Action03E3PackTests.Play(e4, scene, rate, watched: true, each: show =>
        {
            meter.Update(show.World, Dt);
            most = MathF.Max(most, meter.Veil() + meter.Spread() + meter.Vignette(show.World.Time));
        });
        Assert.Equal(Action03E3PackTests.Play(e4, scene, rate, watched: false), watched);
        Assert.True(most > 0f, "the red was drawn");
    }

    [Fact]
    public void Without_its_red_the_E4_meter_is_E3_s_and_with_it_only_the_red_moves()
    {
        StressSettings e3 = E3Stress(), e4 = E4Stress(), neutral = E4Stress();
        neutral.Deepen = neutral.Spread = neutral.Veil = 0f;
        var duel = new Pair(join: false, configure: E2(ReversalSettings.Off));
        duel.Begin();
        var show = new Show(duel.World);
        StressMeter a = new(e3), b = new(e4), c = new(neutral);
        int red = 0;
        Fight(duel, show, 5f, 0f, 1f, seconds: 6f, each: () =>
        {
            float t = duel.World.Time;
            foreach (StressMeter m in new[] { a, b, c }) m.Update(duel.World, Dt);
            foreach (StressMeter m in new[] { b, c })
            {
                Assert.Equal(a.Level, m.Level);
                Assert.Equal(a.Beat, m.Beat);
                Assert.Equal(a.Tremor(t), m.Tremor(t));
            }

            Assert.Equal(a.Vignette(t), c.Vignette(t));
            Assert.Equal(0f, c.Spread());
            Assert.Equal(0f, c.Veil());
            Assert.Equal(0f, a.Spread());
            Assert.Equal(0f, a.Veil());
            // The player's "stress red" at 0: the E3 edges exactly.
            Assert.Equal(a.Vignette(t), b.Vignette(t, red: 0f));
            Assert.Equal(0f, b.Spread(0f));
            Assert.Equal(0f, b.Veil(0f));
            Assert.True(b.Vignette(t) >= a.Vignette(t));
            if (b.Vignette(t) > a.Vignette(t) + 0.01f) red++;
        });
        Assert.True(red > 0, "losing, E4 deepens the edges");
    }

    // ------------------------------------------------------------------ the red

    /// <summary>The danger the meter settles at with the gauge held at <paramref name="gauge"/> (nobody presses).</summary>
    private static StressMeter Held(float gauge, bool pair, StressSettings? settings = null, float seconds = 3f)
    {
        var duel = pair ? new Pair(configuration: DuoSettings.LateralPair, configure: E2(ReversalSettings.Off)) : new Pair(join: false, configure: E2(ReversalSettings.Off));
        duel.Begin();
        Struggle struggle = Assert.IsType<Struggle>(duel.Struggle);
        if (pair) Assert.NotNull(struggle.Assistant);
        var meter = new StressMeter(settings ?? E4Stress());
        struggle.Gauge = gauge;
        for (int i = 0; i < (int)(seconds / Dt); i++) meter.Update(duel.World, Dt);
        return meter;
    }

    [Fact]
    public void The_red_follows_the_attacker_s_share_of_the_gauge_not_the_time()
    {
        StressSettings s = E4Stress();
        float last = -1f;
        foreach (float gauge in new[] { 0f, 0.2f, 0.4f, 0.5f, 0.7f, 0.9f, 1f })
        {
            StressMeter meter = Held(gauge, pair: false);
            float expected = Math.Clamp((gauge - s.DangerFrom) / (1f - s.DangerFrom), 0f, 1f);
            Assert.Equal(expected, meter.Danger, 3);
            Assert.True(meter.Danger >= last);
            last = meter.Danger;
            // Held longer, nothing more.
            Assert.Equal(meter.Danger, Held(gauge, pair: false, seconds: 8f).Danger, 3);
        }
    }

    [Fact]
    public void Winning_the_struggle_shows_no_red_of_E4()
    {
        StressSettings s = E4Stress();
        foreach (float gauge in new[] { 0f, 0.1f, 0.3f, s.DangerFrom })
        {
            StressMeter meter = Held(gauge, pair: false);
            Assert.Equal(0f, meter.Danger);
            Assert.Equal(0f, meter.Spread());
            Assert.Equal(0f, meter.Veil());
        }

        // Against a pair, the gauge still low: a little, far from the full red.
        Assert.InRange(Held(0.1f, pair: true).Danger, 0.01f, 0.05f);
    }

    [Fact]
    public void A_pair_adds_its_share_of_danger()
    {
        StressSettings s = E4Stress();
        StressMeter alone = Held(0.7f, pair: false), pair = Held(0.7f, pair: true);
        Assert.Equal(alone.Danger + s.DangerPair * 0.7f, pair.Danger, 3);
    }

    [Fact]
    public void The_veil_comes_only_at_high_danger_and_never_hides_the_scene()
    {
        StressSettings s = E4Stress();
        Assert.Equal(0f, Held(0.6f, pair: false).Veil());
        StressMeter worst = Held(1f, pair: true);
        Assert.Equal(1f, worst.Danger);
        Assert.Equal(s.Veil, worst.Veil(), 3);
        Assert.Equal(s.Spread, worst.Spread(), 3);
        Assert.InRange(worst.Veil(), 0.01f, 0.6f);
        Assert.InRange(worst.Spread(), 0.01f, 0.7f);
        // The red at half by the player's setting.
        Assert.Equal(s.Veil / 2f, worst.Veil(0.5f), 3);
        Assert.Equal(s.Spread / 2f, worst.Spread(0.5f), 3);

        // Even pushed to the limits the validator allows, the middle of the picture stays clear and the veil lets it through.
        StressSettings most = E4Stress();
        (most.Veil, most.Spread, most.Deepen) = (5f, 5f, 1f);
        StressMeter pushed = Held(1f, pair: true, most);
        Assert.Equal(0.6f, pushed.Veil());
        Assert.Equal(0.7f, pushed.Spread());
    }

    [Fact]
    public void The_red_rises_and_falls_without_jumps()
    {
        StressSettings s = E4Stress();
        var duel = new Pair(join: false, configure: E2(ReversalSettings.Off));
        duel.Begin();
        Struggle struggle = duel.Struggle!;
        var meter = new StressMeter(s);
        float before = meter.Danger, veil = meter.Veil(), spread = meter.Spread();
        void Steps(float gauge, int count)
        {
            for (int i = 0; i < count; i++)
            {
                struggle.Gauge = gauge;
                meter.Update(duel.World, Dt);
                Assert.True(meter.Danger - before <= s.DangerRise * Dt + 1e-5f, $"rise {before} -> {meter.Danger}");
                Assert.True(before - meter.Danger <= s.DangerFall * Dt + 1e-5f, $"fall {before} -> {meter.Danger}");
                Assert.True(MathF.Abs(meter.Veil() - veil) <= 0.01f && MathF.Abs(meter.Spread() - spread) <= 0.01f);
                (before, veil, spread) = (meter.Danger, meter.Veil(), meter.Spread());
            }
        }

        Steps(1f, 60);
        Assert.InRange(meter.Danger, s.DangerRise * 0.5f - 0.02f, s.DangerRise * 0.5f + 0.02f);
        Steps(1f, 120);
        Assert.Equal(1f, meter.Danger);
        // Winning it back: the red goes, progressively (1 / dangerFall seconds from full).
        Steps(0.1f, 60);
        Assert.InRange(meter.Danger, 1f - s.DangerFall * 0.5f - 0.02f, 1f - s.DangerFall * 0.5f + 0.02f);
        Steps(0.1f, (int)(1f / s.DangerFall / Dt));
        Assert.Equal(0f, meter.Danger);
    }

    [Fact]
    public void Free_dead_or_attacking_the_player_has_no_danger()
    {
        // Free: the struggle won, the danger goes back to 0.
        StressSettings s = E4Stress();
        var duel = new Pair(join: false, configure: E2(ReversalSettings.Off));
        duel.Begin();
        var show = new Show(duel.World);
        var meter = new StressMeter(s);
        Fight(duel, show, 0f, 0f, 8f, seconds: 6f, each: () => meter.Update(duel.World, Dt), until: () => false);
        for (int i = 0; i < 240; i++) { show.Step(); meter.Update(duel.World, Dt); }
        Assert.Null(duel.Ground.StruggleOf(duel.World.Player));
        Assert.Equal(0f, meter.DangerTarget);
        Assert.Equal(0f, meter.Danger);

        // The rival pinned, not the player: nothing.
        var other = new Pair(playerDefends: false, join: false, configure: E2(ReversalSettings.Off));
        other.Begin();
        var watcher = new StressMeter(s);
        other.Struggle!.Gauge = 1f;
        for (int i = 0; i < 120; i++) watcher.Update(other.World, Dt);
        Assert.Equal(0f, watcher.Danger);

        // Dead: the target is 0 (the red fades out).
        StressMeter pinned = Held(1f, pair: false);
        Assert.Equal(1f, pinned.Danger);
        var dead = new Pair(join: false, configure: E2(ReversalSettings.Off));
        dead.Begin();
        dead.World.Player.Kill();
        pinned.Update(dead.World, Dt);
        Assert.Equal(0f, pinned.DangerTarget);
        Assert.True(pinned.Danger < 1f);
    }

    [Fact]
    public void Near_the_final_blow_the_E3_stress_is_untouched_by_the_danger()
    {
        // The gauge held at the end (the danger above the stress level): the heart, the level and the tremor are E3's.
        StressSettings e3 = E3Stress(), e4 = E4Stress();
        // The comparator's danger kept near 0: whatever it shows must not depend on it.
        e3.DangerRise = 1e-6f;
        var duel = new Pair(join: false, configure: E2(ReversalSettings.Off));
        duel.Begin();
        StressMeter a = new(e3), b = new(e4);
        bool above = false;
        for (int i = 0; i < 480; i++)
        {
            duel.Struggle!.Gauge = 1f;
            float t = i * Dt;
            a.Update(duel.World, Dt);
            b.Update(duel.World, Dt);
            Assert.Equal(a.Level, b.Level);
            Assert.Equal(a.Beat, b.Beat);
            Assert.Equal(a.Tremor(t), b.Tremor(t));
            above |= b.Danger > b.Level;
        }

        Assert.True(above, "the danger went above the stress level");
    }

    [Fact]
    public void The_player_finishing_off_an_enemy_has_no_danger()
    {
        ContentDatabase pack = Pack4();
        LevelDefinition level = BodyWidthTests.Copy(pack.Levels["a03e1_lateral"]);
        level.Weapons.Clear();
        level.Actors.Clear();
        level.Player.Position = new Vector2(8f, 5f);
        level.Player.WeaponId = LevelBuilder.NoWeapon;
        level.Actors.Add(new LevelActor { Id = "a0", Definition = "thug", Behavior = AiBehavior.Dormant, WeaponId = "none", Position = new Vector2(8.7f, 4.7f) });
        GameWorld world = GameWorld.Create(level, pack.Definitions, 1);
        Actor thug = world.Actors[1];
        world.Combat.ApplyHit(thug, new Hit(0f, "thrown", true, 2f, Vector2.UnitX, 0f, null, HitMethod.Thrown));
        thug.Velocity = Vector2.Zero;
        world.Step(Dt, new PlayerCommands { InteractPressed = true, AimTarget = thug.Position });
        Struggle? struggle = null;
        for (int i = 0; i < 240 && struggle is null; i++)
        {
            world.Step(Dt, new PlayerCommands { AimTarget = thug.Position });
            struggle = world.Ground!.StruggleOf(thug);
        }

        Assert.NotNull(struggle);
        Assert.True(struggle!.IsAttacker(world.Player));
        var meter = new StressMeter(E4Stress());
        for (int i = 0; i < 240; i++)
        {
            struggle.Gauge = 0.95f;
            meter.Update(world, Dt);
        }

        Assert.Equal(0f, meter.Danger);
    }

    [Fact]
    public void The_red_of_E4_has_no_pulse_of_its_own()
    {
        // The danger held: what E4 adds to the edges is the same at every instant (only E3's part swells with the beats).
        StressSettings e4 = E4Stress(), e3 = E4Stress();
        e3.Deepen = 0f;
        var duel = new Pair(join: false, configure: E2(ReversalSettings.Off));
        duel.Begin();
        duel.Struggle!.Gauge = 0.9f;
        StressMeter a = new(e3), b = new(e4);
        var added = new List<float>();
        for (int i = 0; i < 480; i++)
        {
            duel.Struggle!.Gauge = 0.9f;
            a.Update(duel.World, Dt);
            b.Update(duel.World, Dt);
            if (i >= 360) added.Add(b.Vignette(i * Dt) - a.Vignette(i * Dt));
        }

        Assert.True(added.Max() - added.Min() < 1e-4f, $"{added.Min()}..{added.Max()}");
        Assert.True(added.Min() > 0.1f);
    }

    [Fact]
    public void Off_the_meter_draws_no_red()
    {
        var off = new StressMeter(new StressSettings { Deepen = 1f, Spread = 0.5f, Veil = 0.5f });
        var duel = new Pair(join: false, configure: E2(ReversalSettings.Off));
        duel.Begin();
        duel.Struggle!.Gauge = 1f;
        for (int i = 0; i < 120; i++) off.Update(duel.World, Dt);
        Assert.Equal(0f, off.Danger);
        Assert.Equal(0f, off.Vignette(duel.World.Time));
        Assert.Equal(0f, off.Spread());
        Assert.Equal(0f, off.Veil());
    }

    [Fact]
    public void Under_the_final_blow_the_danger_is_the_executed_one_and_a_reset_clears_it()
    {
        // Without a struggle (the rules' switch), the blow plays out: the player under it, conscious, nothing to contest.
        StressSettings s = E4Stress();
        var duel = new Pair(join: false, configure: E2(ReversalSettings.Off, more: g => g.Struggle.Enabled = false));
        var meter = new StressMeter(s);
        bool executed = false;
        for (int i = 0; i < 240 && !executed; i++)
        {
            duel.World.Step(Dt, new PlayerCommands());
            meter.Update(duel.World, Dt);
            executed = duel.World.Player.State == ActorState.BeingExecuted;
        }

        Assert.True(executed);
        Assert.Equal(s.DangerExecuted, meter.DangerTarget);
        meter.Reset();
        Assert.Equal(0f, meter.Danger);
        Assert.Equal(0f, meter.DangerTarget);
    }

    [Fact]
    public void The_same_game_gives_the_same_red()
    {
        string Run()
        {
            var steps = new List<string>();
            var duel = new Pair(join: false, configure: E2(ReversalSettings.Off));
            duel.Begin();
            var show = new Show(duel.World);
            var meter = new StressMeter(E4Stress());
            Fight(duel, show, 4f, 0f, 2f, seconds: 4f, each: () =>
            {
                meter.Update(duel.World, Dt);
                steps.Add($"{meter.Danger:R} {meter.Veil():R} {meter.Spread():R} {meter.Vignette(duel.World.Time):R}");
            });
            return string.Join("\n", steps);
        }

        Assert.Equal(Run(), Run());
    }
}
