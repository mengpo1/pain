using System.Numerics;
using System.Text.Json;
using TopDown.Content;
using TopDown.Core.Ai;
using TopDown.Core.Definitions;
using TopDown.Core.Difficulty;
using TopDown.Core.Ground;
using TopDown.Core.World;
using static TopDown.Tests.Action03Support;
using static TopDown.Tests.TestContent;

namespace TopDown.Tests;

/// <summary>
/// ACTION-04/E1 (mengpo1/pain#54): the difficulty model, its validation (T12, T8b), its merge between packs (T10), the
/// resolution per character (T8: never the player, never a character that is not hostile, never a shared definition), the
/// isolation between instances and successive worlds, and the wiring of every resolved value into the engine. The levels
/// other than Normal used here are fixtures of these tests only: no pack offers them in E1.
/// </summary>
public class Action04ModelTests
{
    private static DifficultyLevel Level(string name, params (string Key, float Value)[] coefficients) =>
        new(name, coefficients.ToDictionary(c => c.Key, c => c.Value));

    // ---------------- Loader: validation (T12, T8b) ----------------

    private sealed class Packs : IDisposable
    {
        public string Root { get; } = Path.Combine(Path.GetTempPath(), "pain-a04-model-" + Guid.NewGuid().ToString("N"));

        public Packs Add(string id, string? difficulty, params string[] dependencies)
        {
            string directory = Path.Combine(Root, id);
            Directory.CreateDirectory(directory);
            string deps = string.Join(", ", new[] { "base" }.Concat(dependencies).Select(d => $"\"{d}\""));
            File.WriteAllText(Path.Combine(directory, "manifest.json"),
                $"{{ \"id\": \"{id}\", \"name\": \"{id}\", \"version\": \"0.1.0\", \"formatVersion\": 1, \"dependencies\": [{deps}] }}");
            if (difficulty is not null) File.WriteAllText(Path.Combine(directory, "difficulty.json"), difficulty);
            return this;
        }

        public ContentDatabase Load(params string[] enabled) => ContentLoader.Load(new ContentLoadOptions
        {
            ContentRoot = Path.Combine(Action04Support.Root, "Content"), ModsRoot = Root, EnabledMods = enabled,
        });

        public void Dispose()
        {
            try { Directory.Delete(Root, true); } catch (IOException) { }
        }
    }

    private static ContentDatabase One(string difficulty)
    {
        using var packs = new Packs();
        return packs.Add("p", difficulty).Load("p");
    }

    private static ContentDatabase PunchesOnly(string punches)
    {
        using var packs = new Packs();
        packs.Add("p", null);
        File.WriteAllText(Path.Combine(packs.Root, "p", ContentLoader.PunchesFile), punches);
        return packs.Load("p");
    }

    private static List<string> Errors(ContentDatabase content) =>
        content.Diagnostics.Errors.Where(e => e.Source.Contains("difficulty.json", StringComparison.Ordinal)).Select(e => e.Message).ToList();

    private static List<string> Warnings(ContentDatabase content) =>
        content.Diagnostics.Warnings.Where(e => e.Source.Contains("difficulty.json", StringComparison.Ordinal)).Select(e => e.Message).ToList();

    [Fact]
    public void Without_any_file_there_is_no_difficulty_at_all()
    {
        ContentDatabase content = Action04Support.Shipped();
        Assert.Null(content.Difficulty);
        Assert.Null(content.Definitions.Difficulty);
    }

    [Fact]
    public void An_empty_file_gives_normal_alone_the_identity()
    {
        ContentDatabase content = One("{}");
        Assert.Empty(Errors(content));
        Assert.NotNull(content.Difficulty);
        Assert.Equal(["normal"], content.Difficulty!.Names);
        Assert.Same(content.Difficulty.Normal, content.Definitions.Difficulty);
        Assert.True(content.Definitions.Difficulty!.IsNeutral);
    }

    [Fact]
    public void The_pack_action04_plays_normal_until_another_level_is_chosen()
    {
        // The four levels and their values since E3a: Action04E3Tests.
        ContentDatabase content = Action04Support.Chain(withAction04: true);
        Assert.Empty(content.Diagnostics.Errors);
        Assert.Empty(Warnings(content));
        Assert.Empty(content.Difficulty!.Normal.Enemies);
        Assert.Equal("normal", content.Definitions.Difficulty!.Name);
    }

    [Fact]
    public void Every_known_coefficient_in_its_range_is_accepted_and_kept_as_asked()
    {
        ContentDatabase content = One("""
            { "levels": { "hard": { "enemies": {
                "ground.pressRate": 2, "ground.strength": 0.5, "ground.resistance": 1.1, "ai.alertAlliesRadius": 0,
                "ai.hearingMultiplier": 1.15, "ai.visionRange": 0.5, "ai.visionAngleDegrees": 1.5,
                "ground.endurance": 1, "ai.loseTargetTime": 1, "ai.searchDuration": 1, "ai.closeDetectionRadius": 1 } } } }
            """);
        Assert.Empty(Errors(content));
        DifficultyLevel hard = content.Difficulty!.Level("hard")!;
        Assert.Equal(11, hard.Enemies.Count);
        Assert.Equal(2f, hard.Coefficient(DifficultyKeys.PressRate));
        Assert.Equal(0f, hard.Coefficient(DifficultyKeys.AlertAllies));
        Assert.Equal(1.15f, hard.Coefficient(DifficultyKeys.Hearing));
        Assert.Equal(1f, hard.Coefficient("ai.anythingElse"));
        // E1: the game still plays Normal.
        Assert.Equal("normal", content.Definitions.Difficulty!.Name);
    }

    [Theory]
    [InlineData("ai.reactionTime")]
    [InlineData("ai.aimErrorDegrees")]
    [InlineData("ai.turnSpeedDegrees")]
    [InlineData("ground.reaction")]
    public void A_frozen_key_is_refused_even_at_one(string key)
    {
        ContentDatabase content = One($$"""{ "levels": { "hard": { "enemies": { "{{key}}": 1 } } } }""");
        Assert.Contains(Errors(content), m => m.Contains(key) && m.Contains("frozen"));
        Assert.Empty(content.Difficulty!.Level("hard")!.Enemies);
    }

