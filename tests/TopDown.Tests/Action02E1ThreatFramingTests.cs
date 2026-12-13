using System.Numerics;
using TopDown.Content;
using TopDown.Core.Ai;
using TopDown.Core.Definitions;
using TopDown.Core.Fairness;
using TopDown.Core.World;
using static TopDown.Tests.Action02Support;

namespace TopDown.Tests;

/// <summary>
/// ACTION-02/E1 (mengpo1/pain#30), variant D: the view widens only for the armed threats the player sees directly.
/// The identity of the simulation with A is checked with the other variants (Action02FairnessTests).
/// </summary>
public class Action02E1ThreatFramingTests
{
    private static readonly ContentDatabase Content = LoadPrototype();
    private static FairnessSettings D => Variant(Content.Fairness!.Settings, FairnessVariant.D);

    /// <summary>The view at rest of a 16:9 screen in pixel art (1280x720 and 1920x1080): 640 x 360.</summary>
    private static readonly Vector2 Rest169 = new(320f, 180f);

    private static GameWorld World(LevelDefinition level, FairnessSettings? settings = null, int seed = 1, Vector2? rest = null)
    {
        GameWorld world = GameWorld.Create(level, With(Content.Definitions, settings ?? D), seed);
        world.Fairness!.Threats.RestHalfSize = rest ?? Rest169;
        return world;
    }

    /// <summary>The player in the middle of an empty hall of 40 tiles; guards at offsets in units, their backs turned.</summary>
    private static LevelDefinition Hall(params (Vector2 Offset, string Weapon)[] guards)
    {
        LevelDefinition level = Action02Support.Hall(Content, 40);
        level.Player.Position = new Vector2(19.5f, 19.5f);
        level.Player.WeaponId = LevelBuilder.NoWeapon;
        for (int i = 0; i < guards.Length; i++)
        {
            (Vector2 offset, string weapon) = guards[i];
            // Facing away from the player: it does not see the player, the player sees it.
            float away = TopDown.Core.Geometry.Geo.RadToDeg(MathF.Atan2(offset.Y, offset.X));
            level.Actors.Add(Guard($"g{i}", new Vector2(19.5f, 19.5f) + offset / 32f, away, weapon));
        }

        return level;
    }

    /// <summary>The same hall with a wall across, <paramref name="column"/> tiles from the left (rows 1 to 38).</summary>
    private static LevelDefinition WithWall(LevelDefinition level, int column, char tile = '#')
    {
        for (int y = 1; y < level.Map.Count - 1; y++)
        {
            char[] row = level.Map[y].ToCharArray();
            row[column] = tile;
            level.Map[y] = new string(row);
        }

        return level;
    }

    private static ThreatFraming Threats(GameWorld world) => world.Fairness!.Threats;

    private static void Idle(GameWorld world, float seconds, Action<GameWorld>? each = null)
    {
        for (int s = 0; s < (int)MathF.Round(seconds / Dt); s++)
        {
            Step(world, new PlayerCommands { AimTarget = world.Player.Position + new Vector2(0f, 60f) });
            each?.Invoke(world);
        }
    }

    private static Actor Find(GameWorld world, string id) => world.Actors.Single(a => a.LevelId == id);

    // ------------------------------------------------------------------ what is a threat

    [Fact]
    public void A_far_gunman_in_sight_widens_the_view_even_with_its_back_turned()
    {
        GameWorld world = World(Hall((new Vector2(0f, -300f), "pistol")));
        Idle(world, 1f);
        Actor guard = Find(world, "g0");
        Assert.False(guard.Brain!.CanSeeTarget);
        Assert.Equal(AiState.Idle, guard.Brain.State);
        Assert.Single(Threats(world).Threats);
        // (300 + 32) / 180 = 1.84: the view holds it with its margin.
        Assert.Equal(332f / 180f, Threats(world).Scale, 2);
        Assert.True(MathF.Abs(guard.Position.Y - world.Player.Position.Y) + 32f <= Threats(world).HalfSize.Y + 0.5f);
    }

