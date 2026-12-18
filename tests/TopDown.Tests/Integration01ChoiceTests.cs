using TopDown.Content;
using TopDown.Core.Ground;
using TopDown.Desktop.Ui;

namespace TopDown.Tests;

/// <summary>
/// INTEGRATION-01/E1 (mengpo1/pain#48): e4-15 is the floor pack's default, e3 and e4-125 stay comparators, and an
/// explicit choice is never overwritten (launch option, N key, restart). And T8: the status banners of the two packs
/// no longer overlap (S3).
/// </summary>
public class Integration01ChoiceTests
{
    private static readonly Lazy<ContentDatabase> Floor = new(() => Action03E3Support.Load("action03", "action03e1", "action03e2", "action03e3", "action03e4"));

    private static GroundCatalog Catalog => Floor.Value.Ground!;

    [Fact]
    public void Without_a_choice_the_floor_rules_are_e4_15()
    {
        GroundSettings settings = new GroundChoice().Resolve(Catalog)!;
        Assert.Equal(0.15f, settings.Struggle.AttackerStep);
        Assert.Equal(0.15f, settings.Struggle.DefenderStep);
    }

    [Theory]
    [InlineData("e3", 0.1f)]
    [InlineData("e4-125", 0.125f)]
    [InlineData("e4-15", 0.15f)]
    public void An_explicit_preset_is_kept_across_restarts(string preset, float step)
    {
        var choice = new GroundChoice { Preset = preset };
        for (int restart = 0; restart < 3; restart++)
        {
            GroundSettings settings = choice.Resolve(Catalog)!;
            Assert.Equal(step, settings.Struggle.AttackerStep);
            Assert.Equal(step, settings.Struggle.DefenderStep);
            Assert.Equal(preset, choice.Preset);
        }

        // G off then on again (both restart the level): the preset stays.
        choice.Enabled = false;
        Assert.Null(choice.Resolve(Catalog));
        choice.Enabled = true;
        Assert.Equal(step, choice.Resolve(Catalog)!.Struggle.AttackerStep);
        Assert.Equal(preset, choice.Preset);
    }

    [Fact]
    public void The_N_key_goes_through_every_preset_and_back_to_the_default()
    {
        var choice = new GroundChoice();
        var seen = new List<string?> { choice.Preset };
        for (int i = 0; i < Catalog.Presets.Count; i++)
        {
            choice.NextPreset(Catalog);
            seen.Add(choice.Preset);
        }

        Assert.Equal([null, .. Catalog.Presets.Select(p => p.Name)], seen);
        Assert.Contains("e3", seen);
        Assert.Contains("e4-125", seen);
        choice.NextPreset(Catalog);
        Assert.Null(choice.Preset);
        Assert.Equal(0.15f, choice.Resolve(Catalog)!.Struggle.AttackerStep);
    }

    [Fact]
    public void An_unknown_preset_falls_back_to_the_default_and_is_forgotten()
    {
        var choice = new GroundChoice { Preset = "nope" };
        Assert.Equal(0.15f, choice.Resolve(Catalog)!.Struggle.AttackerStep);
        Assert.Null(choice.Preset);
    }

    // ------------------------------------------------------------------ T8, S3

    [Theory]
    [InlineData(1f)]
    [InlineData(1.5f)]
    [InlineData(2f)]
    [InlineData(3f)]
    public void The_two_banners_do_not_overlap(float scale)
    {
        // A line of text takes at most 1.3 times its size, plus a one-unit shadow.
        float height = (DiagnosticBanners.TextSize * 1.3f + 1f) * scale;
        float ground = DiagnosticBanners.GroundTop(scale), fairness = DiagnosticBanners.FairnessTop(scale, groundBanner: true);
        Assert.True(fairness >= ground + height, $"{ground} + {height} > {fairness}");
    }

    [Fact]
    public void Each_banner_alone_keeps_its_place()
    {
        Assert.Equal(8f, DiagnosticBanners.GroundTop(1f));
        Assert.Equal(6f, DiagnosticBanners.FairnessTop(1f, groundBanner: false));
        Assert.Equal(12f, DiagnosticBanners.FairnessTop(2f, groundBanner: false));
    }
}