    [Theory]
    [InlineData("ground.pressRate", "0.49")]
    [InlineData("ground.pressRate", "2.01")]
    [InlineData("ground.strength", "0")]
    [InlineData("ground.resistance", "-1")]
    [InlineData("ai.alertAlliesRadius", "-0.1")]
    [InlineData("ai.hearingMultiplier", "3")]
    [InlineData("ai.visionRange", "1.01")]
    [InlineData("ai.visionRange", "1.3")]
    [InlineData("ai.visionAngleDegrees", "1.6")]
    [InlineData("ground.endurance", "1.1")]
    [InlineData("ai.loseTargetTime", "0.9")]
    [InlineData("ai.searchDuration", "2")]
    [InlineData("ai.closeDetectionRadius", "0.5")]
    [InlineData("ground.pressRate", "2.0000001")]
    [InlineData("ground.pressRate", "0.4999999")]
    [InlineData("ai.visionRange", "1.00000001")]
    [InlineData("ground.pressRate", "1e999")]
    [InlineData("ground.pressRate", "-1e999")]
    [InlineData("ground.pressRate", "1e300")]
    [InlineData("ground.pressRate", "\"NaN\"")]
    [InlineData("ground.pressRate", "\"Infinity\"")]
    [InlineData("ground.pressRate", "\"1.2\"")]
    [InlineData("ground.pressRate", "true")]
    [InlineData("ground.pressRate", "null")]
    [InlineData("ground.pressRate", "[1.2]")]
    public void A_value_that_is_not_a_finite_number_in_its_range_is_refused_and_dropped(string key, string value)
    {
        ContentDatabase content = One($$"""{ "levels": { "hard": { "enemies": { "{{key}}": {{value}} } } } }""");
        Assert.Single(Errors(content));
        Assert.Empty(content.Difficulty!.Level("hard")!.Enemies);
    }

    [Theory]
    [InlineData("ai.aggression")]
    [InlineData("ground.reactionTime")]
    [InlineData("pressRate")]
    [InlineData("ai.VisionRange")]
    public void An_unknown_coefficient_is_refused(string key)
    {
        ContentDatabase content = One($$"""{ "levels": { "easy": { "enemies": { "{{key}}": 1 } } } }""");
        Assert.Contains(Errors(content), m => m.Contains("unknown coefficient"));
        Assert.Empty(content.Difficulty!.Level("easy")!.Enemies);
    }

    [Fact]
    public void The_strict_duo_is_refused_before_E4_and_its_neutral_value_is_accepted()
    {
        ContentDatabase strict = One("""{ "levels": { "extreme": { "rules": { "duo.escapable": false } } } }""");
        Assert.Contains(Errors(strict), m => m.Contains("E4"));
        Assert.True(strict.Difficulty!.Level("extreme")!.DuoEscapable);

        ContentDatabase neutral = One("""{ "levels": { "extreme": { "rules": { "duo.escapable": true } } } }""");
        Assert.Empty(Errors(neutral));
        Assert.True(neutral.Difficulty!.Level("extreme")!.IsNeutral);

        Assert.Throws<ArgumentException>(() => new DifficultyLevel("extreme", new Dictionary<string, float>(), duoEscapable: false));
    }

    [Theory]
    [InlineData("duo.allowed", "[\"lateralPair\"]")]
    [InlineData("duo.collectiveBonus", "0.5")]
    [InlineData("getUp.presses", "8")]
    [InlineData("fatigue.perPress", "0.05")]
    [InlineData("struggle.attackerStep", "0.2")]
    [InlineData("duo.escapable", "0")]
    [InlineData("aggression", "1")]
    public void A_common_rule_or_an_unknown_rule_is_refused(string key, string value)
    {
        ContentDatabase content = One($$"""{ "levels": { "hard": { "rules": { "{{key}}": {{value}} } } } }""");
        Assert.Single(Errors(content));
        Assert.True(content.Difficulty!.Level("hard")!.IsNeutral);
    }

    [Theory]
    [InlineData("easy", "true", 1, false)]
    [InlineData("normal", "true", 1, false)]
    [InlineData("hard", "true", 0, true)]
    [InlineData("extreme", "true", 0, true)]
    [InlineData("easy", "false", 0, false)]
    [InlineData("normal", "false", 0, false)]
    [InlineData("extreme", "false", 0, false)]
    [InlineData("hard", "1", 1, false)]
    [InlineData("hard", "\"true\"", 1, false)]
    [InlineData("hard", "null", 1, false)]
    public void The_knocked_out_that_contest_are_a_rule_of_hard_and_extreme_only(string level, string value, int errors, bool contests)
    {
        // ACTION-04/E3a (E3-3).
        ContentDatabase content = One($$"""{ "levels": { "{{level}}": { "rules": { "execution.contestKnockedOut": {{value}} } } } }""");
        Assert.Equal(errors, Errors(content).Count);
        Assert.Equal(contests, content.Difficulty!.Level(level)!.ContestKnockedOut);
        Assert.Equal(!contests, content.Difficulty.Level(level)!.IsNeutral);
    }

    [Fact]
    public void T3a_a_coefficient_that_goes_down_as_the_level_rises_is_reported_and_kept()
    {
        ContentDatabase content = One("""{ "levels": { "easy": { "enemies": { "ground.pressRate": 1.1 } }, "extreme": { "enemies": { "ai.hearingMultiplier": 1.2 } }, "hard": { "enemies": { "ai.hearingMultiplier": 1.3 } } } }""");
        Assert.Empty(Errors(content));
        Assert.Equal(2, Warnings(content).Count);
        Assert.Contains(Warnings(content), m => m.Contains("'ground.pressRate' goes down from 'easy' (1.1) to 'normal' (1)"));
        Assert.Contains(Warnings(content), m => m.Contains("'ai.hearingMultiplier' goes down from 'hard' (1.3) to 'extreme' (1.2)"));
        Assert.Equal(1.2f, content.Difficulty!.Level("extreme")!.Coefficient(DifficultyKeys.Hearing));
    }

    [Theory]
    [InlineData("nightmare")]
    [InlineData("Normal")]
    [InlineData("HARD")]
    [InlineData("")]
    public void An_unknown_level_is_refused(string name)
    {
        foreach (string value in new[] { "{}", "null" })
        {
            ContentDatabase content = One($$"""{ "levels": { "{{name}}": {{value}} } }""");
            Assert.Contains(Errors(content), m => m.Contains("Unknown difficulty level"));
            Assert.Equal(["normal"], content.Difficulty!.Names);
        }
    }

