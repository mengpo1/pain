using System.Numerics;
using System.Text.Json;
using TopDown.Content;
using TopDown.Content.Json;
using TopDown.Core.Definitions;
using TopDown.Core.Presentation.Impacts;
using TopDown.Core.World;
using static TopDown.Tests.Action03E3Support;

namespace TopDown.Tests;

/// <summary>
/// The ACTION-03/E3 pack (tools/Prototypes/action03e3): a charter of impacts and its sounds, nothing else. Same rules as
/// E2 value for value, same game step for step on the same inputs, the shipped game untouched.
/// </summary>
public class Action03E3PackTests
{
    private const float Dt = 1f / 120f;

    private static readonly Lazy<ContentDatabase> E2Pack = new(() => Load("action03", "action03e1", "action03e2"));

    private static string Text<T>(T value) => JsonSerializer.Serialize(value, ContentJson.Options);

    [Fact]
    public void The_E3_pack_loads_without_error_and_adds_no_warning()
    {
        ContentDatabase e3 = Pack3(), e2 = E2Pack.Value;
        Assert.DoesNotContain(e3.Diagnostics.Items, d => d.Severity == Severity.Error);
        var before = e2.Diagnostics.Items.Where(d => d.Severity == Severity.Warning).Select(d => d.ToString()).ToHashSet();
        Assert.All(e3.Diagnostics.Items.Where(d => d.Severity == Severity.Warning), d => Assert.Contains(d.ToString(), before));
        Assert.NotNull(e3.Impacts);
        Assert.Null(e2.Impacts);
    }

    [Fact]
    public void The_rules_are_those_of_E2_value_for_value_and_the_only_new_preset_is_the_leg_scene_s()
    {
        ContentDatabase e3 = Pack3(), e2 = E2Pack.Value;
        Assert.Equal(Text(e2.Ground!.Settings), Text(e3.Ground!.Settings));
        Assert.Equal(Text(e2.Definitions.Rules), Text(e3.Definitions.Rules));
        foreach ((string name, var preset) in e2.Ground.Presets)
            Assert.Equal(Text(preset), Text(e3.Ground.Presets.Single(p => p.Name == name).Settings));
        (string extra, var leg) = Assert.Single(e3.Ground.Presets, p => e2.Ground.Presets.All(q => q.Name != p.Name));
        Assert.Equal("e3-jambe", extra);
        Assert.Equal(1f, leg.Counters.Leg.Chance);
        leg.Counters.Leg.Chance = e2.Ground.Settings.Counters.Leg.Chance;
        Assert.Equal(Text(e2.Ground.Settings), Text(leg));
    }

    [Fact]
    public void The_E3_pack_changes_no_definition_and_no_E2_scene()
    {
        ContentDatabase e3 = Pack3(), e2 = E2Pack.Value;
        foreach ((string id, WeaponDefinition weapon) in e2.Definitions.Weapons) Assert.Equal(Text(weapon), Text(e3.Definitions.Weapons[id]));
        foreach ((string id, ActorDefinition actor) in e2.Definitions.Actors) Assert.Equal(Text(actor), Text(e3.Definitions.Actors[id]));
        foreach ((string id, LevelDefinition level) in e2.Levels) Assert.Equal(Text(level), Text(e3.Levels[id]));
        Assert.Equal(e2.Definitions.Actors.Count, e3.Definitions.Actors.Count);
        Assert.Equal(e2.Definitions.Weapons.Count, e3.Definitions.Weapons.Count);
        Assert.Equal(["a03e3_interruptions"], e3.Levels.Keys.Except(e2.Levels.Keys));
    }

    [Fact]
    public void The_shipped_game_has_no_charter()
    {
        Assert.Null(BodyWidthTests.Load("action").Impacts);
    }