    [Fact]
    public void A_gunman_already_in_the_view_at_rest_changes_nothing()
    {
        GameWorld world = World(Hall((new Vector2(250f, 0f), "pistol"), (new Vector2(0f, -140f), "smg")));
        Idle(world, 1f);
        Assert.Equal(2, Threats(world).Threats.Count);
        Assert.Equal(1f, Threats(world).Scale);
    }

    [Theory]
    [InlineData("bat")]
    [InlineData("knife")]
    public void A_far_enemy_without_a_firearm_changes_nothing(string weapon)
    {
        // Whatever the reach: a melee weapon never makes a threat.
        FairnessSettings anywhere = Copy(D);
        anywhere.Threats.Reach = ThreatReach.Unlimited;
        GameWorld world = World(Hall((new Vector2(0f, -300f), weapon)), anywhere);
        Idle(world, 1f);
        Assert.Empty(Threats(world).Threats);
        Assert.Equal(1f, Threats(world).Scale);
    }

    [Fact]
    public void An_empty_gun_is_no_threat_and_a_gun_in_hand_makes_one()
    {
        GameWorld world = World(Hall((new Vector2(0f, -300f), "pistol")));
        Actor guard = Find(world, "g0");
        WeaponDefinition pistol = Content.Definitions.Weapon("pistol");
        guard.Weapon = new WeaponInstance(pistol, ammo: 0);
        Idle(world, 1f);
        Assert.Empty(Threats(world).Threats);
        Assert.Equal(1f, Threats(world).Scale);

        // It gets a loaded gun (picked up, or another weapon): it counts from the next step.
        guard.Weapon = new WeaponInstance(pistol);
        Idle(world, Dt);
        Assert.Single(Threats(world).Threats);
        Idle(world, 0.5f);
        Assert.True(Threats(world).Scale > 1.5f);
    }

    [Fact]
    public void A_gunman_out_of_its_reach_does_not_count_unless_the_setting_says_so()
    {
        // 470 units: beyond the eyesight of a guard (430), within the range of its rifle (1100).
        LevelDefinition level = Hall((new Vector2(470f, 0f), "rifle"));
        GameWorld world = World(level);
        Idle(world, 1f);
        Assert.Empty(Threats(world).Threats);

        FairnessSettings weapon = Copy(D);
        weapon.Threats.Reach = ThreatReach.Weapon;
        GameWorld wide = World(level, weapon);
        Idle(wide, 1f);
        Assert.Single(Threats(wide).Threats);
        Assert.True(Threats(wide).Scale > 1.4f);
    }

    [Fact]
    public void An_armed_character_on_the_player_s_side_does_not_count()
    {
        LevelDefinition level = Hall((new Vector2(0f, -300f), "pistol"));
        level.Actors[0].Definition = level.Player.Definition;
        GameWorld world = World(level);
        Actor friend = Find(world, "g0");
        Assert.False(friend.IsHostileTo(world.Player));
        Assert.True(Threats(world).PlayerSees(friend));
        Idle(world, 1f);
        Assert.Empty(Threats(world).Threats);
        Assert.Equal(1f, Threats(world).Scale);
    }

    [Fact]
    public void The_dead_do_not_count()
    {
        GameWorld world = World(Hall((new Vector2(0f, -300f), "pistol")));
        Find(world, "g0").Kill();
        Idle(world, 1f);
        Assert.Empty(Threats(world).Threats);
        Assert.Equal(1f, Threats(world).Scale);
    }

    // ------------------------------------------------------------------ what hides a threat