    [Theory]
    [InlineData("""{ "level": {} }""")]
    [InlineData("""{ "levels": [] }""")]
    [InlineData("""{ "levels": { "hard": 1 } }""")]
    [InlineData("""{ "levels": { "hard": { "coefficients": {} } } }""")]
    [InlineData("""{ "levels": { "hard": { "enemies": [] } } }""")]
    [InlineData("""[]""")]
    public void A_malformed_file_is_reported(string json)
    {
        ContentDatabase content = One(json);
        Assert.NotEmpty(Errors(content));
        Assert.NotNull(content.Difficulty);
        Assert.True(content.Definitions.Difficulty!.IsNeutral);
    }

    [Fact]
    public void A_file_that_is_not_json_is_reported_and_normal_stays_the_identity()
    {
        ContentDatabase content = One("{ levels: ");
        Assert.NotEmpty(content.Diagnostics.Errors);
        Assert.True(content.Definitions.Difficulty!.IsNeutral);
    }

    [Fact]
    public void Normal_refuses_any_coefficient_other_than_one()
    {
        ContentDatabase content = One("""{ "levels": { "normal": { "enemies": { "ground.pressRate": 1.25, "ai.hearingMultiplier": 1 } } } }""");
        Assert.Contains(Errors(content), m => m.Contains("identity"));
        DifficultyLevel normal = content.Definitions.Difficulty!;
        Assert.True(normal.IsNeutral);
        Assert.Equal(1f, normal.Coefficient(DifficultyKeys.PressRate));
        Assert.Throws<ArgumentException>(() => Level("normal", (DifficultyKeys.PressRate, 1.25f)));
    }

    [Fact]
    public void The_model_refuses_what_the_loader_refuses()
    {
        Assert.Throws<ArgumentException>(() => Level("nightmare"));
        Assert.Throws<ArgumentException>(() => Level("hard", ("ai.reactionTime", 1f)));
        Assert.Throws<ArgumentOutOfRangeException>(() => Level("hard", (DifficultyKeys.PressRate, float.NaN)));
        Assert.Throws<ArgumentOutOfRangeException>(() => Level("hard", (DifficultyKeys.PressRate, float.PositiveInfinity)));
        Assert.Throws<ArgumentOutOfRangeException>(() => Level("hard", (DifficultyKeys.VisionRange, 1.3f)));
        DifficultyCatalog implicitNormal = new(new Dictionary<string, DifficultyLevel> { ["hard"] = Level("hard", (DifficultyKeys.PressRate, 1.25f)) });
        Assert.Same(DifficultyLevel.Neutral, implicitNormal.Normal);
        Assert.Equal(["normal", "hard"], implicitNormal.Names);
        Assert.Null(implicitNormal.Level("easy"));
    }

    [Theory]
    [InlineData("1.00000001")]
    [InlineData("0.99999999")]
    [InlineData("1.0000000000001")]
    [InlineData("0.9999999999999")]
    public void Normal_refuses_a_value_that_only_rounds_to_one(string value)
    {
        ContentDatabase content = One($$"""{ "levels": { "normal": { "enemies": { "ground.pressRate": {{value}} } } } }""");
        Assert.Contains(Errors(content), m => m.Contains("identity"));
        Assert.Empty(content.Definitions.Difficulty!.Enemies);
        Assert.True(content.Definitions.Difficulty.IsNeutral);
    }

    [Theory]
    [InlineData("1")]
    [InlineData("1.0")]
    [InlineData("1e0")]
    [InlineData("10e-1")]
    public void Normal_accepts_one_however_it_is_written(string value)
    {
        ContentDatabase content = One($$"""{ "levels": { "normal": { "enemies": { "ground.pressRate": {{value}} } } } }""");
        Assert.Empty(Errors(content));
        Assert.Equal(1f, content.Definitions.Difficulty!.Enemies[DifficultyKeys.PressRate]);
    }

    [Fact]
    public void The_model_cannot_be_changed_from_outside()
    {
        DifficultyLevel hard = Level("hard", (DifficultyKeys.PressRate, 1.5f));
        var catalog = new DifficultyCatalog(new Dictionary<string, DifficultyLevel> { ["hard"] = hard });
        DefinitionSet definitions = Definitions(hard);
        Actor thug = World(definitions).Actors.Single(a => a.Definition.Id == "thug");

        // Neither a cast to the mutable interfaces nor to the usual concrete types gives write access.
        Assert.Throws<NotSupportedException>(() => ((IDictionary<string, float>)hard.Enemies)[DifficultyKeys.PressRate] = 2f);
        Assert.Throws<NotSupportedException>(() => ((IDictionary<string, DifficultyLevel>)catalog.Levels)["easy"] = hard);
        Assert.Throws<NotSupportedException>(() => ((IDictionary<string, DifficultyLevel>)catalog.Levels).Remove("normal"));
        Assert.Throws<NotSupportedException>(() => ((IDictionary<string, CoefficientRange>)DifficultyKeys.Ranges)[DifficultyKeys.VisionRange] = new(0f, 9f));
        Assert.Throws<NotSupportedException>(() => ((ICollection<string>)DifficultyKeys.Frozen).Remove("ai.reactionTime"));
        Assert.Throws<NotSupportedException>(() => ((IList<string>)DifficultyKeys.Levels)[0] = "nightmare");
        Assert.Throws<NotSupportedException>(() => ((IList<TunedValue>)thug.Tuning!.Values).Clear());
        Assert.Throws<NotSupportedException>(() => ((ICollection<TunedValue>)thug.Tuning!.Values).Add(default));
        Assert.IsNotType<Dictionary<string, float>>(hard.Enemies);
        Assert.IsNotType<Dictionary<string, DifficultyLevel>>(catalog.Levels);
        Assert.IsNotType<Dictionary<string, CoefficientRange>>(DifficultyKeys.Ranges);
        Assert.IsNotType<HashSet<string>>(DifficultyKeys.Frozen);
        Assert.IsNotType<List<TunedValue>>(thug.Tuning!.Values);
        Assert.IsNotType<string[]>(DifficultyKeys.Levels);

        // The model copied what it was given: changing the caller's collections afterwards changes nothing.
        var given = new Dictionary<string, float> { [DifficultyKeys.PressRate] = 1.5f };
        var copied = new DifficultyLevel("hard", given);
        given[DifficultyKeys.PressRate] = 2f;
        var levels = new Dictionary<string, DifficultyLevel> { ["hard"] = copied };
        var held = new DifficultyCatalog(levels);
        levels.Remove("hard");
        Assert.Equal(1.5f, copied.Coefficient(DifficultyKeys.PressRate));
        Assert.Same(copied, held.Level("hard"));
        Assert.Equal(12, DifficultyKeys.Ranges.Count);
        Assert.Equal(4, DifficultyKeys.Frozen.Count);
    }

