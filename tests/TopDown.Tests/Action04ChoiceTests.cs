using TopDown.Content;
using TopDown.Core.Definitions;
using TopDown.Core.Difficulty;
using TopDown.Core.World;
using TopDown.Desktop;

namespace TopDown.Tests;

/// <summary>
/// ACTION-04/E2 (mengpo1/pain#56): the choice of the difficulty and its persistence (T9), the opt-in (T11). Normal is the
/// only level shipped; the other names come from the neutral fixture <c>Data/Action04/a04_choice_neutral</c> (four levels,
/// no coefficient) or from catalogs built here. The play screen captures <see cref="DifficultySelection.Active"/> when a level
/// starts and gives it to <see cref="DifficultySelection.CreateWorld"/> on every restart; these tests drive that sequence.
/// </summary>
public class Action04ChoiceTests
{
    private const string Fixture = "a04_choice_neutral";

    private static readonly Lazy<ContentDatabase> NeutralContent = new(() =>
        Action04IdentityTraceTests.LoadFrom(Action04IdentityTraceTests.FixtureRoot(includeChain: false), [Fixture]));

    private static ContentDatabase Neutral() => NeutralContent.Value;

    private static DifficultyCatalog Catalog(params string[] names) =>
        new(names.ToDictionary(n => n, n => new DifficultyLevel(n, new Dictionary<string, float>())));

    private static DifficultyCatalog FourLevels() => Neutral().Difficulty!;

    private sealed class Warnings
    {
        public List<string> Items { get; } = new();
        public void Add(string message) => Items.Add(message);
    }

    private static (DifficultySelection Selection, Warnings Warnings) Selection(string? commandLine = null)
    {
        var warnings = new Warnings();
        return (new DifficultySelection(commandLine, warnings.Add), warnings);
    }

    /// <summary>A settings file in a folder of its own, written and read back as the game does.</summary>
    private sealed class SettingsFile : IDisposable
    {
        private readonly string _directory = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "pain-a04-e2-" + Guid.NewGuid().ToString("N"));

        public SettingsFile(string? content = null)
        {
            Directory.CreateDirectory(_directory);
            if (content is not null) File.WriteAllText(Path, content);
        }

        public string Path => System.IO.Path.Combine(_directory, "settings.json");
        public string Text => File.ReadAllText(Path);
        public UserSettings Load() => UserSettings.Load(Path);

