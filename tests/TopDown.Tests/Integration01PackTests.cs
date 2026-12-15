using System.Numerics;
using TopDown.Content;
using TopDown.Core.Definitions;
using TopDown.Core.World;

namespace TopDown.Tests;

/// <summary>
/// INTEGRATION-01/E1 (mengpo1/pain#48), T4 and T5 on the small combining pack <c>tools/Prototypes/integration01</c>.
/// T4: its menu is the deduplicated union of the scenes of both chains (S4), each list in its own order, and the packs
/// alone are untouched. T5: in its combined scene (a gunman seen from afar, an attacker at contact), the view chosen
/// by D stays as wide while the player struggles on the floor (I6), and a gunman put on the floor stops widening it
/// only because the shipped rules make him drop his gun (I7: dropWeaponOnKnockdown).
/// </summary>
public class Integration01PackTests
{
    private const float Dt = 1f / 60f;

    private static readonly string[] CameraPacks = ["action02"];
    private static readonly string[] FloorPacks = ["action03", "action03e1", "action03e2", "action03e3", "action03e4"];
    private static readonly string[] AllPacks = [.. CameraPacks, .. FloorPacks, "integration01"];

    private static readonly Lazy<ContentDatabase> Combined = new(() => Action03E3Support.Load(AllPacks));

    // The lists of the source heads, written out: a change to either pack must be carried to the union on purpose.
    private static readonly string[] CameraList =
        ["arena", "demo", "a02_hall", "a02_hall_one", "a02_hall_crowd", "a02_hall_empty", "a02_corridors", "a02_sight", "a02_opposed"];

    private static readonly string[] FloorList =
    [
        "arena", "demo", "a03_banc", "a03_porte", "a03_duel", "a03_agresseur", "a03_groupe", "a03_chien", "a03e1_lateral",
        "a03e1_maintien", "a03e1_double", "a03e1_ia", "a03e1_reveil", "a03e1_mur", "a03e1_groupe", "a03e2_duo", "a03e2_coup_bas",
        "a03e2_retournement", "a03e2_retournement_ia", "a03e2_coin", "a03e2_armes", "a03e2_tiers", "a03e3_interruptions",
    ];

    // ---- T4: union of the scenes (S4) ----

    [Fact]
    public void Each_chain_alone_keeps_its_own_list()
    {
        Assert.Equal(CameraList, Action03E3Support.Load(CameraPacks).Game.ExtraLevels);
        Assert.Equal(FloorList, Action03E3Support.Load(FloorPacks).Game.ExtraLevels);
    }

    [Fact]
    public void The_combined_menu_is_the_union_of_both_lists_in_a_stable_order()
    {
        List<string> menu = Combined.Value.Game.ExtraLevels;
        string[] expected = [.. CameraList, .. FloorList.Where(id => !CameraList.Contains(id)), "i01_combinee"];
        Assert.Equal(expected, menu);
        Assert.Equal(menu.Count, menu.Distinct(StringComparer.Ordinal).Count());
        Assert.True(IsSubsequence(CameraList, menu), "the camera scenes keep their order");
        Assert.True(IsSubsequence(FloorList, menu), "the floor scenes keep their order");
    }

    [Fact]
    public void Every_scene_of_the_combined_menu_loads_and_plays()
    {
        ContentDatabase content = Combined.Value;
        Assert.Empty(content.Diagnostics.Errors);
        Assert.Equal(content.Game.ExtraLevels, content.PlayableExtraLevels.Select(l => l.Id));
        Assert.Equal(TopDown.Core.Fairness.FairnessVariant.D, content.Definitions.Fairness?.Variant);
        Assert.Equal(0.15f, content.Definitions.Ground!.Struggle.AttackerStep);
    }

    [Fact]
    public void Without_the_combining_pack_the_last_floor_pack_hides_the_camera_scenes()
    {
        // The defect S4 the combining pack answers: both chains loaded, the list is the floor's alone.
        ContentDatabase both = Action03E3Support.Load([.. CameraPacks, .. FloorPacks]);
        Assert.Equal(FloorList, both.Game.ExtraLevels);
        Assert.DoesNotContain("a02_hall_one", both.Game.ExtraLevels);
    }

    private static bool IsSubsequence(IReadOnlyList<string> part, IReadOnlyList<string> whole)
    {
        int at = 0;
        foreach (string id in whole)
            if (at < part.Count && id == part[at]) at++;
        return at == part.Count;
    }

    // ---- T5: the combined scene ----