    /// <summary>
    /// The scene of the pack: from the start, five guards with pistols 11 tiles away, each behind one obstacle.
    /// Glass and a table let the player see them, a closed door, crates and a wall do not.
    /// </summary>
    [Fact]
    public void Glass_and_a_table_show_a_threat_a_closed_door_crates_and_a_wall_hide_it()
    {
        GameWorld world = World(Content.Levels["a02_sight"]);
        ThreatFraming threats = Threats(world);
        Assert.True(threats.PlayerSees(Find(world, "glass_back")));
        Assert.True(threats.PlayerSees(Find(world, "table_back")));
        Assert.False(threats.PlayerSees(Find(world, "door_pistol")));
        Assert.False(threats.PlayerSees(Find(world, "crate_pistol")));
        Assert.False(threats.PlayerSees(Find(world, "wall_pistol")));
        Idle(world, Dt);
        Assert.Equal(["glass_back", "table_back"], threats.Threats.Select(t => t.Actor.LevelId!).Order().ToArray());
    }

    [Fact]
    public void An_open_door_shows_what_it_hid()
    {
        GameWorld world = World(Content.Levels["a02_sight"]);
        Actor guard = Find(world, "door_pistol");
        Door door = world.Doors.Single();
        Assert.False(Threats(world).PlayerSees(guard));
        door.Angle = MathF.PI / 2f;
        Assert.True(Threats(world).PlayerSees(guard));
    }

    [Fact]
    public void A_body_half_hidden_by_a_corner_counts_and_the_setting_can_ask_for_its_centre()
    {
        LevelDefinition level = Hall((new Vector2(0f, -300f), "pistol"));
        GameWorld world = World(level);
        Actor guard = Find(world, "g0");
        Vector2 player = world.Player.Position;
        // A prop that blocks vision covers the line from the player to the centre and half the body.
        world.AddProp(new Prop(new LevelProp { BlocksVision = true, BlocksMovement = true },
            new TopDown.Core.Geometry.RectF(player.X - 20f, player.Y - 160f, 22f, 16f)));
        Assert.False(world.Physics.HasLineOfSight(player, guard.Position, Blocking.Vision));
        Assert.True(Threats(world).PlayerSees(guard));

        FairnessSettings centre = Copy(D);
        centre.Threats.BodySides = false;
        GameWorld strict = World(level, centre);
        strict.AddProp(new Prop(new LevelProp { BlocksVision = true, BlocksMovement = true },
            new TopDown.Core.Geometry.RectF(player.X - 20f, player.Y - 160f, 22f, 16f)));
        Assert.False(Threats(strict).PlayerSees(Find(strict, "g0")));
    }

    /// <summary>
    /// The same scene with and without guards behind walls, a closed door and crates, the player walking about where
    /// none of them is in sight: the view is the same, step for step. Nothing hidden shows through the framing.
    /// </summary>
    [Fact]
    public void Hidden_enemies_never_change_the_view()
    {
        LevelDefinition full = Copy(Content.Levels["a02_sight"]);
        full.Actors.RemoveAll(a => a.Id is "glass_back" or "table_back" or "pillar_patrol");
        LevelDefinition empty = Copy(full);
        empty.Actors.Clear();
        GameWorld hidden = World(full), none = World(empty);
        int compared = 0;
        for (int s = 1; s <= 1200; s++)
        {
            // The player is carried along a path in the west half of the hall, whatever the guards do.
            float time = s * Dt;
            Vector2 at = At(9f + 6f * MathF.Sin(time * 0.8f), 12f + 9f * MathF.Sin(time * 0.5f));
            hidden.Player.Position = none.Player.Position = at;
            var commands = new PlayerCommands { AimTarget = new Vector2(600f, 400f) };
            Step(hidden, commands);
            Step(none, commands);
            // Until a guard comes out (they hear, open the door, search): the view must be that of the empty scene.
            if (Threats(hidden).Threats.Count > 0) break;
            Assert.Equal(Threats(none).Scale, Threats(hidden).Scale);
            compared++;
        }

        Assert.True(compared > 600, $"{compared} steps compared");
        Assert.Equal(1f, Threats(none).Scale);
    }

    // ------------------------------------------------------------------ how the view moves