        public void Dispose()
        {
            try { Directory.Delete(_directory, true); } catch (IOException) { }
        }
    }

    // ---------------- Opt-in: no catalog, no setting (T11) ----------------

    [Theory]
    [InlineData("action")]
    [InlineData("noct")]
    [InlineData("signal")]
    public void A_shipped_profile_has_no_catalog_so_no_setting(string profile)
    {
        ContentDatabase content = Action04IdentityTraceTests.LoadFrom(Path.Combine(Action04Support.Root, "Mods"),
            profile switch { "noct" => ["noct_prototype"], "signal" => ["noct_inspired"], _ => [] });
        var settings = new UserSettings();
        (DifficultySelection selection, Warnings warnings) = Selection();

        selection.Load(content.Difficulty, settings, profile);

        Assert.Null(content.Difficulty);
        Assert.False(selection.Offered);
        Assert.Null(selection.Active);
        Assert.False(selection.Cycle(1, settings, profile));
        Assert.Empty(settings.Difficulty);
        Assert.Empty(warnings.Items);
    }

    [Fact]
    public void Without_catalog_a_saved_choice_is_neither_read_nor_rewritten()
    {
        var settings = new UserSettings { Difficulty = { ["action"] = "hard", ["noct"] = "nightmare" } };
        (DifficultySelection selection, Warnings warnings) = Selection();

        selection.Load(null, settings, "noct");

        Assert.Null(selection.Active);
        Assert.Null(selection.Warning);
        Assert.Empty(warnings.Items);
        Assert.Equal(new Dictionary<string, string> { ["action"] = "hard", ["noct"] = "nightmare" }, settings.Difficulty);
    }

    [Fact]
    public void Without_catalog_the_command_line_is_ignored_with_a_warning()
    {
        (DifficultySelection selection, Warnings warnings) = Selection("hard");

        selection.Load(null, new UserSettings(), "action");

        Assert.Null(selection.Active);
        Assert.Single(warnings.Items);
        Assert.Contains("ignored", warnings.Items[0], StringComparison.Ordinal);
    }

    [Fact]
    public void The_integration_chain_with_action04_offers_the_four_levels_normal_first()
    {
        ContentDatabase content = Action04Support.Chain(withAction04: true);
        var settings = new UserSettings();
        (DifficultySelection selection, _) = Selection();

        selection.Load(content.Difficulty, settings, "action");

        Assert.True(selection.Offered);
        Assert.Same(content.Difficulty!.Normal, selection.Active);
        Assert.Equal(["easy", "normal", "hard", "extreme"], content.Difficulty.Names);
        Assert.Empty(settings.Difficulty);
        Assert.True(selection.Cycle(1, settings, "action"));
        Assert.Equal("hard", selection.Active!.Name);
        Assert.Equal("hard", settings.Difficulty["action"]);
    }

    [Fact]
    public void A_catalog_with_normal_alone_leaves_nothing_to_choose()
    {
        var settings = new UserSettings();
        (DifficultySelection selection, _) = Selection();
        selection.Load(Catalog("normal"), settings, "action");
        Assert.False(selection.Cycle(1, settings, "action"));
        Assert.False(selection.Cycle(-1, settings, "action"));
        Assert.Empty(settings.Difficulty);
        Assert.Equal("normal", selection.Active!.Name);
    }

    [Fact]
    public void The_integration_chain_without_action04_has_no_setting()
    {
        ContentDatabase content = Action04Support.Chain(withAction04: false);
        (DifficultySelection selection, _) = Selection();
        selection.Load(content.Difficulty, new UserSettings(), "action");
        Assert.False(selection.Offered);
        Assert.Null(selection.Active);
    }

    [Fact]
    public void The_action04_pack_names_every_text_of_the_choice_in_both_languages()
    {
        ContentDatabase content = Action04Support.Chain(withAction04: true);
        string[] keys =
        [
            "menu.difficulty", "difficulty.easy", "difficulty.normal", "difficulty.hard", "difficulty.extreme",
            "difficulty.nextLevel", "difficulty.nextGame", "difficulty.endHint", "difficulty.unavailable", "difficulty.commandLine",
        ];
        foreach (string language in new[] { "fr", "en" })
        {
            Localizer texts = content.CreateLocalizer(language);
            Assert.Equal(language, texts.Language);
            foreach (string key in keys) Assert.True(texts.Has(key), $"{language}: {key}");
        }

        Assert.Equal("Difficile", DifficultySelection.Label(content.CreateLocalizer("fr"), new DifficultyLevel("hard", new Dictionary<string, float>())));
        // A level the locale does not name keeps its name; a text the locale does not have gets the English fallback.
        Localizer bare = Action04Support.Shipped().CreateLocalizer("fr");
        Assert.Equal("hard", DifficultySelection.Label(bare, new DifficultyLevel("hard", new Dictionary<string, float>())));
        Assert.Equal("Difficulty 'x' is not available: Normal",
            DifficultySelection.Text(bare, "difficulty.unavailable", "Difficulty '{level}' is not available: Normal", ("level", "x")));
    }

    // ---------------- Default, persistence per profile (T9) ----------------

    [Fact]
    public void Normal_is_the_default()
    {
        (DifficultySelection selection, Warnings warnings) = Selection();
        selection.Load(FourLevels(), new UserSettings(), "action");

        Assert.Same(FourLevels().Normal, selection.Active);
        Assert.Equal("default", selection.Source);
        Assert.Null(selection.Warning);
        Assert.Empty(warnings.Items);
    }

    [Theory]
    [InlineData("""{ "profile": "action", "zoom": 1.2 }""")]
    [InlineData("""{ "difficulty": null }""")]
    [InlineData("""{ "difficulty": {} }""")]
    [InlineData("""{ "difficulty": { "action": "" } }""")]
    public void A_settings_file_without_a_choice_gives_normal(string json)
    {
        using var file = new SettingsFile(json);
        UserSettings settings = file.Load();
        (DifficultySelection selection, Warnings warnings) = Selection();

        selection.Load(FourLevels(), settings, "action");

        Assert.NotNull(settings.Difficulty);
        Assert.Same(FourLevels().Normal, selection.Active);
        Assert.Empty(warnings.Items);
    }

    [Fact]
    public void The_choice_survives_saving_and_reloading()
    {
        using var file = new SettingsFile();
        UserSettings settings = file.Load();
        (DifficultySelection first, _) = Selection();
        first.Load(FourLevels(), settings, "action");

        Assert.True(first.Cycle(1, settings, "action"));
        Assert.Equal("hard", first.Active!.Name);
        settings.Save(file.Path);

        UserSettings reread = file.Load();
        Assert.Equal("hard", reread.Difficulty["action"]);
        (DifficultySelection second, Warnings warnings) = Selection();
        second.Load(FourLevels(), reread, "action");
        Assert.Same(FourLevels().Level("hard"), second.Active);
        Assert.Equal("saved", second.Source);
        Assert.Empty(warnings.Items);
    }

    [Fact]
    public void Each_profile_keeps_its_own_choice()
    {
        var settings = new UserSettings();
        (DifficultySelection selection, _) = Selection();

        selection.Load(FourLevels(), settings, "action");
        selection.Cycle(-1, settings, "action");
        Assert.Equal("easy", selection.Active!.Name);

        selection.Load(FourLevels(), settings, "other");
        Assert.Same(FourLevels().Normal, selection.Active);
        selection.Cycle(1, settings, "other");
        selection.Cycle(1, settings, "other");
        Assert.Equal("extreme", selection.Active!.Name);

        selection.Load(FourLevels(), settings, "action");
        Assert.Equal("easy", selection.Active!.Name);
        Assert.Equal(new Dictionary<string, string> { ["action"] = "easy", ["other"] = "extreme" }, settings.Difficulty);
    }

    [Fact]
    public void The_choice_goes_round_the_levels_of_the_catalog_in_order()
    {
        var settings = new UserSettings();
        (DifficultySelection selection, _) = Selection();
        selection.Load(FourLevels(), settings, "action");

        var forward = new List<string>();
        for (int i = 0; i < 4; i++)
        {
            selection.Cycle(1, settings, "action");
            forward.Add(selection.Active!.Name);
        }

        Assert.Equal(["hard", "extreme", "easy", "normal"], forward);
        selection.Cycle(-1, settings, "action");
        Assert.Equal("easy", selection.Active!.Name);
        Assert.Equal("easy", settings.Difficulty["action"]);
        Assert.Equal("choice", selection.Source);
        Assert.False(selection.Cycle(0, settings, "action"));
        Assert.Equal("easy", selection.Active!.Name);
    }

    [Fact]
    public void The_choice_skips_the_levels_the_catalog_does_not_have()
    {
        var settings = new UserSettings();
        (DifficultySelection selection, _) = Selection();
        selection.Load(Catalog("normal", "extreme"), settings, "action");

        selection.Cycle(1, settings, "action");
        Assert.Equal("extreme", selection.Active!.Name);
        selection.Cycle(1, settings, "action");
        Assert.Equal("normal", selection.Active!.Name);
    }

    // ---------------- Unavailable level: Normal with a warning (T9) ----------------

    [Theory]
    [InlineData("hard")]      // a level a mod removed
    [InlineData("nightmare")] // a name that is no level at all
    public void A_saved_level_no_longer_available_gives_normal_with_a_warning_and_is_kept(string saved)
    {
        var settings = new UserSettings { Difficulty = { ["action"] = saved } };
        (DifficultySelection selection, Warnings warnings) = Selection();

        selection.Load(Catalog("normal", "easy"), settings, "action");

        Assert.Equal("normal", selection.Active!.Name);
        Assert.Equal("fallback", selection.Source);
        Assert.Equal(saved, selection.Warning);
        Assert.Single(warnings.Items);
        Assert.Contains(saved, warnings.Items[0], StringComparison.Ordinal);
        Assert.Contains("Normal", warnings.Items[0], StringComparison.Ordinal);
        // Kept: the level comes back with the pack that brings it.
        Assert.Equal(saved, settings.Difficulty["action"]);
        if (saved == "hard")
        {
            selection.Load(FourLevels(), settings, "action");
            Assert.Equal("hard", selection.Active!.Name);
            Assert.Null(selection.Warning);
        }
    }

    [Fact]
    public void A_choice_made_after_a_fallback_clears_the_warning()
    {
        var settings = new UserSettings { Difficulty = { ["action"] = "hard" } };
        (DifficultySelection selection, _) = Selection();
        selection.Load(Catalog("normal", "easy"), settings, "action");

        selection.Cycle(-1, settings, "action");

        Assert.Equal("easy", selection.Active!.Name);
        Assert.Null(selection.Warning);
        Assert.Equal("easy", settings.Difficulty["action"]);
    }

    // ---------------- --difficulty (T9) ----------------

    [Fact]
    public void The_command_line_wins_for_the_session_without_overwriting_the_saved_choice()
    {
        using var file = new SettingsFile("""{ "difficulty": { "action": "easy" } }""");
        UserSettings settings = file.Load();
        (DifficultySelection selection, Warnings warnings) = Selection("hard");

        selection.Load(FourLevels(), settings, "action");
        Assert.Equal("hard", selection.Active!.Name);
        Assert.Equal("command line", selection.Source);
        Assert.Empty(warnings.Items);

        // Anything else the game saves meanwhile leaves the choice of the profile as it was.
        settings.Zoom = 1.3f;
        settings.Save(file.Path);
        Assert.Equal("easy", file.Load().Difficulty["action"]);

        // Reloading the profile (F9, another profile and back) still plays the command line's level.
        selection.Load(FourLevels(), settings, "action");
        Assert.Equal("hard", selection.Active!.Name);
    }

    [Theory]
    [InlineData("HARD")]
    [InlineData(" hard ")]
    public void The_command_line_name_is_read_without_case_or_spaces(string asked)
    {
        (DifficultySelection selection, Warnings warnings) = Selection(asked);
        selection.Load(FourLevels(), new UserSettings(), "action");
        Assert.Equal("hard", selection.Active!.Name);
        Assert.Empty(warnings.Items);
    }

    [Theory]
    [InlineData("hard")]
    [InlineData("nightmare")]
    public void An_unavailable_command_line_level_gives_normal_with_a_warning(string asked)
    {
        var settings = new UserSettings { Difficulty = { ["action"] = "easy" } };
        (DifficultySelection selection, Warnings warnings) = Selection(asked);

        selection.Load(Catalog("normal", "easy"), settings, "action");

        Assert.Equal("normal", selection.Active!.Name);
        Assert.Equal(asked, selection.Warning);
        Assert.Single(warnings.Items);
        Assert.Contains("--difficulty", warnings.Items[0], StringComparison.Ordinal);
        Assert.Equal("easy", settings.Difficulty["action"]);
    }

    [Fact]
    public void A_choice_in_the_game_replaces_the_command_line_and_is_saved()
    {
        var settings = new UserSettings { Difficulty = { ["action"] = "easy" } };
        (DifficultySelection selection, _) = Selection("extreme");
        selection.Load(FourLevels(), settings, "action");

        Assert.True(selection.Cycle(-1, settings, "action"));

        Assert.Equal("hard", selection.Active!.Name);
        Assert.Null(selection.CommandLine);
        Assert.Equal("hard", settings.Difficulty["action"]);
        selection.Load(FourLevels(), settings, "action");
        Assert.Equal("hard", selection.Active!.Name);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    public void An_empty_command_line_is_no_command_line(string? asked)
    {
        (DifficultySelection selection, _) = Selection(asked);
        Assert.Null(selection.CommandLine);
    }

    // ---------------- Next level, restart (A4, T9) ----------------

    [Fact]
    public void A_restart_keeps_the_level_started_at_and_the_next_level_takes_the_new_choice()
    {
        ContentDatabase content = Neutral();
        LevelDefinition first = content.PlayableCampaign[0], second = content.PlayableCampaign[1];
        var settings = new UserSettings();
        (DifficultySelection selection, _) = Selection();
        selection.Load(content.Difficulty, settings, "action");
        selection.Cycle(1, settings, "action");

        // The play screen captures the active level when the level starts.
        DifficultyLevel? started = selection.Active;
        GameWorld attempt1 = DifficultySelection.CreateWorld(first, content.Definitions, 7919, ModifierDefinition.None, started);
        Assert.Equal("hard", attempt1.Difficulty!.Name);

        // End-of-level screen: the player picks another level, then restarts this one (R).
        selection.Cycle(1, settings, "action");
        Assert.Equal("extreme", selection.Active!.Name);
        GameWorld attempt2 = DifficultySelection.CreateWorld(first, content.Definitions, 2 * 7919, ModifierDefinition.None, started);
        Assert.Same(started, attempt2.Difficulty);

        // Next level: a new play screen, a new capture.
        GameWorld next = DifficultySelection.CreateWorld(second, content.Definitions, 7919, ModifierDefinition.None, selection.Active);
        Assert.Equal("extreme", next.Difficulty!.Name);
        Assert.Equal("extreme", settings.Difficulty["action"]);
    }

    [Fact]
    public void Every_enemy_of_a_world_gets_the_level_it_was_created_with()
    {
        ContentDatabase content = Neutral();
        LevelDefinition level = content.PlayableCampaign[0];

        // Neutral level of the fixture: nothing to resolve, as Normal.
        GameWorld neutral = DifficultySelection.CreateWorld(level, content.Definitions, 1, ModifierDefinition.None, content.Difficulty!.Level("hard"));
        Assert.All(neutral.Actors, actor => Assert.Null(actor.Tuning));

        // A level built here with one coefficient (never shipped): every enemy of the world gets it, the player never.
        var tuned = new DifficultyLevel("hard", new Dictionary<string, float> { [DifficultyKeys.Hearing] = 1.5f });
        GameWorld world = DifficultySelection.CreateWorld(level, content.Definitions, 1, ModifierDefinition.None, tuned);
        Actor[] enemies = world.Actors.Where(a => a != world.Player && world.Player.IsHostileTo(a)).ToArray();

        Assert.NotEmpty(enemies);
        Assert.Same(tuned, world.Difficulty);
        Assert.All(enemies, enemy => Assert.Equal(enemy.Definition.Ai.HearingMultiplier * 1.5f, enemy.Tuning!.Get(DifficultyKeys.Hearing, -1f), 5));
        Assert.Null(world.Player.Tuning);
    }

    private static Func<LevelDefinition, DefinitionSet, int, ModifierDefinition?, GameWorld> Through(DifficultyLevel? difficulty) =>
        (level, definitions, seed, modifier) => DifficultySelection.CreateWorld(level, definitions, seed, modifier, difficulty);

    [Fact]
    public void Creating_a_world_leaves_the_shared_definitions_as_loaded()
    {
        ContentDatabase content = Neutral();
        DifficultyLevel? loaded = content.Definitions.Difficulty;
        GameWorld world = DifficultySelection.CreateWorld(content.PlayableCampaign[0], content.Definitions, 1, ModifierDefinition.None, content.Difficulty!.Level("extreme"));

        Assert.Equal("extreme", world.Difficulty!.Name);
        Assert.Same(loaded, content.Definitions.Difficulty);
        Assert.Same(content.Difficulty.Normal, content.Definitions.Difficulty);
    }

    [Fact]
    public void Without_catalog_the_worlds_are_those_of_before()
    {
        ContentDatabase content = Action04Support.Shipped();
        LevelDefinition level = content.PlayableCampaign[0];

        GameWorld world = DifficultySelection.CreateWorld(level, content.Definitions, 1, ModifierDefinition.None, null);

        Assert.Null(world.Difficulty);
        Assert.All(world.Actors, actor => Assert.Null(actor.Tuning));
        Assert.Equal(Action04IdentityTraceTests.Trace(content, level, null, sturdy: false),
            Action04IdentityTraceTests.Trace(content, level, null, sturdy: false, Through(null)));
    }

    /// <summary>Normal reached through the choice plays exactly as the integration chain without any difficulty.json.</summary>
    [Theory]
    [InlineData(null)]
    [InlineData("nightmare")]
    public void Normal_chosen_in_the_game_plays_as_the_chain_without_difficulty(string? commandLine)
    {
        ContentDatabase without = Action04Support.Chain(withAction04: false);
        ContentDatabase with = Action04Support.Chain(withAction04: true);
        Action04IdentityTraceTests.SetAsideTheAskedChanges(with);
        (DifficultySelection selection, _) = Selection(commandLine); // no such level: Normal with a warning
        selection.Load(with.Difficulty, new UserSettings(), "action");
        Assert.Same(with.Difficulty!.Normal, selection.Active);

        foreach (string id in new[] { "i01_combinee", "first_night" })
        {
            string reference = Action04IdentityTraceTests.Trace(without, without.Levels[id], null, sturdy: true);
            Assert.Equal(reference, Action04IdentityTraceTests.Trace(with, with.Levels[id], null, sturdy: true, Through(selection.Active)));
        }
    }

    [Fact]
    public void A_neutral_level_other_than_normal_plays_exactly_as_normal()
    {
        ContentDatabase content = Neutral();
        LevelDefinition level = content.PlayableCampaign[0];
        string normal = Action04IdentityTraceTests.Trace(content, level, null, sturdy: false, Through(content.Difficulty!.Normal));
        foreach (string name in new[] { "easy", "hard", "extreme" })
            Assert.Equal(normal, Action04IdentityTraceTests.Trace(content, level, null, sturdy: false, Through(content.Difficulty.Level(name))));
    }

    // ---------------- The settings file ----------------

    [Fact]
    public void A_settings_file_gets_no_difficulty_key_until_a_choice_is_made()
    {
        using var file = new SettingsFile();
        UserSettings settings = file.Load();
        (DifficultySelection selection, _) = Selection();

        // A profile without catalog: the game saves other settings, no "difficulty" key appears.
        selection.Load(null, settings, "noct");
        settings.Zoom = 1.2f;
        settings.Save(file.Path);
        Assert.DoesNotContain("difficulty", file.Text, StringComparison.OrdinalIgnoreCase);

        // Normal by default with a catalog: still nothing written.
        selection.Load(FourLevels(), settings, "action");
        settings.Save(file.Path);
        Assert.DoesNotContain("difficulty", file.Text, StringComparison.OrdinalIgnoreCase);

        selection.Cycle(1, settings, "action");
        settings.Save(file.Path);
        Assert.Contains("\"difficulty\"", file.Text, StringComparison.Ordinal);
        Assert.Equal("hard", file.Load().Difficulty["action"]);
    }
}