    [Fact]
    public void The_catalog_refuses_an_unknown_key_and_a_level_filed_under_another_name()
    {
        DifficultyLevel hard = Level("hard", (DifficultyKeys.PressRate, 1.5f));
        Assert.Throws<ArgumentException>(() => new DifficultyCatalog(new Dictionary<string, DifficultyLevel> { ["nightmare"] = hard }));
        Assert.Throws<ArgumentException>(() => new DifficultyCatalog(new Dictionary<string, DifficultyLevel> { ["easy"] = hard }));
        Assert.Throws<ArgumentException>(() => new DifficultyCatalog(new Dictionary<string, DifficultyLevel> { ["normal"] = Level("hard") }));
        Assert.Throws<ArgumentException>(() => new DifficultyCatalog(new Dictionary<string, DifficultyLevel> { ["Hard"] = hard }));
        Assert.Throws<ArgumentException>(() => new DifficultyCatalog(new Dictionary<string, DifficultyLevel> { ["hard"] = null! }));
        Assert.Equal(["normal", "hard"], new DifficultyCatalog(new Dictionary<string, DifficultyLevel> { ["hard"] = hard }).Names);
    }

    // ---------------- Loader: merge between packs (T10) ----------------

    [Fact]
    public void Packs_merge_key_by_key_the_later_one_winning_with_a_warning_on_a_conflict()
    {
        using var packs = new Packs();
        packs.Add("a", """{ "levels": { "hard": { "enemies": { "ground.pressRate": 1.25, "ai.hearingMultiplier": 1.15 } }, "easy": { "enemies": { "ground.pressRate": 0.75 } } } }""")
            .Add("b", """{ "levels": { "hard": { "enemies": { "ground.strength": 1.1, "ai.hearingMultiplier": 1.15 } } } }""", "a")
            .Add("c", """{ "levels": { "hard": { "enemies": { "ground.pressRate": 1.5 } } } }""", "b");
        ContentDatabase content = packs.Load("a", "b", "c");
        Assert.Empty(Errors(content));
        DifficultyLevel hard = content.Difficulty!.Level("hard")!;
        Assert.Equal(1.5f, hard.Coefficient(DifficultyKeys.PressRate));      // c wins
        Assert.Equal(1.1f, hard.Coefficient(DifficultyKeys.Strength));       // complement from b
        Assert.Equal(1.15f, hard.Coefficient(DifficultyKeys.Hearing));       // same value twice: no conflict
        Assert.Equal(0.75f, content.Difficulty.Level("easy")!.Coefficient(DifficultyKeys.PressRate));
        string conflict = Assert.Single(Warnings(content));
        Assert.Contains("hard.enemies.ground.pressRate", conflict);
        Assert.Contains("'c'", conflict);
        Assert.Contains("'a'", conflict);
    }

    [Fact]
    public void A_later_pack_removes_a_level_with_null_and_may_define_it_again()
    {
        using var packs = new Packs();
        packs.Add("a", """{ "levels": { "hard": { "enemies": { "ground.pressRate": 1.25 } }, "easy": {} } }""")
            .Add("b", """{ "levels": { "hard": null } }""", "a")
            .Add("c", """{ "levels": { "easy": { "enemies": { "ground.pressRate": 0.75 } } } }""", "a");
        ContentDatabase removed = packs.Load("a", "b");
        Assert.Null(removed.Difficulty!.Level("hard"));
        Assert.Contains(Warnings(removed), m => m.Contains("removes the level 'hard'"));

        packs.Add("d", """{ "levels": { "hard": { "enemies": { "ground.strength": 1.2 } } } }""", "b");
        ContentDatabase again = packs.Load("a", "b", "d");
        DifficultyLevel hard = again.Difficulty!.Level("hard")!;
        Assert.Equal(1.2f, hard.Coefficient(DifficultyKeys.Strength));
        Assert.Equal(1f, hard.Coefficient(DifficultyKeys.PressRate)); // nothing of a's removed level comes back

        ContentDatabase complement = packs.Load("a", "c");
        Assert.Equal(0.75f, complement.Difficulty!.Level("easy")!.Coefficient(DifficultyKeys.PressRate));
    }

    [Fact]
    public void No_pack_can_make_normal_non_neutral_nor_remove_it()
    {
        using var packs = new Packs();
        packs.Add("a", """{ "levels": { "normal": {} } }""")
            .Add("b", """{ "levels": { "normal": { "enemies": { "ground.pressRate": 2 } } } }""", "a")
            .Add("c", """{ "levels": { "normal": null } }""", "a")
            .Add("d", """{ "levels": { "normal": { "rules": { "duo.escapable": false } } } }""", "a");
        foreach (string later in new[] { "b", "c", "d" })
        {
            ContentDatabase content = packs.Load("a", later);
            Assert.NotEmpty(Errors(content));
            Assert.NotNull(content.Difficulty!.Level("normal"));
            Assert.True(content.Definitions.Difficulty!.IsNeutral);
            Assert.Equal("normal", content.Definitions.Difficulty.Name);
        }
    }

    [Fact]
    public void An_invalid_value_of_a_later_pack_drops_the_key_it_never_falls_back_silently()
    {
        using var packs = new Packs();
        packs.Add("a", """{ "levels": { "hard": { "enemies": { "ground.pressRate": 1.25 } } } }""")
            .Add("b", """{ "levels": { "hard": { "enemies": { "ground.pressRate": 9 } } } }""", "a");
        ContentDatabase content = packs.Load("a", "b");
        Assert.Single(Errors(content));
        Assert.Single(Warnings(content)); // the conflict is reported too
        Assert.Equal(1f, content.Difficulty!.Level("hard")!.Coefficient(DifficultyKeys.PressRate));
    }

    // ---------------- Resolution per character (T8, T8b) ----------------

    /// <summary>The test definitions with the floor rules (AI pressing 2/s by "default") and a character allied to the player.</summary>
    private static DefinitionSet Definitions(DifficultyLevel? level, Action<GroundSettings>? floor = null)
    {
        DefinitionSet definitions = Action03Support.Definitions(s =>
        {
            s.Actors["default"] = new ActorGroundSettings { Strength = 1f, Resistance = 1f, Endurance = 1f, PressRate = 2f, Reaction = 0.3f };
            floor?.Invoke(s);
        });
        var actors = (Dictionary<string, ActorDefinition>)definitions.Actors;
        actors["ally"] = new ActorDefinition
        {
            Id = "ally", Faction = "player", Health = 100, Radius = 10, Speed = 90, RunSpeed = 185,
            Ai = new AiDefinition { AlertAlliesRadius = 200f, HearingMultiplier = 1f },
        };
        actors["guard"].Ai.AlertAlliesRadius = 160f;
        definitions.Difficulty = level;
        return definitions;
    }