    [Fact]
    public void The_view_widens_in_a_quarter_second_and_narrows_in_half_a_second()
    {
        GameWorld world = World(Hall((new Vector2(0f, -300f), "pistol")));
        // Measured on the image: zoom 1 / scale, 98 % of the change.
        float goal = 332f / 180f;
        float reached = float.NaN;
        Idle(world, 0.6f, w =>
        {
            if (float.IsNaN(reached) && 1f / Threats(w).Scale <= 1f + 0.98f * (1f / goal - 1f) + 0.0001f) reached = w.Time;
        });
        Assert.InRange(reached, 0.2f, 0.25f + 2f * Dt);
        Assert.Equal(goal, Threats(world).Scale, 3);

        // The guard dies in sight: the view narrows at once, gently, and is back at rest in about half a second.
        Find(world, "g0").Kill();
        float died = world.Time, back = float.NaN;
        float previous = Threats(world).Scale;
        Idle(world, 1f, w =>
        {
            Assert.True(Threats(w).Scale <= previous + 0.0001f);
            previous = Threats(w).Scale;
            if (float.IsNaN(back) && 1f / Threats(w).Scale >= 1f / goal + 0.98f * (1f - 1f / goal) - 0.0001f) back = w.Time - died;
        });
        Assert.InRange(back, 0.4f, 0.5f + 2f * Dt);
        Assert.Equal(1f, Threats(world).Scale);
    }

    [Fact]
    public void The_view_never_goes_past_its_widest()
    {
        GameWorld world = World(Hall((new Vector2(0f, -420f), "pistol")));
        Idle(world, 1f);
        // (420 + 32) / 180 = 2.51 asked; 800 / 360 = 2.22 allowed.
        Assert.Equal(800f / 360f, Threats(world).MaxScale, 3);
        Assert.Equal(Threats(world).MaxScale, Threats(world).Scale, 3);
    }

    [Fact]
    public void A_threat_lost_from_sight_holds_the_view_for_a_moment_then_lets_it_go()
    {
        GameWorld world = World(Hall((new Vector2(0f, -300f), "pistol")));
        Idle(world, 0.6f);
        float wide = Threats(world).Scale;
        // A wall now stands between them (the guard steps behind one).
        Actor guard = Find(world, "g0");
        guard.Position += new Vector2(0f, -1f);
        world.AddProp(new Prop(new LevelProp { BlocksVision = true }, new TopDown.Core.Geometry.RectF(guard.Position.X - 40f, guard.Position.Y + 30f, 80f, 10f)));
        Idle(world, 0.75f);
        Assert.Equal(wide, Threats(world).Scale, 3);
        Assert.False(Threats(world).Threats.Single().Visible);
        Idle(world, 0.1f);
        Assert.Empty(Threats(world).Threats);
        Idle(world, 0.7f);
        Assert.Equal(1f, Threats(world).Scale, 2);
    }

    [Fact]
    public void A_threat_seen_again_within_the_hold_keeps_the_view_without_a_bump()
    {
        GameWorld world = World(Hall((new Vector2(0f, -300f), "pistol")));
        Idle(world, 0.6f);
        float wide = Threats(world).Scale;
        Actor guard = Find(world, "g0");
        var wall = new Prop(new LevelProp { BlocksVision = true }, new TopDown.Core.Geometry.RectF(guard.Position.X - 40f, guard.Position.Y + 30f, 80f, 10f));
        for (int i = 0; i < 4; i++)
        {
            world.AddProp(wall);
            Idle(world, 0.5f, w => Assert.Equal(wide, Threats(w).Scale, 3));
            world.RemoveProp(wall);
            Idle(world, 0.3f, w => Assert.Equal(wide, Threats(w).Scale, 3));
        }
    }

    [Fact]
    public void A_hidden_threat_never_widens_the_view()
    {
        // Seen near (in the view at rest), it walks away out of sight: the view stays at rest.
        GameWorld world = World(Hall((new Vector2(0f, -120f), "pistol")));
        Idle(world, 0.3f);
        Assert.Single(Threats(world).Threats);
        Assert.Equal(1f, Threats(world).Scale);
        Actor guard = Find(world, "g0");
        world.AddProp(new Prop(new LevelProp { BlocksVision = true }, new TopDown.Core.Geometry.RectF(guard.Position.X - 60f, guard.Position.Y + 20f, 120f, 10f)));
        guard.Position += new Vector2(0f, -200f);
        Idle(world, 1f, w => Assert.Equal(1f, Threats(w).Scale));
    }

