using System.Numerics;
using TopDown.Content;
using TopDown.Core.Definitions;
using TopDown.Core.Fairness;
using TopDown.Core.World;
using static TopDown.Tests.Action02Support;

namespace TopDown.Tests;

/// <summary>
/// INTEGRATION-01/E1 (mengpo1/pain#48): the two residual cases of the R1 review of #32, measured on the integration
/// branch (report, § 7). (b) is a defect of R1 without a hold, corrected; (a) is kept as it is, awaiting the porteur's
/// decision: its bound only is checked.
/// </summary>
public class Integration01ThreatResidualTests
{
    private static readonly ContentDatabase Content = LoadPrototype();

    private static FairnessSettings Preset(string? name) => Variant(
        name is null ? Content.Fairness!.Settings : Content.Fairness!.Presets.Single(p => p.Name == name).Settings, FairnessVariant.D);

    private static GameWorld Hall(FairnessSettings settings, params Vector2[] guards)
    {
        LevelDefinition level = Action02Support.Hall(Content, 40);
        level.Player.Position = new Vector2(19.5f, 19.5f);
        level.Player.WeaponId = LevelBuilder.NoWeapon;
        for (int i = 0; i < guards.Length; i++)
        {
            float away = TopDown.Core.Geometry.Geo.RadToDeg(MathF.Atan2(guards[i].Y, guards[i].X));
            level.Actors.Add(Guard($"g{i}", new Vector2(19.5f, 19.5f) + guards[i] / 32f, away, "pistol"));
        }

        GameWorld world = GameWorld.Create(level, With(Content.Definitions, settings), 1);
        world.Fairness!.Threats.RestHalfSize = new Vector2(320f, 180f);
        return world;
    }

    private static void Hide(GameWorld world, string id)
    {
        Actor guard = world.Actors.Single(a => a.LevelId == id);
        world.AddProp(new Prop(new LevelProp { BlocksVision = true },
            new TopDown.Core.Geometry.RectF(guard.Position.X - 40f, guard.Position.Y + 30f, 80f, 10f)));
    }

    private static void Tick(GameWorld world) => Step(world, new PlayerCommands { AimTarget = world.Player.Position + new Vector2(0f, 60f) });

    [Theory]
    [InlineData("d-sans-maintien", 0.05f)]
    [InlineData("d-sans-maintien", 0.10f)]
    [InlineData("d-sans-maintien", 0.20f)]
    [InlineData(null, 0.05f)]
    [InlineData(null, 0.20f)]
    public void Without_a_hold_a_threat_gone_during_the_widening_does_not_carry_the_view_on(string? preset, float lostAt)
    {
        // 300 above (asks 1.84), 290 below (1.79, within the band of the first); the one above goes out of sight while
        // the view widens. Before the correction, without a hold, the view went on to 1.84 and stayed there.
        GameWorld world = Hall(Preset(preset), new Vector2(0f, -300f), new Vector2(0f, 290f));
        float need = world.Fairness!.Threats.ScaleFor(new Vector2(0f, 290f));
        for (int i = 0; i < (int)MathF.Round(lostAt / Dt); i++) Tick(world);
        Assert.True(world.Fairness.Threats.Goal > need + 0.03f, "widening toward the one above");
        float seen = world.Fairness.Threats.Scale, allowed = MathF.Max(seen, need);
        Hide(world, "g0");
        for (int i = 0; i < (int)(2f / Dt); i++)
        {
            Tick(world);
            Assert.True(world.Fairness.Threats.Scale <= allowed + 0.0001f, $"{world.Fairness.Threats.Scale} > {allowed}");
        }

        Assert.Equal(need, world.Fairness.Threats.Scale, 2);
    }

    [Fact]
    public void A_held_threat_never_widens_the_view_past_what_it_was_when_lost()
    {
        // (a): hidden, the player steps 150 toward it then 250 away within the hold. The view narrows, then widens
        // again with the distance (+0.5 measured, report § 7): kept as it is, never past the width it had when lost.
        GameWorld world = Hall(Preset(null), new Vector2(0f, -300f));
        for (int i = 0; i < 72; i++) Tick(world);
        float wide = world.Fairness!.Threats.Scale;
        Hide(world, "g0");
        float start = world.Time;
        while (world.Fairness.Threats.Threats.Count > 0)
        {
            float t = world.Time - start;
            world.Player.Position += new Vector2(0f, (t < 0.375f ? -400f : t < 1f ? 400f : 0f) * Dt);
            Tick(world);
            Assert.True(world.Fairness.Threats.Scale <= wide + 0.0001f);
        }
    }
}