    private static GameWorld World(DefinitionSet definitions, ModifierDefinition? modifier = null) =>
        GameWorld.Create(
            new LevelDefinitionBuilder(Room(16, 9), new Vector2(3, 3)).With(Enemy("guard", 12f, 3), Enemy("thug", 12f, 6), Enemy("guard", 13f, 5), Enemy("ally", 5f, 6)).Build(),
            definitions, seed: 7, modifier: modifier);

    private static readonly DifficultyLevel Hard = Level("hard",
        (DifficultyKeys.PressRate, 1.5f), (DifficultyKeys.Strength, 1.2f), (DifficultyKeys.Resistance, 1.1f), (DifficultyKeys.Hearing, 1.3f),
        (DifficultyKeys.AlertAllies, 1.5f), (DifficultyKeys.VisionAngle, 1.2f));

    private static readonly DifficultyLevel Easy = Level("easy",
        (DifficultyKeys.PressRate, 0.75f), (DifficultyKeys.VisionRange, 0.85f), (DifficultyKeys.Hearing, 0.8f), (DifficultyKeys.AlertAllies, 0.75f));

    [Fact]
    public void The_player_and_a_character_allied_to_it_are_never_tuned_and_keep_their_floor_values()
    {
        DefinitionSet definitions = Definitions(Hard);
        GameWorld world = World(definitions);
        Actor player = world.Player, ally = world.Actors.Single(a => a.Definition.Id == "ally");
        Assert.Null(player.Tuning);
        Assert.Null(ally.Tuning);
        // Both read the "default" floor entry, as the hostile ones do: the entry itself is never scaled.
        Assert.Equal(definitions.Ground!.ValuesOf("player"), world.Ground!.ValuesOf(player));
        Assert.Equal(definitions.Ground.ValuesOf("ally"), world.Ground.ValuesOf(ally));
        Assert.Equal(2f, world.Ground.ValuesOf(player).PressRate);
        Assert.False(DifficultyResolver.Concerns(player, player));
        Assert.False(DifficultyResolver.Concerns(ally, player));
        Assert.Null(DifficultyResolver.Resolve(Hard, ally, player, ModifierDefinition.None, definitions.Ground));
        Assert.Null(DifficultyResolver.Resolve(Hard, player, player, ModifierDefinition.None, definitions.Ground));
    }

    [Fact]
    public void A_hostile_character_gets_its_values_scaled_from_its_own_entry_completed_by_default()
    {
        DefinitionSet definitions = Definitions(Hard, s => s.Actors["thug"] = new ActorGroundSettings { Strength = 1.5f });
        GameWorld world = World(definitions);
        Actor thug = world.Actors.Single(a => a.Definition.Id == "thug");
        ActorGroundValues values = world.Ground!.ValuesOf(thug);
        Assert.Equal(1.5f * 1.2f, values.Strength);      // own entry
        Assert.Equal(1f * 1.1f, values.Resistance);      // from "default"
        Assert.Equal(2f * 1.5f, values.PressRate);
        Assert.Equal(1f, values.Endurance);
        Assert.Equal(0.3f, values.Reaction);             // frozen (A3)
        ActorTuning tuning = thug.Tuning!;
        Assert.Equal(1.3f, tuning.Get(DifficultyKeys.Hearing, -1f));
        Assert.Equal(-1f, tuning.Get(DifficultyKeys.VisionRange, -1f)); // not changed by Hard
        TunedValue rate = tuning.Values.Single(v => v.Key == DifficultyKeys.PressRate);
        Assert.Equal((2f, 3f, 3f, false), (rate.Base, rate.Requested, rate.Effective, rate.Capped));
    }

    [Fact]
    public void Shared_definitions_and_the_default_floor_entry_are_never_written()
    {
        DefinitionSet definitions = Definitions(Hard);
        string before = Action04Support.Snapshot(definitions);
        GameWorld world = World(definitions, definitions.Modifiers["armored"]);
        for (int i = 0; i < 120; i++) world.Step(1f / 60f, default);
        Assert.Equal(before, Action04Support.Snapshot(definitions));
        Assert.Equal(2f, definitions.Ground!.Actors["default"].PressRate);
        Assert.Equal(430f, definitions.Actors["guard"].Ai.VisionRange);
    }

    [Fact]
    public void Instances_are_tuned_one_by_one_and_successive_worlds_keep_their_own_level()
    {
        DefinitionSet definitions = Definitions(Hard);
        GameWorld hard = World(definitions);
        Actor[] guards = hard.Actors.Where(a => a.Definition.Id == "guard").ToArray();
        Assert.Equal(2, guards.Length);
        Assert.NotSame(guards[0].Tuning, guards[1].Tuning);
        Assert.Same(Hard, hard.Difficulty);

        definitions.Difficulty = definitions.Difficulty is null ? null : DifficultyLevel.Neutral;
        GameWorld normal = World(definitions);
        Assert.All(normal.Actors, a => Assert.Null(a.Tuning));
        Assert.Same(DifficultyLevel.Neutral, normal.Difficulty);
        // The first world kept its level and its tunings.
        Assert.Same(Hard, hard.Difficulty);
        Assert.Equal(3f, hard.Ground!.ValuesOf(guards[0]).PressRate);

        definitions.Difficulty = Easy;
        GameWorld easy = World(definitions);
        Assert.Equal(1.5f, easy.Ground!.ValuesOf(easy.Actors.First(a => a.Definition.Id == "guard")).PressRate);
        Assert.Equal(3f, hard.Ground.ValuesOf(guards[1]).PressRate);
        Assert.All(normal.Actors, a => Assert.Null(a.Tuning));
    }

    [Fact]
    public void Normal_and_no_level_leave_every_character_untuned()
    {
        foreach (DifficultyLevel? level in new[] { null, DifficultyLevel.Neutral, Level("normal", (DifficultyKeys.PressRate, 1f)), Level("hard", (DifficultyKeys.PressRate, 1f)) })
        {
            GameWorld world = World(Definitions(level));
            Assert.All(world.Actors, a => Assert.Null(a.Tuning));
        }
    }