    [Fact]
    public void A_threat_glimpsed_for_one_step_does_not_widen_the_view_once_hidden()
    {
        GameWorld world = World(Hall((new Vector2(0f, -300f), "pistol")));
        Actor guard = Find(world, "g0");
        var wall = new Prop(new LevelProp { BlocksVision = true }, new TopDown.Core.Geometry.RectF(guard.Position.X - 40f, guard.Position.Y + 30f, 80f, 10f));
        Idle(world, Dt);
        world.AddProp(wall);
        float glimpsed = Threats(world).Scale;
        Idle(world, 0.7f, w => Assert.True(Threats(w).Scale <= glimpsed + 0.0001f, $"{Threats(w).Scale} > {glimpsed}"));
    }

    [Fact]
    public void A_hidden_threat_holds_the_view_where_it_was_last_seen_wherever_it_goes()
    {
        GameWorld world = World(Hall((new Vector2(0f, -300f), "pistol")));
        Idle(world, 0.6f);
        float wide = Threats(world).Scale;
        Actor guard = Find(world, "g0");
        world.AddProp(new Prop(new LevelProp { BlocksVision = true }, new TopDown.Core.Geometry.RectF(guard.Position.X - 400f, world.Player.Position.Y - 30f, 800f, 10f)));
        // Out of sight, it comes right up to the wall in front of the player: the view does not tell.
        guard.Position = world.Player.Position + new Vector2(0f, -60f);
        Assert.False(Threats(world).PlayerSees(guard));
        Idle(world, 0.7f, w => Assert.Equal(wide, Threats(w).Scale, 3));
    }

    // R1: a threat hidden while the view is still widening toward it. The band of the hysteresis must not carry the
    // view on toward the old goal: from the step it is lost, a hidden threat explains no widening at all.

    /// <summary>A wall between the player and the guard <paramref name="id"/> (above the player or below it).</summary>
    private static void Hide(GameWorld world, string id)
    {
        Actor guard = Find(world, id);
        float y = guard.Position.Y < world.Player.Position.Y ? guard.Position.Y + 30f : guard.Position.Y - 40f;
        world.AddProp(new Prop(new LevelProp { BlocksVision = true }, new TopDown.Core.Geometry.RectF(guard.Position.X - 40f, y, 80f, 10f)));
    }

    [Theory]
    [InlineData(0.05f, 1)]
    [InlineData(0.10f, 1)]
    [InlineData(0.15f, 1)]
    [InlineData(0.175f, 1)]
    [InlineData(0.20f, 1)]
    [InlineData(0.225f, 1)]
    [InlineData(0.25f, 1)]
    [InlineData(0.30f, 1)]
    [InlineData(0.10f, 2)]
    [InlineData(0.175f, 2)]
    [InlineData(0.20f, 2)]
    [InlineData(0.25f, 2)]
    public void Threats_hidden_during_the_widening_stop_it_where_it_was_then_let_it_go(float lostAt, int count)
    {
        // One gunman 300 above, or a second one 300 below: hidden at any moment of the widening (0.25 s), the view
        // never goes past the scale of the last step they were seen, holds it, then goes back to rest.
        GameWorld world = World(count == 1
            ? Hall((new Vector2(0f, -300f), "pistol"))
            : Hall((new Vector2(0f, -300f), "pistol"), (new Vector2(0f, 300f), "pistol")));
        Idle(world, lostAt);
        Assert.True(Threats(world).Goal > Threats(world).Scale + 0.001f, "still widening");
        for (int i = 0; i < count; i++) Hide(world, $"g{i}");
        float seen = Threats(world).Scale;
        Idle(world, 0.75f, w => Assert.True(Threats(w).Scale <= seen + 0.0001f, $"{Threats(w).Scale} > {seen}"));
        Assert.Equal(seen, Threats(world).Scale, 3);
        Assert.All(Threats(world).Threats, t => Assert.False(t.Visible));
        Idle(world, 0.8f, w => Assert.True(Threats(w).Scale <= seen + 0.0001f));
        Assert.Empty(Threats(world).Threats);
        Assert.Equal(1f, Threats(world).Scale, 2);
    }

