using System.Numerics;
using TopDown.Content;
using TopDown.Core.Definitions;
using TopDown.Core.Ground;
using TopDown.Core.Presentation.Impacts;
using TopDown.Core.World;
using static TopDown.Tests.Action03E3Support;

namespace TopDown.Tests;

/// <summary>
/// INTEGRATION-01/E1 (mengpo1/pain#48): the cases the mandate names, played in the combined scene with both chains
/// loaded (camera D, floor rules e4-15, impacts and stress): a shot during the roll of a reversal, the red of the
/// stress and the return to calm, the left click after getting up. Simulation and presentation models only; the
/// pause, the Y key and the real drawing are measured on real frames (report, § 6).
/// </summary>
public class Integration01CasesTests
{
    private const float Dt = 1f / 120f;

    private static ContentDatabase Combined() => Load("action02", "action03", "action03e1", "action03e2", "action03e3", "action03e4", "integration01");

    private static GameWorld Scene(ContentDatabase content, bool attacker = true)
    {
        if (!attacker) content.Levels["i01_combinee"].Actors.RemoveAll(a => a.Id == "premier");
        GameWorld world = GameWorld.Create(content.Levels["i01_combinee"], content.Definitions, seed: 7);
        world.Fairness!.Threats.RestHalfSize = new Vector2(320f, 180f);
        return world;
    }

    private static Actor Find(GameWorld world, string id) => world.Actors.Single(a => a.LevelId == id);

    private static void Floor(GameWorld world, Actor actor) =>
        world.Combat.ApplyHit(actor, new Hit(0f, "thrown", true, 2f, Vector2.UnitX, 0f, null, HitMethod.Thrown));

    private static Hit Bullet(GameWorld world, float damage) =>
        new(damage, "bullet", false, 0f, -Vector2.UnitX, 0f, Find(world, "tireur"), HitMethod.Firearm);