    [Fact]
    public void The_bound_applies_to_the_requested_value_and_both_are_exposed()
    {
        DefinitionSet definitions = Definitions(Level("hard", (DifficultyKeys.PressRate, 2f), (DifficultyKeys.VisionAngle, 1.5f)),
            s => s.Actors["thug"] = new ActorGroundSettings { PressRate = 7f });
        definitions.Actors["thug"].Ai.VisionAngleDegrees = 300f;
        GameWorld world = World(definitions);
        Actor thug = world.Actors.Single(a => a.Definition.Id == "thug");
        TunedValue rate = thug.Tuning!.Values.Single(v => v.Key == DifficultyKeys.PressRate);
        Assert.Equal((7f, 14f, 10f, true), (rate.Base, rate.Requested, rate.Effective, rate.Capped)); // presses.maxPerSecond
        Assert.Equal(10f, world.Ground!.ValuesOf(thug).PressRate);
        TunedValue angle = thug.Tuning.Values.Single(v => v.Key == DifficultyKeys.VisionAngle);
        Assert.Equal((300f, 450f, 360f, true), (angle.Base, angle.Requested, angle.Effective, angle.Capped));
        Assert.Equal(MathF.PI * 2f, thug.Brain!.VisionAngle, 5);
    }

    [Fact]
    public void A_neutral_level_never_bounds_a_value_the_engine_already_allows()
    {
        // An AI pressing faster than the limit (the limit acts later, on the presses): Normal leaves its value as defined.
        DefinitionSet definitions = Definitions(DifficultyLevel.Neutral, s => s.Actors["thug"] = new ActorGroundSettings { PressRate = 12f });
        definitions.Actors["thug"].Ai.VisionAngleDegrees = 400f;
        GameWorld world = World(definitions);
        Actor thug = world.Actors.Single(a => a.Definition.Id == "thug");
        Assert.Null(thug.Tuning);
        Assert.Equal(12f, world.Ground!.ValuesOf(thug).PressRate);
        Assert.Equal(Geo400, thug.Brain!.VisionAngle);

        // A non-neutral level bounds only what it changes: the keys it does not list, or lists at 1, stay as defined.
        definitions.Difficulty = Level("hard", (DifficultyKeys.Hearing, 1.3f), (DifficultyKeys.PressRate, 1f), (DifficultyKeys.VisionAngle, 1f));
        GameWorld hard = World(definitions);
        Actor tuned = hard.Actors.Single(a => a.Definition.Id == "thug");
        Assert.Equal([DifficultyKeys.Hearing], tuned.Tuning!.Values.Select(v => v.Key));
        Assert.Equal(12f, hard.Ground!.ValuesOf(tuned).PressRate);
        Assert.Equal(Geo400, tuned.Brain!.VisionAngle);
    }

    private static readonly float Geo400 = TopDown.Core.Geometry.Geo.DegToRad(400f);

    [Fact]
    public void An_AI_that_never_presses_keeps_never_pressing_at_every_level()
    {
        DefinitionSet definitions = Definitions(Level("extreme", (DifficultyKeys.PressRate, 2f)), s => s.Actors["thug"] = new ActorGroundSettings { PressRate = 0f });
        GameWorld world = World(definitions);
        Actor thug = world.Actors.Single(a => a.Definition.Id == "thug");
        Assert.Equal(0f, world.Ground!.ValuesOf(thug).PressRate);
        TunedValue rate = thug.Tuning!.Values.Single(v => v.Key == DifficultyKeys.PressRate);
        Assert.Equal((0f, 0f, 0f), (rate.Base, rate.Requested, rate.Effective));
    }

    [Fact]
    public void The_vision_multiplies_the_individual_value_the_difficulty_and_the_modifier()
    {
        DefinitionSet definitions = Definitions(Easy);
        ModifierDefinition shadow = new() { Id = "shadow", EnemyVision = 0.6f };
        GameWorld world = World(definitions, shadow);
        Actor guard = world.Actors.First(a => a.Definition.Id == "guard");
        float expected = 430f * 0.85f * 0.6f;
        Assert.Equal(expected, guard.Brain!.VisionRange);
        TunedValue vision = guard.Tuning!.Values.Single(v => v.Key == DifficultyKeys.VisionRange);
        Assert.Equal(430f * 0.6f, vision.Base); // what the engine used before: definition × modifier
        Assert.Equal(expected, vision.Effective);
        // D reads this very property (ThreatFraming.ReachOf, engagement reach): see The_camera_D_admits_threats_from_the_tuned_reach.

        GameWorld none = World(Definitions(null), shadow);
        Assert.Equal(430f * 0.6f, none.Actors.First(a => a.Definition.Id == "guard").Brain!.VisionRange);
    }

    // ---------------- T2 (frozen parameters), T11 (opt-in) ----------------

    /// <summary>Every configurable key at the end of its range that changes something.</summary>
    private static readonly DifficultyLevel Widest = new("extreme", DifficultyKeys.Ranges
        .Where(r => r.Value.Min != r.Value.Max)
        .ToDictionary(r => r.Key, r => r.Value.Max != 1f ? r.Value.Max : r.Value.Min));

    [Theory]
    [InlineData("easy", "2", 1, 1f)]
    [InlineData("hard", "4", 1, 1f)]
    [InlineData("normal", "4", 1, 1f)]
    [InlineData("hard", "1", 0, 1f)]
    [InlineData("extreme", "4", 0, 4f)]
    [InlineData("extreme", "10", 0, 10f)]
    [InlineData("extreme", "10.1", 1, 1f)]
    [InlineData("extreme", "0.5", 1, 1f)] // never easier to floor than in Normal
    public void The_resistance_to_punches_is_a_coefficient_of_Extreme_only(string level, string value, int errors, float used)
    {
        ContentDatabase content = One("""{ "levels": { "LEVEL": { "enemies": { "combat.balance": VALUE } } } }""".Replace("LEVEL", level).Replace("VALUE", value));
        Assert.Equal(errors, content.Diagnostics.Errors.Count());
        Assert.Equal(used, content.Difficulty!.Level(level)!.Coefficient(DifficultyKeys.Balance));
    }