    [Theory]
    [InlineData(0.05f)]
    [InlineData(0.15f)]
    [InlineData(0.20f)]
    [InlineData(0.25f)]
    [InlineData(0.30f)]
    [InlineData(0.60f)]
    public void A_threat_hidden_while_another_stays_in_sight_widens_nothing_and_the_view_settles_on_the_one_in_sight(float lostAt)
    {
        // 300 above (asks 1.84), 290 below (asks 1.79, within the band of the first): the one above is hidden.
        GameWorld world = World(Hall((new Vector2(0f, -300f), "pistol"), (new Vector2(0f, 290f), "pistol")));
        float need = Threats(world).ScaleFor(new Vector2(0f, 290f));
        Idle(world, lostAt);
        Hide(world, "g0");
        float seen = Threats(world).Scale, allowed = MathF.Max(seen, need);
        // During the hold the view frames the one in sight (it widens toward it if it must) and otherwise keeps its
        // width: the band still applies, it only stops carrying the view on toward the hidden one.
        Idle(world, 0.4f, w => Assert.True(Threats(w).Scale <= allowed + 0.0001f, $"{Threats(w).Scale} > {allowed}"));
        Assert.Equal(allowed, Threats(world).Scale, 2);
        Idle(world, 1.2f, w => Assert.True(Threats(w).Scale <= allowed + 0.0001f, $"{Threats(w).Scale} > {allowed}"));
        // Only the one in sight is left, and the view frames it: no narrower than it asks, no wider than it was.
        Assert.True(Threats(world).Threats.Single().Visible);
        Assert.InRange(Threats(world).Scale, need - 0.0005f, allowed + 0.0001f);
    }

    [Fact]
    public void The_band_still_keeps_the_view_steady_while_a_hidden_threat_is_held()
    {
        // Framed and steady on a gunman 300 above; it is hidden and the player steps 20 toward where it was: the demand
        // drops by less than the band, the view keeps its width for the hold, then goes back to rest.
        GameWorld world = World(Hall((new Vector2(0f, -300f), "pistol")));
        Idle(world, 0.6f);
        float wide = Threats(world).Scale;
        Hide(world, "g0");
        Idle(world, 0.1f);
        world.Player.Position += new Vector2(0f, -20f);
        Idle(world, 0.6f, w => Assert.Equal(wide, Threats(w).Scale, 4));
        Assert.True(Threats(world).Demand < wide - 0.05f);
        Idle(world, 0.9f);
        Assert.Equal(1f, Threats(world).Scale, 2);
    }

    [Fact]
    public void A_threat_hidden_during_the_widening_then_seen_again_widens_the_view_to_it_as_usual()
    {
        GameWorld world = World(Hall((new Vector2(0f, -300f), "pistol")));
        Idle(world, 0.2f);
        Actor guard = Find(world, "g0");
        var wall = new Prop(new LevelProp { BlocksVision = true }, new TopDown.Core.Geometry.RectF(guard.Position.X - 40f, guard.Position.Y + 30f, 80f, 10f));
        world.AddProp(wall);
        float seen = Threats(world).Scale;
        Idle(world, 0.4f, w => Assert.True(Threats(w).Scale <= seen + 0.0001f));
        world.RemoveProp(wall);
        Idle(world, 0.6f);
        Assert.Equal(332f / 180f, Threats(world).Scale, 3);
    }