    private static GameWorld Scene(ContentDatabase content)
    {
        GameWorld world = GameWorld.Create(content.Levels["i01_combinee"], content.Definitions, seed: 7);
        // The rest view of a 1280 x 720 window at the action profile's zoom 2 (what the game sets each frame).
        world.Fairness!.Threats.RestHalfSize = new Vector2(320f, 180f);
        return world;
    }

    private static Actor Gunman(GameWorld world) => world.Actors.Single(a => a.LevelId == "tireur");

    [Fact]
    public void D_keeps_the_view_wide_while_the_player_struggles_on_the_floor()
    {
        GameWorld world = Scene(Combined.Value);
        float before = 0f, min = float.MaxValue, max = 0f;
        int struggling = 0, start = -1;
        for (int i = 0; i < 60 * 30 && world.Player.IsAlive; i++)
        {
            // The passive player of the capture: still, two presses a second.
            world.Step(Dt, new PlayerCommands { StrugglePressed = i % 30 == 0 });
            world.ClearEvents();
            if (world.Ground!.StruggleOf(world.Player) is null)
            {
                if (start < 0) before = world.Fairness!.Threats.Scale;
                continue;
            }

            if (start < 0) start = i;
            struggling++;
            float scale = world.Fairness!.Threats.Scale;
            min = MathF.Min(min, scale);
            max = MathF.Max(max, scale);
        }

        Assert.True(start >= 0, "the attacker gets the player into a struggle");
        Assert.True(struggling >= 60, $"the struggle lasts ({struggling} steps)");
        Assert.True(Gunman(world).Weapon is { Definition.IsFirearm: true }, "the still gunman stays armed");
        Assert.True(before > 1.2f, $"the gunman widens the view before the struggle ({before:F3})");
        Assert.True(max - min < 1e-3f, $"the view does not move during the struggle ({min:F4} to {max:F4})");
        Assert.True(MathF.Abs(min - before) < 1e-3f, $"and stays as wide as before ({before:F4} then {min:F4})");
    }

    [Fact]
    public void D_looks_at_the_end_of_the_step_where_everybody_now_stands()
    {
        // Update order: D (Fairness.AfterStep) looks after the step has moved everybody and the floor pairs have
        // settled. The player walks toward the gunman, then the attacker pins it: every step, the threat D frames is
        // where the gunman is now, seen from where the player is now.
        GameWorld world = Scene(Combined.Value);
        int framed = 0;
        for (int i = 0; i < 60 * 8; i++)
        {
            var commands = new PlayerCommands { Move = i < 60 ? new Vector2(1f, 0.2f) : Vector2.Zero, StrugglePressed = i % 30 == 0 };
            world.Step(Dt, commands);
            world.ClearEvents();
            foreach (var threat in world.Fairness!.Threats.Threats.Where(t => t.Visible))
            {
                Assert.Equal(threat.Actor.Position, threat.Position);
                Assert.Equal(world.Fairness.Threats.ScaleFor(threat.Actor.Position - world.Player.Position), threat.Scale, 4);
                framed++;
            }
        }

        Assert.True(framed > 300, $"{framed} steps framed");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void A_gunman_on_the_floor_stops_widening_the_view_only_if_he_drops_his_gun(bool drop)
    {
        ContentDatabase content = Action03E3Support.Load(AllPacks);
        Assert.True(content.Definitions.Rules.DropWeaponOnKnockdown, "the shipped rules drop the weapon");
        content.Definitions.Rules.DropWeaponOnKnockdown = drop;
        content.Levels["i01_combinee"].Actors.RemoveAll(a => a.Id == "premier");
        GameWorld world = Scene(content);
        for (int i = 0; i < 120; i++) world.Step(Dt, default);
        float before = world.Fairness!.Threats.Scale;
        Actor gunman = Gunman(world);
        world.Combat.ApplyHit(gunman, new Hit(0f, "thrown", true, 2f, Vector2.UnitX, 0f, null, HitMethod.Thrown));
        for (int i = 0; i < 120; i++) world.Step(Dt, default);

        Assert.True(before > 1.2f, $"the gunman widens the view first ({before:F3}, threats {world.Fairness.Threats.Demand:F3})");
        Assert.Equal(!drop, world.Fairness.Threats.IsArmedThreat(gunman));
        if (drop) Assert.True(world.Fairness.Threats.Scale < before - 0.1f, $"the view narrows ({before:F3} then {world.Fairness.Threats.Scale:F3})");
        else Assert.Equal(before, world.Fairness.Threats.Scale, 3);
    }
}
