using System.Text.Json;
using TopDown.Content;
using TopDown.Core.Definitions;

namespace TopDown.Tests;

/// <summary>
/// What each profile offers in its menu, and what it can still start from the command line (SIGNAL-01B,
/// mengpo1/pain#18). The menu lists the playable campaign, then the playable extra levels (MenuScreen.LevelItems).
/// <c>--level &lt;id&gt;</c> starts any loaded valid level: in the campaign, the campaign from there; otherwise that
/// level alone (GameHost.CreateFirstScreen). A level loaded but not offered is a technical launch.
/// </summary>
public class ProfileMenuTests
{
    private static string RepositoryRoot
    {
        get
        {
            string? directory = AppContext.BaseDirectory;
            while (directory is not null && !File.Exists(Path.Combine(directory, "TopDown.slnx")))
                directory = Path.GetDirectoryName(directory);
            return directory ?? throw new InvalidOperationException("Repository root not found.");
        }
    }

    /// <summary>The mods of each profile, as Content/profiles.json declares them.</summary>
    private static Dictionary<string, string[]> Profiles()
    {
        using JsonDocument document = JsonDocument.Parse(File.ReadAllText(Path.Combine(RepositoryRoot, "Content", "profiles.json")),
            new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true });
        return document.RootElement.GetProperty("profiles").EnumerateArray().ToDictionary(
            p => p.GetProperty("id").GetString()!,
            p => p.GetProperty("mods").EnumerateArray().Select(m => m.GetString()!).ToArray());
    }

    private static ContentDatabase Load(string profile) => ContentLoader.Load(new ContentLoadOptions
    {
        ContentRoot = Path.Combine(RepositoryRoot, "Content"),
        ModsRoot = Path.Combine(RepositoryRoot, "Mods"),
        EnabledMods = Profiles()[profile],
    });

    [Fact]
    public void The_three_profiles_are_the_action_pack_and_one_thermal_pack_each()
    {
        Dictionary<string, string[]> profiles = Profiles();

        Assert.Equal(["action", "noct", "signal"], profiles.Keys);
        Assert.Empty(profiles["action"]);
        Assert.Equal(["noct_prototype"], profiles["noct"]);
        Assert.Equal(["noct_inspired"], profiles["signal"]);
    }

    /// <summary>The exact menu of each profile: Action and Noct as before, Signal its two levels only.</summary>
    [Theory]
    [InlineData("action", new[] { "first_night", "warehouse", "offices" }, new[] { "arena", "demo" })]
    [InlineData("noct", new[] { "installation" }, new[] { "noct_demo" })]
    [InlineData("signal", new[] { "outpost", "tunnels" }, new string[0])]
    public void Each_profile_offers_exactly_its_menu(string profile, string[] campaign, string[] extraLevels)
    {
        ContentDatabase content = Load(profile);

        Assert.Equal(campaign, content.PlayableCampaign.Select(l => l.Id));
        Assert.Equal(extraLevels, content.PlayableExtraLevels.Select(l => l.Id));
        // As declared: nothing missing or invalid is silently dropped, and no invalid level is listed.
        Assert.Equal(campaign, content.Game.Campaign);
        Assert.Equal(extraLevels, content.Game.ExtraLevels);
        Assert.Empty(content.InvalidLevels);
    }

    /// <summary>
    /// <c>--profile signal --level demo</c> (or <c>arena</c>) still starts the level, alone, as before: loaded,
    /// valid, outside the campaign. It is a hybrid technical launch: Signal's rules and thermal theme, the action
    /// pack's level, art and music (the exceptions of a command-line launch, see docs/content.md).
    /// </summary>
    [Theory]
    [InlineData("demo")]
    [InlineData("arena")]
    public void Signal_still_starts_the_action_demo_and_arena_from_the_command_line(string id)
    {
        ContentDatabase signal = Load("signal");
        ContentDatabase action = Load("action");

        Assert.True(signal.Levels.TryGetValue(id, out LevelDefinition? level));
        Assert.DoesNotContain(id, signal.InvalidLevels);
        Assert.DoesNotContain(id, signal.PlayableCampaign.Select(l => l.Id));
        Assert.DoesNotContain(id, signal.PlayableExtraLevels.Select(l => l.Id));
        // The same level as the action pack's: its own file, unchanged by the Signal pack.
        Assert.Equal(action.Levels[id].Props.Count, level.Props.Count);
        Assert.Equal(action.Levels[id].Map, level.Map);
        Assert.Equal("thermal", signal.Game.Theme);
        Assert.Equal("music.action", level.Music);
        Assert.Equal("base", signal.Assets.Sounds[level.Music!].PackId);
    }

    /// <summary>Signal's own levels keep their music and ambience, from the Signal pack.</summary>
    [Theory]
    [InlineData("outpost")]
    [InlineData("tunnels")]
    public void Signal_s_own_levels_keep_their_music_and_ambience(string id)
    {
        ContentDatabase signal = Load("signal");
        LevelDefinition level = signal.Levels[id];

        Assert.Equal("music.dread", level.Music);
        Assert.Equal("ambience.drone", level.Ambience);
        Assert.Equal("noct_inspired", signal.Assets.Sounds["music.dread"].PackId);
        Assert.Equal("noct_inspired", signal.Assets.Sounds["ambience.drone"].PackId);
        Assert.Equal("music.dread", signal.Game.MenuMusic);
    }
}