    [Fact]
    public void The_view_never_passes_a_goal_that_moved_under_it()
    {
        // Widening fast toward a far gunman; the player steps closer to it: the new goal is just ahead of the view.
        GameWorld world = World(Hall((new Vector2(0f, -380f), "pistol")));
        Idle(world, 0.1f);
        float now = Threats(world).Scale;
        Actor guard = Find(world, "g0");
        float goal = now + 0.02f;
        world.Player.Position = guard.Position + new Vector2(0f, goal * 180f - 32f);
        Idle(world, 0.5f, w => Assert.True(Threats(w).Scale <= goal + 0.0005f, $"{Threats(w).Scale} > {goal}"));
    }

    [Fact]
    public void A_gunman_pacing_at_the_edge_of_the_view_does_not_make_it_pump()
    {
        // At 150 to 162 units above, the margin crosses the edge of the view at rest (180) back and forth.
        GameWorld world = World(Hall((new Vector2(0f, -156f), "pistol")));
        Actor guard = Find(world, "g0");
        Vector2 start = guard.Position;
        int reversals = 0;
        float last = Threats(world).Scale, direction = 0f;
        for (int s = 0; s < 600; s++)
        {
            guard.Position = start + new Vector2(0f, 6f * MathF.Sin(s * Dt * MathF.Tau * 1.5f));
            Step(world, new PlayerCommands { AimTarget = world.Player.Position + new Vector2(60f, 0f) });
            float delta = Threats(world).Scale - last;
            if (MathF.Abs(delta) > 0.0005f)
            {
                if (direction != 0f && MathF.Sign(delta) != MathF.Sign(direction)) reversals++;
                direction = delta;
            }

            last = Threats(world).Scale;
        }

        // Nine oscillations of the guard; the view settles after widening once.
        Assert.True(reversals <= 1, $"{reversals} reversals");
        Assert.True(Threats(world).Scale > 1f);
    }

    [Fact]
    public void The_view_shrinks_as_a_threat_comes_closer()
    {
        GameWorld world = World(Hall((new Vector2(0f, -320f), "pistol")));
        Idle(world, 0.6f);
        float far = Threats(world).Scale;
        // The player walks up to it (carried, so that nothing else changes): from 320 to 80 units, back at rest.
        for (int s = 0; s < 240; s++)
        {
            world.Player.Position -= new Vector2(0f, 1f);
            Idle(world, Dt);
        }

        Idle(world, 0.6f);
        Assert.True(far > 1.8f);
        Assert.Equal(1f, Threats(world).Scale, 3);
    }

    // ------------------------------------------------------------------ several threats, screens, input

    [Fact]
    public void Threats_on_opposite_sides_are_all_framed_and_the_centre_stays_between_them()
    {
        GameWorld world = World(Content.Levels["a02_opposed"]);
        Idle(world, 1f);
        ThreatFraming threats = Threats(world);
        Assert.Equal(3, threats.Threats.Count);
        Vector2 half = threats.HalfSize;
        (Vector2 min, Vector2 max) = threats.CentreBounds(half)!.Value;
        Assert.True(min.X <= 0f && max.X >= 0f && min.Y <= 0f && max.Y >= 0f);
        foreach (ThreatFraming.Threat threat in threats.Threats)
        {
            Vector2 offset = threat.Position - world.Player.Position;
            Assert.True(MathF.Abs(offset.X) + 32f <= half.X + 0.5f && MathF.Abs(offset.Y) + 32f <= half.Y + 0.5f, threat.Actor.LevelId);
        }
    }

    [Fact]
    public void The_lean_bounds_keep_one_threat_in_view_and_split_the_difference_when_they_do_not_fit()
    {
        GameWorld world = World(Hall((new Vector2(300f, 0f), "pistol")));
        Idle(world, 1f);
        ThreatFraming threats = Threats(world);
        // On a view at rest (not widened), the centre must move toward the threat to show it.
        (Vector2 min, Vector2 max) = threats.CentreBounds(Rest169)!.Value;
        Assert.Equal(300f + 32f - 320f, min.X, 3);
        Assert.True(max.X >= min.X);

        GameWorld opposed = World(Hall((new Vector2(400f, 0f), "pistol"), (new Vector2(-300f, 0f), "pistol")));
        Idle(opposed, 1f);
        (min, max) = Threats(opposed).CentreBounds(Rest169)!.Value;
        Assert.Equal(min.X, max.X);
        Assert.Equal(50f, min.X, 3);
    }