    [Theory]
    [InlineData("""{ "stagger": 0.3, "recovery": 1.5, "actors": { "default": { "impact": 1 }, "thug": { "balance": 2 } } }""", null)]
    [InlineData("""{ "recovery": 0 }""", "'recovery' must be longer than 'stagger'")]
    [InlineData("""{ "stagger": 2 }""", "'recovery' must be longer than 'stagger'")]
    [InlineData("""{ "stagger": 0 }""", "'stagger' must be > 0")]
    [InlineData("""{ "recoil": -0.1 }""", "'recoil' must be 0 or more")]
    [InlineData("""{ "speedKept": { "extreme": 1.1 } }""", "'speedKept.extreme' must be between 0 and 1")]
    [InlineData("""{ "speedKept": { "easy": -0.1 } }""", "'speedKept.easy' must be between 0 and 1")]
    [InlineData("""{ "speedKept": { "nightmare": 0 } }""", "'speedKept.nightmare': unknown level")]
    [InlineData("""{ "actors": { "dog": { "balanceAt": { "hard": 0 } } } }""", "'actors.dog.balanceAt.hard' must be > 0")]
    [InlineData("""{ "actors": { "dog": { "balanceAt": { "normal": 2 } } } }""", "'balance' is the value of Normal")]
    [InlineData("""{ "actors": { "dog": { "balanceAt": { "nightmare": 2 } } } }""", "'actors.dog.balanceAt.nightmare'")]
    [InlineData("""{ "actors": { "player": { "stagger": 0 } } }""", "'actors.player.stagger' must be > 0")]
    [InlineData("""{ "actors": { "player": { "stagger": 1.5 } } }""", "'recovery' must be longer than 'actors.player.stagger'")]
    [InlineData("""{ "actors": { "player": { "staggerAt": { "easy": -1 } } } }""", "'actors.player.staggerAt.easy' must be > 0")]
    [InlineData("""{ "actors": { "player": { "staggerAt": { "easy": 2 } } } }""", "'recovery' must be longer than 'actors.player.staggerAt.easy'")]
    [InlineData("""{ "actors": { "player": { "staggerAt": { "normal": 0.2 } } } }""", "'stagger' is the value of Normal")]
    [InlineData("""{ "actors": { "player": { "respite": -0.1 } } }""", "'actors.player.respite' must be 0 or more")]
    [InlineData("""{ "actors": { "player": { "respite": 1.5 } } }""", "'actors.player.respite' must be 0 or more, and shorter than 'recovery'")]
    [InlineData("""{ "actors": null }""", "'actors' must be an object")]
    [InlineData("""{ "actors": { "thug": null } }""", "'actors.thug' must be an object")]
    [InlineData("""{ "actors": { "thug": { "impact": 0 } } }""", "'impact' must be > 0")]
    [InlineData("""{ "actors": { "thug": { "balance": -1 } } }""", "'balance' must be > 0")]
    public void The_punches_file_is_validated(string json, string? error)
    {
        ContentDatabase content = PunchesOnly(json);
        if (error is null)
        {
            Assert.Empty(content.Diagnostics.Errors);
            Assert.Equal(2f, content.Definitions.Punches!.ValuesOf("thug").Balance);
        }
        else
        {
            Assert.Contains(error, Assert.Single(content.Diagnostics.Errors).Message);
        }
    }

    [Fact]
    public void A_balance_per_level_on_the_player_is_reported_since_no_level_changes_it()
    {
        ContentDatabase content = PunchesOnly("""{ "actors": { "player": { "balance": 2, "balanceAt": { "hard": 5 } } } }""");
        Assert.Empty(content.Diagnostics.Errors);
        Assert.Contains(content.Diagnostics.Items, i => i.Message.Contains("'actors.player.balanceAt' is never read", StringComparison.Ordinal));
        content = PunchesOnly("""{ "actors": { "player": { "balance": 2 }, "dog": { "balanceAt": { "hard": 5 } } } }""");
        Assert.DoesNotContain(content.Diagnostics.Items, i => i.Message.Contains("is never read", StringComparison.Ordinal));
    }

    [Fact]
    public void A_character_listed_with_one_value_keeps_the_default_of_the_other_and_a_missing_default_is_one()
    {
        PunchSettings punches = PunchesOnly("""{ "actors": { "default": { "impact": 3, "balance": 2 }, "dog": { "balance": 0.5 }, "thug": { "impact": 4 } } }""").Definitions.Punches!;
        Assert.Equal(new TopDown.Core.World.StrikeValues(3f, 0.5f, 1f), punches.ValuesOf("dog"));
        Assert.Equal(new TopDown.Core.World.StrikeValues(4f, 2f, 1f), punches.ValuesOf("thug"));
        Assert.Equal(new TopDown.Core.World.StrikeValues(3f, 2f, 1f), punches.ValuesOf("guard"));
        Assert.Equal(TopDown.Core.World.StrikeValues.Standard, PunchesOnly("{}").Definitions.Punches!.ValuesOf("thug"));
    }

    [Fact]
    public void A_resistance_without_a_punches_file_is_said_to_have_no_effect() =>
        Assert.Contains(Warnings(One("""{ "levels": { "extreme": { "enemies": { "combat.balance": 4 } } } }""")), m => m.Contains("'combat.balance' has no effect"));

    [Fact]
    public void T2_frozen_values_are_those_without_difficulty_under_every_modifier_whose_effects_stay()
    {
        ContentDatabase content = Action04Support.Chain(withAction04: true);
        DefinitionSet definitions = content.Definitions;
        foreach (ModifierDefinition? modifier in definitions.Modifiers.Values.Prepend(null))
        {
            definitions.Difficulty = null;
            GameWorld plain = GameWorld.Create(content.Levels["i01_combinee"], definitions, seed: 7, modifier: modifier);
            definitions.Difficulty = Widest;
            GameWorld tuned = GameWorld.Create(content.Levels["i01_combinee"], definitions, seed: 7, modifier: modifier);
            Assert.Same(plain.Modifier, tuned.Modifier);
            Assert.Equal(plain.Actors.Count, tuned.Actors.Count);
            for (int i = 0; i < plain.Actors.Count; i++)
            {
                Actor before = plain.Actors[i], after = tuned.Actors[i];
                Assert.Same(before.Definition, after.Definition);
                if (after.Tuning is { } tuning)
                    Assert.DoesNotContain(tuning.Values, v => DifficultyKeys.Frozen.Contains(v.Key));
                Assert.Equal(plain.Ground!.ValuesOf(before).Reaction, tuned.Ground!.ValuesOf(after).Reaction);
                Assert.Equal(before.Definition.Ai.ReactionTime, after.Definition.Ai.ReactionTime);
                // The modifier keeps its own effect on the vision: the difficulty multiplies it, never replaces it.
                if (after.Brain is { } brain && before.Brain is { } reference)
                    Assert.Equal(reference.VisionRange * Widest.Coefficient(DifficultyKeys.VisionRange), brain.VisionRange, 3);
            }

            Assert.Null(tuned.Player.Tuning);
            Assert.Equal(plain.Ground!.ValuesOf(plain.Player), tuned.Ground!.ValuesOf(tuned.Player));
        }

        Assert.Equal(DifficultyKeys.Frozen.Count, DifficultyKeys.Frozen.Count(k => DifficultyKeys.Range(k) is null));
    }