    [Fact]
    public void The_charter_has_the_six_classes_maps_the_releases_and_every_sound_exists()
    {
        ContentDatabase e3 = Pack3();
        ImpactCharter charter = e3.Impacts!;
        Assert.All(ImpactCharter.ReferenceClasses, name => Assert.True(charter.Classes.ContainsKey(name), name));
        foreach (string key in new[] { "counter.kneel", "counter.projection", "counter.leg", "counter.second", "counter.push", "counter.reversal", "execution.final" })
            Assert.NotEmpty(charter.Chain(key));
        var ids = charter.Classes.Values.SelectMany(c => c.Sounds.Layers()).SelectMany(l => l)
            .Concat(charter.Events.Values.Where(e => e.Sounds is not null).SelectMany(e => e.Sounds!.Layers()).SelectMany(l => l))
            .Concat([.. charter.Rhythm.Scuffle, .. charter.Rhythm.Attack, .. charter.Rhythm.Defend, .. charter.Rhythm.Breath])
            .Concat(charter.Stress.Heartbeat)
            .Distinct().ToList();
        Assert.True(ids.Count >= 38);
        Assert.True(charter.Stress.Enabled);
        Assert.Equal(3, charter.Stress.Heartbeat.Count);
        foreach (string id in ids)
        {
            Assert.True(e3.Assets.Sounds.ContainsKey(id), id);
            Assert.True(File.Exists(e3.Assets.Sounds[id].Path), id);
        }
    }

    [Fact]
    public void The_trial_values_are_in_the_mandate_s_ranges()
    {
        foreach ((string name, ImpactClass c) in Pack3().Impacts!.Classes)
        {
            Assert.True(c.Anticipation == 0f || c.Anticipation is >= 0.05f and <= 0.1f, $"{name}: anticipation {c.Anticipation}");
            Assert.InRange(c.Accent, 0.02f, 0.04f);
            Assert.InRange(c.Motion, 0.10f, 0.15f);
        }

        RhythmSettings rhythm = Pack3().Impacts!.Rhythm;
        Assert.InRange(rhythm.Rise + rhythm.Settle, 0.10f, 0.15f);
    }

    /// <summary>The same scene, the same inputs: the E2 game alone, and the E3 game watched by the director, step for step.</summary>
    [Theory]
    [InlineData("a03e2_coup_bas", 2f)]
    [InlineData("a03e2_coup_bas", 6f)]
    [InlineData("a03e2_coup_bas", 30f)]
    [InlineData("a03e2_retournement", 2f)]
    [InlineData("a03e2_retournement", 6f)]
    [InlineData("a03e2_retournement", 30f)]
    [InlineData("a03e2_duo", 6f)]
    [InlineData("a03e2_duo", 30f)]
    [InlineData("a03e2_retournement_ia", 0f)]
    [InlineData("a03e2_coin", 6f)]
    [InlineData("a03e2_armes", 6f)]
    [InlineData("a03e2_tiers", 6f)]
    public void E2_and_E3_play_the_same_game_step_for_step(string scene, float rate)
    {
        string e2 = Play(E2Pack.Value, scene, rate, watched: false, seconds: 20f);
        int cues = 0;
        string e3 = Play(Pack3(), scene, rate, watched: true, each: show => cues = show.Cues.Count, seconds: 20f);
        Assert.Contains("StruggleStarted", e2);
        Assert.True(cues > 0, "the director had something to show");
        Assert.Equal(e2, e3);
    }

    [Fact]
    public void The_interruptions_scene_plays_the_same_with_or_without_the_charter()
    {
        Assert.Equal(Play(Pack3(), "a03e3_interruptions", 6f, watched: false), Play(Pack3(), "a03e3_interruptions", 6f, watched: true));
    }