    [Theory]
    [InlineData(256f, 192f)]   // 4:3, 1024x768 at x2
    [InlineData(320f, 180f)]   // 16:9
    [InlineData(320f, 200f)]   // 16:10, 1280x800 at x2
    [InlineData(426.7f, 180f)] // 21:9, 2560x1080 at x3
    [InlineData(300f, 250f)]   // 4:3 at a rounding that shows more
    public void Every_screen_ratio_shows_the_threats_with_the_least_widening(float halfWidth, float halfHeight)
    {
        var rest = new Vector2(halfWidth, halfHeight);
        GameWorld world = World(Hall((new Vector2(360f, -60f), "pistol"), (new Vector2(-100f, 260f), "smg")), rest: rest);
        Idle(world, 1f);
        ThreatFraming threats = Threats(world);
        Vector2 half = threats.HalfSize;
        float needed = MathF.Max(1f, MathF.Max(MathF.Max((360f + 32f) / halfWidth, (60f + 32f) / halfHeight), MathF.Max((100f + 32f) / halfWidth, (260f + 32f) / halfHeight)));
        Assert.Equal(MathF.Min(needed, threats.MaxScale), threats.Scale, 2);
        Assert.Equal(rest.X / rest.Y, half.X / half.Y, 3);
    }

    [Fact]
    public void Where_the_player_aims_changes_nothing_to_the_view()
    {
        LevelDefinition level = Content.Levels["a02_opposed"];
        GameWorld left = World(level), right = World(level);
        for (int s = 1; s <= 600; s++)
        {
            float time = s * Dt;
            var move = new Vector2(MathF.Cos(time), MathF.Sin(time * 0.7f));
            Step(left, new PlayerCommands { Move = move, AimTarget = left.Player.Position + new Vector2(-200f, 50f * MathF.Sin(time * 9f)) });
            Step(right, new PlayerCommands { Move = move, AimTarget = right.Player.Position + new Vector2(300f, -120f) });
            Assert.Equal(left.Player.Position, right.Player.Position);
            Assert.Equal(Threats(left).Scale, Threats(right).Scale);
        }
    }

    [Theory]
    [InlineData(30f, 14f, 6)]   // east of the low wall: six in sight, more than the widest view holds
    [InlineData(32f, 17f, 5)]   // five in sight, all held
    public void Seven_threats_in_the_large_hall_are_all_in_view_within_the_widest(float x, float y, int inSight)
    {
        GameWorld world = World(Content.Levels["a02_hall_crowd"]);
        world.Player.Position = At(x, y);
        Idle(world, 0.3f);
        ThreatFraming threats = Threats(world);
        Assert.True(threats.Threats.Count >= inSight - 1, $"{threats.Threats.Count} threats");
        foreach (ThreatFraming.Threat threat in threats.Threats)
        {
            Vector2 offset = threat.Position - world.Player.Position;
            bool fits = MathF.Abs(offset.X) + 32f <= threats.HalfSize.X + 0.5f && MathF.Abs(offset.Y) + 32f <= threats.HalfSize.Y + 0.5f;
            Assert.True(fits || threats.Scale >= threats.MaxScale - 0.001f, $"{threat.Actor.LevelId} at {offset}, view {threats.HalfSize}, scale {threats.Scale} / {threats.MaxScale}");
        }
    }

    [Fact]
    public void Variant_D_runs_nothing_in_the_other_variants()
    {
        GameWorld world = World(Hall((new Vector2(0f, -300f), "pistol")), Variant(D, FairnessVariant.A));
        Idle(world, 1f);
        Assert.Empty(Threats(world).Threats);
        Assert.Equal(1f, Threats(world).Scale);
        world.Fairness!.Variant = FairnessVariant.D;
        Idle(world, 0.6f);
        Assert.True(Threats(world).Scale > 1.5f);
    }
}