    [Theory]
    [InlineData("noct_prototype")]
    [InlineData("noct_inspired")]
    [InlineData(null)]
    public void T11_the_shipped_profiles_have_no_difficulty(string? mod)
    {
        ContentDatabase content = Action04IdentityTraceTests.LoadFrom(Path.Combine(Action04Support.Root, "Mods"), mod is null ? [] : [mod]);
        Assert.Null(content.Difficulty);
        Assert.Null(content.Definitions.Difficulty);
        Assert.Empty(Directory.GetFiles(Path.Combine(Action04Support.Root, "Content"), "difficulty.json", SearchOption.AllDirectories));
        Assert.Empty(Directory.GetFiles(Path.Combine(Action04Support.Root, "Mods"), "difficulty.json", SearchOption.AllDirectories));
        Assert.Null(Action04Support.Chain(withAction04: false).Difficulty);
    }

    // ---------------- Wiring: every resolved value is the one the engine uses ----------------

    [Fact]
    public void The_camera_D_admits_threats_from_the_tuned_reach()
    {
        ContentDatabase content = Action04Support.Chain(withAction04: true);
        float Reach(DifficultyLevel level, out Actor gunman)
        {
            content.Definitions.Difficulty = level;
            GameWorld world = GameWorld.Create(content.Levels["i01_combinee"], content.Definitions, seed: 7);
            gunman = world.Actors.First(a => a.Weapon is { Definition.IsFirearm: true } && !a.IsPlayer);
            return world.Fairness!.Threats.ReachOf(gunman);
        }

        float normal = Reach(content.Difficulty!.Normal, out Actor seen);
        float vision = seen.Definition.Ai.VisionRange, weapon = seen.Weapon!.Definition.Range, radius = content.Definitions.Actors["player"].Radius;
        Assert.Equal(MathF.Min(weapon, vision) + radius, normal, 3);
        float easy = Reach(Easy, out _);
        Assert.Equal(MathF.Min(weapon, vision * 0.85f) + radius, easy, 3);
        Assert.True(easy < normal);
    }


    [Fact]
    public void Hearing_and_shared_alert_use_the_tuned_values()
    {
        // A noise 150 units from a guard facing away: heard with a radius of 160, not with 160 × 0.8 = 128.
        static AiState Heard(DifficultyLevel? level)
        {
            GameWorld world = GameWorld.Create(
                new LevelDefinitionBuilder(Room(20, 9), new Vector2(2, 2)).With(Enemy("guard", 10f, 5, facing: 0f)).Build(), Definitions(level));
            Actor guard = world.Actors[1];
            world.EmitNoise(guard.Position - new Vector2(150f, 0f), 160f, world.Player);
            world.Step(1f / 60f, default);
            return guard.Brain!.State;
        }

        Assert.NotEqual(AiState.Idle, Heard(null));
        Assert.Equal(Heard(null), Heard(DifficultyLevel.Neutral));
        Assert.Equal(AiState.Idle, Heard(Easy));

        // Shared alert: allies 200 units apart, radius 160 (× 1.5 = 240 in Hard).
        static int Alerted(DifficultyLevel? level)
        {
            GameWorld world = GameWorld.Create(
                new LevelDefinitionBuilder(Room(24, 9), new Vector2(2, 4)).With(Enemy("guard", 6f, 4, facing: 180f), Enemy("guard", 12.25f, 4, facing: 0f)).Build(),
                Definitions(level));
            // Before the first shot (reaction 0.3 s): only who was alerted counts.
            for (int i = 0; i < 10; i++) world.Step(1f / 60f, default);
            return world.Actors.Count(a => a.Brain?.State == AiState.Chase);
        }

        Assert.Equal(1, Alerted(null));
        Assert.Equal(1, Alerted(DifficultyLevel.Neutral));
        Assert.Equal(2, Alerted(Hard));
    }

    [Fact]
    public void The_resolution_draws_no_random_number()
    {
        DefinitionSet definitions = Definitions(Hard);
        GameWorld tuned = World(definitions);
        GameWorld plain = World(Definitions(null));
        for (int i = 0; i < 300; i++)
        {
            tuned.Step(1f / 60f, default);
            plain.Step(1f / 60f, default);
        }

        Assert.Equal(Action04IdentityTraceTests.Draws(plain), Action04IdentityTraceTests.Draws(tuned));
    }
}

internal static class Action04Support
{
    public static string Root
    {
        get
        {
            var d = new DirectoryInfo(AppContext.BaseDirectory);
            while (d is not null && !File.Exists(Path.Combine(d.FullName, "TopDown.slnx"))) d = d.Parent;
            return d?.FullName ?? throw new InvalidOperationException("Repository root not found.");
        }
    }

    private static readonly Lazy<ContentDatabase> ShippedContent = new(() =>
        Action04IdentityTraceTests.LoadFrom(Path.Combine(Root, "Mods"), []));

    public static ContentDatabase Shipped() => ShippedContent.Value;

    public static ContentDatabase Chain(bool withAction04) => Action04IdentityTraceTests.LoadFrom(
        Path.Combine(Root, "tools", "Prototypes"), withAction04 ? [.. Action04IdentityTraceTests.Chain, "action04"] : Action04IdentityTraceTests.Chain);

    /// <summary>Every actor definition and the floor rules, serialised: equal before and after means nothing was written.</summary>
    public static string Snapshot(DefinitionSet definitions)
    {
        var options = new JsonSerializerOptions { IncludeFields = false, WriteIndented = false };
        return JsonSerializer.Serialize(definitions.Actors.OrderBy(p => p.Key, StringComparer.Ordinal).ToDictionary(), options)
            + JsonSerializer.Serialize(definitions.Ground, options)
            + JsonSerializer.Serialize(definitions.Modifiers.OrderBy(p => p.Key, StringComparer.Ordinal).ToDictionary(), options);
    }
}