    /// <summary>The player floored, the attacker engaged on it: steps until the struggle is on.</summary>
    private static (GameWorld World, Actor Thug) Pinned(ContentDatabase content, string position)
    {
        // Still until engaged by the test (as in the floor packs' own tests): its presses are then those of its AI.
        content.Levels["i01_combinee"].Actors.Single(a => a.Id == "premier").Behavior = AiBehavior.Dormant;
        GameWorld world = Scene(content);
        world.Ground!.PreferOverride = position;
        world.Ground.ReversalOverride = ReversalSettings.Contextual;
        Actor thug = Find(world, "premier");
        thug.Position = world.Player.Position + new Vector2(22f, -8f);
        for (int i = 0; i < 60; i++) world.Step(Dt, default);
        Floor(world, world.Player);
        world.Player.Velocity = Vector2.Zero;
        Assert.True(world.Combat.TryExecute(thug), "the attacker engages");
        for (int i = 0; i < 120 && world.Ground.StruggleOf(world.Player) is null; i++) world.Step(Dt, default);
        Assert.NotNull(world.Ground.StruggleOf(world.Player));
        world.ClearEvents();
        return (world, thug);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void A_shot_during_the_roll_cuts_the_drawing_of_whom_it_hits_and_the_view_does_not_move(bool hitsThePlayer)
    {
        ContentDatabase content = Combined();
        (GameWorld world, Actor thug) = Pinned(content, GroundSettings.Mounted);
        var show = new Show(world, content.Impacts);
        float scale = world.Fairness!.Threats.Scale;
        Reversed? reversed = null;
        float press = 1f;
        for (int i = 0; i < 120 * 10 && reversed is null; i++)
        {
            bool pressed = (press += 8f * Dt) >= 1f;
            if (pressed) press -= 1f;
            show.Step(new PlayerCommands { StrugglePressed = pressed });
            reversed = show.Last.OfType<Reversed>().FirstOrDefault();
        }

        Assert.NotNull(reversed);
        Assert.Same(world.Player, reversed.NewAttacker);
        Assert.Contains((world.Player, FxMotion.Roll), show.Started());
        Assert.Contains((thug, FxMotion.Roll), show.Started());

        // A step into the roll, the still gunman's bullet hits one of the two bodies.
        show.Step();
        Actor hit = hitsThePlayer ? world.Player : thug, other = hitsThePlayer ? thug : world.Player;
        world.Combat.ApplyHit(hit, Bullet(world, 5f));
        show.Step();
        Assert.True(show.Director.Of(hit, world.Time).IsNone, "nothing more drawn on the body hit");
        Assert.DoesNotContain(show.Director.Motions, m => m.Actor == hit && m.Kind == FxMotion.Roll);
        Assert.True(show.Director.Stats.Cancelled > 0);

        // The view of D: as wide as before, at every step of the roll and after.
        for (int i = 0; i < 60; i++)
        {
            Assert.Equal(scale, world.Fairness.Threats.Scale, 3);
            show.Step();
        }

        Assert.True(other.IsAlive && hit.IsAlive);
    }

    [Fact]
    public void Pinned_the_red_rises_then_freed_the_player_calms_down_while_D_keeps_the_gunman_in_view()
    {
        ContentDatabase content = Combined();
        GameWorld world = Scene(content);
        Actor thug = Find(world, "premier");
        var stress = new StressMeter(content.Impacts!.Stress);
        float scale = 0f, red = 0f, press = 1f;
        int struggling = 0;
        // The capture: the attacker comes and pins the player, who presses twice a second; 20 s of struggle.
        for (int i = 0; i < 120 * 40 && struggling < 120 * 20; i++)
        {
            bool pressed = (press += 2f * Dt) >= 1f;
            if (pressed) press -= 1f;
            world.Step(Dt, new PlayerCommands { StrugglePressed = pressed });
            stress.Update(world, Dt);
            world.ClearEvents();
            if (world.Ground!.StruggleOf(world.Player) is null)
            {
                Assert.True(struggling == 0, "the struggle lasts the 20 s");
                scale = world.Fairness!.Threats.Scale;
                continue;
            }

            struggling++;
            red = MathF.Max(red, stress.Danger);
            Assert.Equal(scale, world.Fairness!.Threats.Scale, 3);
        }

        Assert.True(stress.Level > 0.4f, $"pinned, the stress is high ({stress.Level:F2})");
        Assert.True(red > 0f, "losing ground, the red has begun");

        // The gunman shoots the attacker dead: free, the player gets up and calms down; the gunman stays in view.
        if (world.Ground!.StruggleOf(world.Player) is not null) world.Combat.ApplyHit(thug, Bullet(world, 1000f));
        float calmAt = float.NaN;
        for (int i = 0; i < 120 * 15; i++)
        {
            bool pressed = world.Player.State != ActorState.Active && i % 15 == 0;
            world.Step(Dt, new PlayerCommands { StrugglePressed = pressed });
            stress.Update(world, Dt);
            world.ClearEvents();
            if (float.IsNaN(calmAt) && stress.Level == 0f && stress.Danger == 0f) calmAt = world.Time;
        }

        Assert.Equal(ActorState.Active, world.Player.State);
        Assert.False(float.IsNaN(calmAt), $"back to calm (stress {stress.Level:F2}, red {stress.Danger:F2})");
        Assert.Equal(Vector2.Zero, stress.Tremor(world.Time));
        Assert.Equal(scale, world.Fairness!.Threats.Scale, 3);
    }

    [Theory]
    [InlineData(4f)]
    [InlineData(8f)]
    [InlineData(12f)]
    public void Clicking_to_get_up_never_strikes_on_the_floor_and_the_view_stays(float rate)
    {
        ContentDatabase content = Combined();
        GameWorld world = Scene(content, attacker: false);
        for (int i = 0; i < 120; i++) world.Step(Dt, default);
        float scale = world.Fairness!.Threats.Scale;
        Floor(world, world.Player);
        world.ClearEvents();
        float budget = 1f, rose = float.NaN;
        int held = 0, onFloor = 0;
        for (int i = 0; i < 120 * 5; i++)
        {
            // A left click: attack and struggle on the same step (both bound to the left button), held three steps.
            var commands = new PlayerCommands { AimTarget = world.Player.Position + Vector2.UnitX * 40f };
            if (budget >= 1f - 1e-4f)
            {
                budget -= 1f;
                commands.AttackPressed = commands.StrugglePressed = true;
                held = 3;
            }

            if (held-- > 0) commands.AttackHeld = true;
            budget += rate * Dt;
            world.Step(Dt, commands);
            if (world.Events.OfType<ActorRose>().Any(r => r.Actor.IsPlayer)) rose = world.Time;
            if (float.IsNaN(rose)) onFloor += world.Events.Count(e => e is MeleeSwing m && m.Attacker.IsPlayer);
            world.ClearEvents();
            Assert.Equal(scale, world.Fairness.Threats.Scale, 3);
        }

        Assert.False(float.IsNaN(rose), "the clicks get the player up");
        Assert.Equal(0, onFloor);
    }
}