    /// <summary>
    /// 20 s of a scene: the player falls (K) at once and presses at <paramref name="rate"/> whenever an attacker is on it; in
    /// the AI scene the rival is floored instead (J). Every step's state and new events, joined.
    /// </summary>
    internal static string Play(ContentDatabase pack, string scene, float rate, bool watched, Action<Show>? each = null, float seconds = 10f)
    {
        GameWorld world = GameWorld.Create(pack.Levels[scene], pack.Definitions, seed: 7919);
        Show? show = watched ? new Show(world, pack.Impacts) : null;
        if (scene == "a03e2_retournement_ia")
        {
            Actor rival = world.Actors.Single(a => a.Definition.Id == "a03e2_rival");
            world.Actors.Single(a => a.Definition.Id == "thug").Brain!.AlertTo(rival);
            world.Combat.ApplyHit(rival, new Hit(0f, "thrown", true, 2f, -Vector2.UnitX, 0f, null, HitMethod.Thrown));
        }
        else
        {
            world.Combat.ApplyHit(world.Player, new Hit(0f, "thrown", true, 2f, -Vector2.UnitX, 120f, null, HitMethod.Thrown));
            // The attackers that do not see it fall are told (the scenes leave them on guard).
            foreach (Actor enemy in world.Actors.Where(a => a.Brain is not null && a.Faction == "enemy")) enemy.Brain!.AlertTo(world.Player);
        }

        var trace = new List<string>();
        float press = 1f;
        for (int i = 0; i < (int)(120 * seconds); i++)
        {
            var commands = new PlayerCommands { AimTarget = world.Player.Position + Vector2.UnitX };
            // The player presses only under an attacker (it stays down otherwise, and they keep coming).
            if (rate > 0f && world.Player.State == ActorState.BeingExecuted && (press += rate * Dt) >= 1f)
            {
                press -= 1f;
                commands.StrugglePressed = true;
            }

            int from = world.Events.Count;
            if (show is not null) show.Step(commands);
            else world.Step(Dt, commands);
            if (show is not null) each?.Invoke(show);
            trace.Add(State(world, from));
        }

        return string.Join("\n", trace);
    }

    [Theory]
    [InlineData("""{ "classes": { "light": { "motion": 0 } } }""", "classes.light")]
    [InlineData("""{ "classes": { "light": { "squash": 1 } } }""", "'squash'")]
    [InlineData("""{ "classes": { "light": { "fallback": "nowhere" } } }""", "unknown class 'nowhere'")]
    [InlineData("""{ "classes": { "light": {} }, "events": { "counter.push": { "class": "heavy" } } }""", "unknown class 'heavy'")]
    [InlineData("""{ "classes": { "light": {} }, "events": { "counter.push": { "class": "light", "reaction": "dance" } } }""", "unknown reaction 'dance'")]
    [InlineData("""{ "rhythm": { "settle": 0 } }""", "(rhythm)")]
    [InlineData("""{ "audio": { "maxPerWindow": 2, "reserve": 2 } }""", "(audio)")]
    [InlineData("""{ "duoStagger": -1 }""", "'duoStagger'")]
    [InlineData("""{ "stress": { "slowBeat": 0.4, "fastBeat": 0.9 } }""", "(stress)")]
    [InlineData("""{ "stress": { "vignette": 2 } }""", "(stress)")]
    public void A_wrong_charter_value_is_reported(string impactsJson, string expected)
    {
        Assert.Contains(LoadCharter(impactsJson).Diagnostics.Items, d => d.Severity == Severity.Error && d.ToString().Contains(expected));
    }

    [Fact]
    public void An_unknown_sound_or_event_of_the_charter_is_a_warning()
    {
        ContentDatabase content = LoadCharter("""{ "classes": { "light": { "sounds": { "impact": ["sound.nowhere"] } } }, "events": { "counter.dance": { "class": "light" } } }""");
        Assert.DoesNotContain(content.Diagnostics.Items, d => d.Severity == Severity.Error);
        Assert.Contains(content.Diagnostics.Items, d => d.Severity == Severity.Warning && d.ToString().Contains("sound.nowhere"));
        Assert.Contains(content.Diagnostics.Items, d => d.Severity == Severity.Warning && d.ToString().Contains("counter.dance"));
    }

    private static ContentDatabase LoadCharter(string impactsJson)
    {
        string root = Path.Combine(Path.GetTempPath(), "pain-a03e3-" + Guid.NewGuid().ToString("N"));
        string pack = Path.Combine(root, "essai");
        Directory.CreateDirectory(pack);
        try
        {
            File.WriteAllText(Path.Combine(pack, "manifest.json"), """{ "id": "essai", "name": "essai", "version": "0.0.1", "formatVersion": 1, "dependencies": ["base"] }""");
            File.WriteAllText(Path.Combine(pack, "impacts.json"), impactsJson);
            return ContentLoader.Load(new ContentLoadOptions { ContentRoot = Path.Combine(RepositoryRoot, "Content"), ModsRoot = root, EnabledMods = ["essai"] });
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }
}
