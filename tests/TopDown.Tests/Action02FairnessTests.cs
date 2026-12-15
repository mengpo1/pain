using System.Numerics;
using System.Text;
using TopDown.Content;
using TopDown.Core.Ai;
using TopDown.Core.Definitions;
using TopDown.Core.Fairness;
using TopDown.Core.World;
using static TopDown.Tests.Action02Support;

namespace TopDown.Tests;

/// <summary>
/// ACTION-02 prototype (mengpo1/pain#26): framing by zones, engagement envelope and aim preparation. The
/// experiment is opt-in: only a pack with a <c>fairness.json</c> brings it (tools/Prototypes/action02), and
/// its variant A must play exactly like the game without it.
/// </summary>
public class Action02FairnessTests
{
    private static readonly ContentDatabase Content = LoadPrototype();
    private static FairnessSettings Base => Content.Fairness!.Settings;

    private static GameWorld World(LevelDefinition level, FairnessSettings? settings, int seed = 1) =>
        GameWorld.Create(level, With(Content.Definitions, settings), seed);

    /// <summary>The player in the middle of an empty hall of 40 tiles and one armed guard, positions in units from the player.</summary>
    private static LevelDefinition Duel(Vector2 guardOffset, float facingDegrees, string weapon = "pistol")
    {
        LevelDefinition level = Hall(Content, 40);
        level.Player.Position = new Vector2(19.5f, 19.5f);
        level.Player.WeaponId = LevelBuilder.NoWeapon;
        level.Actors.Add(Guard("shooter", new Vector2(19.5f, 19.5f) + guardOffset / 32f, facingDegrees, weapon));
        return level;
    }

    private sealed record Run(List<(float Time, GameEvent Event)> Events, GameWorld World)
    {
        public float First<T>(Func<T, bool>? where = null) where T : GameEvent =>
            Events.Where(e => e.Event is T t && (where is null || where(t))).Select(e => e.Time).DefaultIfEmpty(float.NaN).First();

        public List<float> All<T>(Func<T, bool>? where = null) where T : GameEvent =>
            Events.Where(e => e.Event is T t && (where is null || where(t))).Select(e => e.Time).ToList();
    }

    private static Run Play(GameWorld world, float seconds, Func<GameWorld, float, PlayerCommands>? commands = null, Action<GameWorld, float>? each = null)
    {
        var events = new List<(float, GameEvent)>();
        int steps = (int)MathF.Round(seconds / Dt);
        for (int s = 1; s <= steps; s++)
        {
            float time = s * Dt;
            world.Step(Dt, commands?.Invoke(world, time) ?? new PlayerCommands { AimTarget = world.Player.Position + new Vector2(0f, 60f) });
            foreach (GameEvent e in world.Events) events.Add((time, e));
            world.ClearEvents();
            each?.Invoke(world, time);
        }

        return new Run(events, world);
    }

    private static bool EnemyShot(ShotFired shot) => !shot.Shooter.IsPlayer;

    // ------------------------------------------------------------------ opt-in, reference unchanged

    [Theory]
    [InlineData]
    [InlineData("noct_prototype")]
    [InlineData("noct_inspired")]
    public void Shipped_profiles_have_no_fairness_settings(params string[] mods)
    {
        ContentDatabase content = LoadProfile(mods);
        Assert.Null(content.Fairness);
        Assert.Null(content.Definitions.Fairness);
        foreach (LevelDefinition level in content.PlayableCampaign.Concat(content.PlayableExtraLevels))
            Assert.Null(GameWorld.Create(level, content.Definitions, 1).Fairness);
    }

    [Fact]
    public void No_shipped_pack_carries_the_experiment()
    {
        foreach (string root in new[] { "Content", "Mods" })
            Assert.Empty(Directory.GetFiles(Path.Combine(RepositoryRoot, root), ContentLoader.FairnessFile, SearchOption.AllDirectories));
    }

    /// <summary>Everything the simulation holds that a player could notice, at one step.</summary>
    private static string Signature(GameWorld world)
    {
        var text = new StringBuilder();
        foreach (Actor actor in world.Actors)
            text.Append(actor.Id).Append(':').Append(actor.Position.X.ToString("R")).Append(',').Append(actor.Position.Y.ToString("R")).Append(',')
                .Append(actor.Facing.ToString("R")).Append(',').Append(actor.State).Append(',').Append(actor.Health).Append(',')
                .Append(actor.Brain?.State.ToString() ?? "-").Append(';');
        foreach (Projectile projectile in world.Projectiles)
            text.Append(projectile.Position.X.ToString("R")).Append(',').Append(projectile.Position.Y.ToString("R")).Append(';');
        text.Append(world.Outcome).Append(world.Score.Total);
        return text.ToString();
    }

    /// <summary>A fixed script: the player walks around and aims, whatever happens.</summary>
    private static PlayerCommands Script(GameWorld world, float time)
    {
        float angle = time * 0.9f;
        return new PlayerCommands
        {
            Move = new Vector2(MathF.Cos(angle * 0.7f), MathF.Sin(angle)),
            AimTarget = world.Player.Position + new Vector2(MathF.Cos(angle * 2f), MathF.Sin(angle * 2f)) * 80f,
            Run = (int)(time * 2f) % 3 == 0,
        };
    }

    /// <summary>Where the player walks on the test scenes: through the door, to the guards.</summary>
    private static readonly Dictionary<string, Vector2[]> Routes = new()
    {
        ["a02_hall"] = [At(6f, 14f), At(12f, 14f), At(20f, 14f), At(26f, 8f)],
        ["a02_hall_crowd"] = [At(6f, 14f), At(12f, 14f), At(20f, 14f), At(26f, 8f)],
        ["a02_corridors"] = [At(23f, 15f), At(23f, 11f), At(34f, 11f), At(35f, 6f)],
        ["a02_sight"] = [At(9f, 10f), At(14f, 9f), At(17f, 6f)],
        ["a02_opposed"] = [At(21f, 12f), At(14f, 15f)],
    };

    /// <summary>Commands that walk the route of a scene, then the fixed script (the script alone elsewhere).</summary>
    private static Func<GameWorld, float, PlayerCommands> Walker(string levelId)
    {
        Vector2[] route = Routes.GetValueOrDefault(levelId, []);
        int leg = 0;
        return (world, time) =>
        {
            if (leg >= route.Length) return Script(world, time);
            Vector2 to = route[leg] - world.Player.Position;
            if (to.Length() < 10f) leg++;
            return new PlayerCommands { Move = to.Length() > 0.1f ? Vector2.Normalize(to) : Vector2.Zero, AimTarget = world.Player.Position + to };
        };
    }

    /// <summary>
    /// A is the reference and B only changes what is drawn: with either, the simulation is the one of the game
    /// without the settings, step for step, on the shipped levels and on the test scenes.
    /// </summary>
    [Theory]
    [InlineData("demo", FairnessVariant.A)]
    [InlineData("warehouse", FairnessVariant.A)]
    [InlineData("offices", FairnessVariant.A)]
    [InlineData("first_night", FairnessVariant.A)]
    [InlineData("a02_hall", FairnessVariant.A)]
    [InlineData("a02_hall_crowd", FairnessVariant.A)]
    [InlineData("a02_corridors", FairnessVariant.A)]
    [InlineData("demo", FairnessVariant.B)]
    [InlineData("warehouse", FairnessVariant.B)]
    [InlineData("offices", FairnessVariant.B)]
    [InlineData("a02_hall_crowd", FairnessVariant.B)]
    [InlineData("a02_corridors", FairnessVariant.B)]
    [InlineData("demo", FairnessVariant.D)]
    [InlineData("warehouse", FairnessVariant.D)]
    [InlineData("offices", FairnessVariant.D)]
    [InlineData("first_night", FairnessVariant.D)]
    [InlineData("a02_hall", FairnessVariant.D)]
    [InlineData("a02_hall_crowd", FairnessVariant.D)]
    [InlineData("a02_corridors", FairnessVariant.D)]
    [InlineData("a02_sight", FairnessVariant.D)]
    [InlineData("a02_opposed", FairnessVariant.D)]
    public void Variants_A_B_and_D_play_like_the_game_without_the_settings(string levelId, FairnessVariant variant)
    {
        LevelDefinition level = Content.Levels[levelId];
        foreach (int seed in new[] { 1, 7 })
        {
            GameWorld reference = World(level, null, seed), tested = World(level, Variant(Base, variant), seed);
            Assert.Null(reference.Fairness);
            Assert.NotNull(tested.Fairness);
            // On the test scenes the player walks to the guards, so that they do shoot.
            Func<GameWorld, float, PlayerCommands> walkReference = Walker(levelId), walkTested = Walker(levelId);
            int enemyShots = 0, threatened = 0;
            for (int s = 1; s <= 1800; s++)
            {
                reference.Step(Dt, walkReference(reference, s * Dt));
                tested.Step(Dt, walkTested(tested, s * Dt));
                if (tested.Fairness!.Threats.Scale > 1.01f) threatened++;
                Assert.True(Signature(reference) == Signature(tested), $"{levelId} {variant} seed {seed}: differs at step {s}");
                Assert.Equal(reference.Events.Count, tested.Events.Count);
                enemyShots += reference.Events.Count(e => e is ShotFired shot && EnemyShot(shot));
                reference.ClearEvents();
                tested.ClearEvents();
            }

            if (Routes.ContainsKey(levelId)) Assert.True(enemyShots > 0, $"{levelId} seed {seed}: the guards must shoot for the check to mean something");
            // D must have widened the view on its scenes, or the identity says nothing about it.
            if (variant == FairnessVariant.D && Routes.ContainsKey(levelId)) Assert.True(threatened > 0, $"{levelId} seed {seed}: D never widened the view");
        }
    }

    /// <summary>
    /// The same identity where it matters most: a guard that sees the player and shoots. A and B leave every
    /// step as it is; C does not, which shows that the scene would reveal a difference.
    /// </summary>
    [Theory]
    [InlineData(0f, -200f, "pistol")]
    [InlineData(0f, -360f, "pistol")]
    [InlineData(300f, -150f, "smg")]
    [InlineData(-300f, 40f, "rifle")]
    [InlineData(120f, 120f, "shotgun")]
    public void Variants_A_B_and_D_leave_a_duel_as_it_is(float dx, float dy, string weapon)
    {
        LevelDefinition level = Duel(new Vector2(dx, dy), TopDown.Core.Geometry.Geo.RadToDeg(MathF.Atan2(-dy, -dx)), weapon);
        List<string> Trace(FairnessSettings? settings)
        {
            GameWorld world = World(level, settings, seed: 5);
            var trace = new List<string>();
            for (int s = 1; s <= 360; s++)
            {
                world.Step(Dt, Script(world, s * Dt));
                trace.Add($"{Signature(world)}|{world.Events.Count}");
                world.ClearEvents();
            }

            return trace;
        }

        List<string> reference = Trace(null);
        Assert.Equal(reference, Trace(Variant(Base, FairnessVariant.A)));
        Assert.Equal(reference, Trace(Variant(Base, FairnessVariant.B)));
        Assert.Equal(reference, Trace(Variant(Base, FairnessVariant.D)));
        Assert.NotEqual(reference, Trace(Variant(Base, FairnessVariant.C)));
    }

    /// <summary>The same check has teeth: C does change what the guards of the hall do.</summary>
    [Fact]
    public void Variant_C_plays_differently()
    {
        LevelDefinition level = Duel(new Vector2(0f, -200f), 90f);
        Run reference = Play(World(level, null), 1f), tested = Play(World(level, Variant(Base, FairnessVariant.C)), 1f);
        Assert.True(reference.First<ShotFired>(EnemyShot) < tested.First<ShotFired>(EnemyShot) - 0.2f);
    }

    [Fact]
    public void Changing_the_variant_while_playing_takes_effect_at_once()
    {
        GameWorld world = World(Duel(new Vector2(0f, -200f), 90f), Variant(Base, FairnessVariant.C));
        Run before = Play(world, 0.5f);
        Assert.False(float.IsNaN(before.First<AimStarted>()));
        Assert.True(float.IsNaN(before.First<ShotFired>(EnemyShot)));
        world.Fairness!.Variant = FairnessVariant.A;
        Run after = Play(world, 0.1f);
        Assert.False(float.IsNaN(after.First<ShotFired>(EnemyShot)));
    }

    // ------------------------------------------------------------------ framing

    private static readonly string[] HallScenes = ["a02_hall", "a02_hall_one", "a02_hall_crowd", "a02_hall_empty"];

    private static void AssertSameMap(FramingMap expected, FramingMap actual)
    {
        Assert.Equal((expected.Width, expected.Height), (actual.Width, actual.Height));
        for (int y = 0; y < expected.Height; y++)
        {
            for (int x = 0; x < expected.Width; x++)
            {
                Assert.Equal(expected.At(x, y), actual.At(x, y));
                Assert.Equal(expected.RawAt(x, y), actual.RawAt(x, y));
            }
        }
    }

    /// <summary>The same hall empty, with one, three or seven guards: the tiles ask for the same heights.</summary>
    [Fact]
    public void The_framing_asked_by_a_room_does_not_depend_on_who_is_in_it()
    {
        FramingMap empty = World(Content.Levels["a02_hall_empty"], Variant(Base, FairnessVariant.B)).Fairness!.Map;
        foreach (string scene in HallScenes)
            AssertSameMap(empty, World(Content.Levels[scene], Variant(Base, FairnessVariant.B)).Fairness!.Map);
        // With both rules.
        FairnessSettings sight = Variant(Base, FairnessVariant.B);
        sight.Framing.GenericRule = GenericFraming.Sight;
        FramingMap emptyBySight = World(Content.Levels["a02_hall_empty"], sight).Fairness!.Map;
        foreach (string scene in HallScenes) AssertSameMap(emptyBySight, World(Content.Levels[scene], sight).Fairness!.Map);
    }

    /// <summary>
    /// While seven guards hunt, shoot and open doors, the view is exactly what a director fed with the player's
    /// positions alone gives: nothing else enters it. The map built again at the end is the one of the start.
    /// </summary>
    [Theory]
    [InlineData("a02_hall_crowd")]
    [InlineData("a02_corridors")]
    [InlineData("warehouse")]
    public void The_view_follows_the_player_position_and_nothing_else(string levelId)
    {
        // The player walks to where the guards are (through the door of the scene), then keeps moving about.
        Func<GameWorld, float, PlayerCommands> Walk = Walker(levelId);

        FairnessSettings settings = Variant(Base, FairnessVariant.C);
        GameWorld world = World(Content.Levels[levelId], settings, seed: 3);
        FairnessRuntime fairness = world.Fairness!;
        FramingMap start = fairness.Map;
        var alone = new FramingDirector(settings.Framing, fairness.Director.ViewHeight);
        bool alerted = false;
        for (int s = 1; s <= 2400; s++)
        {
            // The world reads the framing where the player stands when the step begins.
            Vector2 standing = world.Player.Position;
            world.Step(Dt, Walk(world, s * Dt));
            alerted |= world.Actors.Any(a => a.Brain is { State: AiState.Chase });
            world.ClearEvents();
            alone.Update(Dt, start.At(standing));
            Assert.Equal(alone.ViewHeight, fairness.Director.ViewHeight);
            Assert.Equal(alone.Goal, fairness.Director.Goal);
        }

        Assert.True(alerted, "the scene must have enemies reacting for the check to mean something");
        AssertSameMap(start, FramingMap.Build(world.Map, settings.Framing, settings.Zones.GetValueOrDefault(levelId)));
    }

    [Fact]
    public void A_room_asks_for_one_height_and_a_wider_room_is_announced_at_its_door()
    {
        FramingMap map = World(Content.Levels["a02_hall"], Variant(Base, FairnessVariant.B)).Fairness!.Map;
        // The antechamber (7 x 6 tiles) holds in the nominal view, the hall (28 x 28) needs the widest.
        for (int y = 12; y <= 17; y++)
            for (int x = 1; x <= 7; x++)
                Assert.Equal(400f, map.RawAt(x, y));
        for (int y = 1; y <= 28; y++)
            for (int x = 15; x <= 42; x++)
                if (map.RawAt(x, y) > 0f) Assert.Equal(615f, map.RawAt(x, y));
        // Two tiles before the door (anticipation of 64 units), the wider view is already asked for; further in, not yet.
        Assert.Equal(615f, map.At(8, 14));
        Assert.Equal(615f, map.At(7, 14));
        Assert.Equal(615f, map.At(6, 14));
        Assert.Equal(400f, map.At(5, 14));
        Assert.Equal(400f, map.At(2, 13));
    }

    /// <summary>
    /// A small room along a wide corridor: the corridor is announced around the door of the room and nowhere
    /// else. The wall between them does not let it through.
    /// </summary>
    [Fact]
    public void A_wider_space_is_never_announced_through_a_wall()
    {
        FramingMap map = World(Content.Levels["a02_corridors"], Variant(Base, FairnessVariant.B)).Fairness!.Map;
        // The room spans tiles 8..16 x 2..8, its door is at (12, 9) and the corridor runs along rows 10..12.
        Assert.Equal(615f, map.At(12, 9));
        Assert.Equal(615f, map.At(12, 8));
        Assert.Equal(615f, map.At(12, 7));
        Assert.Equal(615f, map.At(11, 8));
        Assert.Equal(400f, map.At(12, 6));
        // Along the same wall, away from the door: one tile from the corridor as the crow flies, and still the room's height.
        foreach (int x in new[] { 8, 9, 10, 14, 15, 16 }) Assert.Equal(400f, map.At(x, 8));
        for (int x = 8; x <= 16; x++) Assert.Equal(400f, map.RawAt(x, 8));
    }

    /// <summary>A room is measured in both directions: a corridor three tiles high and forty-six long asks for the widest view.</summary>
    [Fact]
    public void A_long_room_asks_for_a_wide_view_even_when_it_is_low()
    {
        FairnessSettings settings = Variant(Base, FairnessVariant.B);
        LevelDefinition level = Hall(Content, 12);
        // A hall of 12 tiles holds in the nominal view; the same hall stretched to 40 tiles long does not.
        Assert.Equal(400f, World(level, settings).Fairness!.Map.RawAt(5, 5));
        LevelDefinition corridor = Copy(level);
        corridor.Map = corridor.Map.Select(row => row[..1] + new string(row[1], 40) + row[^1..]).ToList();
        float asked = World(corridor, settings).Fairness!.Map.RawAt(5, 5);
        Assert.Equal(615f, asked);
    }

    [Fact]
    public void A_zone_written_for_the_level_replaces_the_generic_rule()
    {
        FairnessSettings settings = Variant(Base, FairnessVariant.B);
        settings.Framing.Anticipation = 0f;
        settings.Zones["a02_hall"] = [new FramingZone { Id = "north", X = 15, Y = 1, Width = 28, Height = 10, ViewHeight = 500f }];
        FramingMap map = World(Content.Levels["a02_hall"], settings).Fairness!.Map;
        Assert.Equal(500f, map.At(20, 5));
        Assert.Equal(500f, map.At(42, 10));
        Assert.Equal(615f, map.At(20, 11));
        Assert.Equal(400f, map.At(3, 14));
    }

    [Fact]
    public void Without_a_generic_rule_every_tile_keeps_the_first_level()
    {
        FairnessSettings settings = Variant(Base, FairnessVariant.B);
        settings.Framing.GenericRule = GenericFraming.None;
        FramingMap map = World(Content.Levels["a02_hall"], settings).Fairness!.Map;
        Assert.Equal(400f, map.At(30, 15));
        Assert.Equal(400f, map.At(3, 14));
        Assert.Equal(0f, map.At(0, 0));
    }

    /// <summary>Widening is immediate and takes 0.35 s; narrowing waits 1.5 s then takes 0.7 s; a short dip changes nothing.</summary>
    [Fact]
    public void The_view_widens_at_once_and_narrows_only_after_the_hold()
    {
        FramingSettings framing = Base.Framing;
        var director = new FramingDirector(framing, 400f);
        float previous = 400f;
        for (int s = 1; s <= (int)MathF.Round(framing.TransitionTime / Dt); s++)
        {
            director.Update(Dt, 615f);
            Assert.True(director.ViewHeight >= previous, "widening never goes back");
            previous = director.ViewHeight;
        }

        Assert.Equal(615f, director.ViewHeight);
        Assert.False(director.Moving);

        // A dip shorter than the hold: nothing moves.
        for (int s = 0; s < (int)(framing.HoldTime / Dt) - 2; s++) director.Update(Dt, 400f);
        Assert.Equal(615f, director.ViewHeight);
        director.Update(Dt, 615f);
        for (int s = 0; s < (int)(framing.HoldTime / Dt) - 2; s++) director.Update(Dt, 400f);
        Assert.Equal(615f, director.ViewHeight);

        // The narrower demand lasts: the view narrows, over the return time.
        int waited = 0;
        while (!director.Moving && waited < 10)
        {
            director.Update(Dt, 400f);
            waited++;
        }

        Assert.True(director.Moving, "the view narrows once the hold is over");
        int steps = 1;
        while (director.Moving && steps < 10_000)
        {
            director.Update(Dt, 400f);
            steps++;
        }

        Assert.Equal(400f, director.ViewHeight);
        Assert.InRange(steps * Dt, framing.ReturnTime - 0.05f, framing.ReturnTime + 0.01f);
    }

    [Fact]
    public void Crossing_back_and_forth_at_a_door_does_not_make_the_view_pump()
    {
        // The player paces across the antechamber door of the hall scene: 2 s on each side, five times.
        FairnessSettings settings = Variant(Base, FairnessVariant.B);
        GameWorld world = World(Content.Levels["a02_hall_empty"], settings);
        FramingDirector director = world.Fairness!.Director;
        int changes = 0;
        float goal = director.Goal;
        Play(world, 20f, (w, time) =>
        {
            bool east = (int)(time / 2f) % 2 == 0;
            float target = east ? At(11f, 14f).X : At(5f, 14f).X;
            float dx = target - w.Player.Position.X;
            return new PlayerCommands { Move = new Vector2(MathF.Abs(dx) < 4f ? 0f : MathF.Sign(dx), MathF.Sign(At(0f, 14f).Y - w.Player.Position.Y) * 0.2f), AimTarget = w.Player.Position + Vector2.UnitX * 50f };
        }, (_, _) =>
        {
            if (director.Goal != goal) changes++;
            goal = director.Goal;
        });
        // It widens once on the way to the hall and stays wide: each stay in the antechamber is shorter than the hold.
        Assert.Equal(1, changes);
        Assert.Equal(615f, director.ViewHeight);
    }

    // ------------------------------------------------------------------ engagement

    private static readonly Vector2 Above200 = new(0f, -200f);

    [Fact]
    public void The_first_shot_waits_for_the_preparation_and_is_announced()
    {
        FairnessSettings settings = Variant(Base, FairnessVariant.C);
        Run run = Play(World(Duel(Above200, 90f), settings), 1.2f);
        float aim = run.First<AimStarted>(), steady = run.First<AimSteadied>(), shot = run.First<ShotFired>(EnemyShot);
        Assert.InRange(aim, 0f, 0.05f);
        Assert.InRange(shot - aim, settings.Engagement.PrepareTime - 1.5f * Dt, settings.Engagement.PrepareTime + 1.5f * Dt);
        Assert.InRange(shot - steady, settings.Engagement.SteadyTime - 1.5f * Dt, settings.Engagement.SteadyTime + 1.5f * Dt);
        Assert.Equal(settings.Engagement.PrepareTime, run.Events.Select(e => e.Event).OfType<AimStarted>().First().Duration);
        // The reference shoots after its reaction time alone.
        Assert.InRange(Play(World(Duel(Above200, 90f), null), 1.2f).First<ShotFired>(EnemyShot), 0.3f, 0.35f);
    }

    [Fact]
    public void The_steady_aim_does_not_follow_a_player_who_moves()
    {
        FairnessSettings settings = Variant(Base, FairnessVariant.C);
        GameWorld world = World(Duel(Above200, 90f), settings);
        Actor guard = world.Actors.First(a => !a.IsPlayer);
        float steadied = float.NaN, facingThen = float.NaN, shotAngle = float.NaN;
        bool turned = false;
        Run run = Play(world, 0.75f,
            (w, time) => new PlayerCommands { Move = time > 0.4f ? Vector2.UnitX : Vector2.Zero, AimTarget = w.Player.Position + Vector2.UnitY * 60f },
            (w, time) =>
            {
                if (!float.IsNaN(steadied) && float.IsNaN(shotAngle) && guard.Brain!.IsAimSteady) turned |= guard.Facing != facingThen;
                if (float.IsNaN(steadied) && guard.Brain!.IsAimSteady)
                {
                    steadied = time;
                    facingThen = guard.Facing;
                }
            });
        ShotFired shot = run.Events.Select(e => e.Event).OfType<ShotFired>().First(EnemyShot);
        Assert.False(float.IsNaN(steadied));
        Assert.False(turned, "the aim must not move once steadied");
        // The shot leaves along the steadied aim (the guard's aim error, 3 degrees, plus the pistol's spread).
        Assert.InRange(MathF.Abs(TopDown.Core.Geometry.Geo.AngleDifference(shot.Angle, facingThen)), 0f, TopDown.Core.Geometry.Geo.DegToRad(5f));
        // The player has moved 250 u/s for 0.2 s by then: that first bullet passes behind.
        Assert.True(world.Player.IsAlive);
        Assert.True(float.IsNaN(run.First<ActorHit>(h => h.Target.IsPlayer)));
    }

    [Fact]
    public void After_the_first_shot_the_weapon_fires_at_its_own_pace()
    {
        FairnessSettings settings = Variant(Base, FairnessVariant.C);
        LevelDefinition level = Duel(Above200, 90f, "smg");
        // The player strafes so as to stay alive under fire for a while.
        static PlayerCommands Strafe(GameWorld w, float time) => new() { Move = (int)(time / 0.35f) % 2 == 0 ? Vector2.UnitX : -Vector2.UnitX, AimTarget = w.Player.Position + Vector2.UnitY * 60f };
        static void Unhurt(GameWorld w, float _) => w.Player.Health = 1e9f;
        List<float> reference = Play(World(level, null, 5), 2f, Strafe, Unhurt).All<ShotFired>(EnemyShot);
        List<float> tested = Play(World(level, settings, 5), 2f, Strafe, Unhurt).All<ShotFired>(EnemyShot);
        Assert.True(reference.Count >= 4 && tested.Count >= 4, $"{reference.Count} and {tested.Count} shots");
        float cooldown = Content.Definitions.Weapons["smg"].Cooldown;
        float Fastest(List<float> shots) => shots.Zip(shots.Skip(1), (a, b) => b - a).Min();
        Assert.InRange(Fastest(reference), cooldown - 0.5f * Dt, cooldown + 1.5f * Dt);
        Assert.InRange(Fastest(tested), cooldown - 0.5f * Dt, cooldown + 1.5f * Dt);
    }

    /// <summary>From 360 units above the player the reference shoots at once; under the rules the guard walks in first.</summary>
    [Fact]
    public void Outside_the_guaranteed_view_the_guard_comes_closer_instead_of_shooting()
    {
        FairnessSettings settings = Variant(Base, FairnessVariant.C);
        LevelDefinition level = Duel(new Vector2(0f, -360f), 90f);

        Run reference = Play(World(level, null), 3f);
        Assert.InRange(reference.First<ShotFired>(EnemyShot), 0.3f, 0.35f);

        GameWorld world = World(level, settings);
        Actor guard = world.Actors.First(a => !a.IsPlayer);
        Vector2 half = world.Fairness!.EnvelopeHalfSize;
        Assert.Equal(615f, world.Fairness.Director.ViewHeight);
        Assert.Equal(615f / 2f - settings.Engagement.Margin, half.Y, 3);
        Assert.Equal(615f * settings.Framing.ReferenceAspect / 2f - settings.Engagement.Margin, half.X, 3);

        float aimAt = float.NaN, shotAt = float.NaN;
        Vector2 aimFrom = default, shotFrom = default;
        var events = new List<GameEvent>();
        for (int s = 1; s <= 360 && float.IsNaN(shotAt); s++)
        {
            world.Step(Dt, new PlayerCommands { AimTarget = world.Player.Position + new Vector2(0f, 60f) });
            foreach (GameEvent e in world.Events)
            {
                if (e is AimStarted && float.IsNaN(aimAt)) (aimAt, aimFrom) = (s * Dt, guard.Position);
                if (e is ShotFired fired && fired.Shooter == guard) (shotAt, shotFrom) = (s * Dt, guard.Position);
            }

            world.ClearEvents();
            // It keeps moving towards the player until it is inside.
            if (float.IsNaN(aimAt) && s > 30) Assert.True(guard.Velocity.Length() > 50f, $"the guard must be walking in at step {s}");
        }

        Assert.False(float.IsNaN(shotAt), "the guard must end up shooting");
        Assert.True(MathF.Abs(aimFrom.Y - world.Player.Position.Y) <= half.Y, "the aim starts inside the guaranteed view");
        Assert.True(MathF.Abs(shotFrom.Y - world.Player.Position.Y) <= half.Y, "the shot starts inside the guaranteed view");
        Assert.True(shotAt - aimAt >= settings.Engagement.PrepareTime - 1.5f * Dt);
        Assert.True(shotAt > reference.First<ShotFired>(EnemyShot) + settings.Engagement.PrepareTime);
    }

    /// <summary>
    /// While the view widens at a door, the envelope is the one of the view as it stands at that step, never
    /// the one of the view it is going to: a guard may not aim from where the player does not see yet.
    /// </summary>
    [Fact]
    public void The_envelope_grows_with_the_view_and_not_ahead_of_it()
    {
        FairnessSettings settings = Variant(Base, FairnessVariant.C);
        GameWorld world = World(Content.Levels["a02_hall_empty"], settings);
        FairnessRuntime fairness = world.Fairness!;
        Assert.Equal(400f, fairness.Director.ViewHeight);
        Func<GameWorld, float, PlayerCommands> walk = Walker("a02_hall");
        int during = 0;
        for (int s = 1; s <= 600 && fairness.Director.ViewHeight < 615f; s++)
        {
            world.Step(Dt, walk(world, s * Dt));
            world.ClearEvents();
            if (!fairness.Director.Moving) continue;
            during++;
            Assert.True(fairness.Director.ViewHeight < fairness.Director.Goal);
            Assert.Equal(fairness.Director.ViewHeight / 2f - settings.Engagement.Margin, fairness.EnvelopeHalfSize.Y, 3);
            Assert.Equal(fairness.Director.ViewHeight * settings.Framing.ReferenceAspect / 2f - settings.Engagement.Margin, fairness.EnvelopeHalfSize.X, 3);
        }

        Assert.True(during > 20, $"{during} steps seen while the view was widening");
        Assert.Equal(615f, fairness.Director.ViewHeight);
    }

    /// <summary>
    /// The rules read neither the mouse nor the far look: wherever the player aims, the guard does the same
    /// thing at the same instants.
    /// </summary>
    [Theory]
    [InlineData(0f, -360f)]
    [InlineData(300f, -150f)]
    [InlineData(-420f, 0f)]
    public void Where_the_player_looks_changes_nothing_to_what_the_guard_does(float dx, float dy)
    {
        FairnessSettings settings = Variant(Base, FairnessVariant.C);
        float facing = TopDown.Core.Geometry.Geo.RadToDeg(MathF.Atan2(-dy, -dx));
        List<string> Guard(Vector2 aimOffset)
        {
            GameWorld world = World(Duel(new Vector2(dx, dy), facing), settings);
            Actor guard = world.Actors.First(a => !a.IsPlayer);
            var trace = new List<string>();
            Play(world, 2.5f, (w, _) => new PlayerCommands { AimTarget = w.Player.Position + aimOffset }, (w, _) =>
                trace.Add($"{guard.Position.X:R},{guard.Position.Y:R},{guard.Facing:R},{guard.Brain!.IsAiming},{w.Projectiles.Count}"));
            return trace;
        }

        List<string> near = Guard(new Vector2(0f, 60f));
        // The cursor at the far edge of the screen, on each side, and the far look (which is only ever a cursor position for the simulation).
        Assert.Equal(near, Guard(new Vector2(-900f, 0f)));
        Assert.Equal(near, Guard(new Vector2(900f, 500f)));
        Assert.Equal(near, Guard(new Vector2(0f, -2000f)));
    }

    /// <summary>
    /// No placement makes a guard passive: wherever the reference shoots from, the guard under the rules shoots
    /// too, from inside the guaranteed view, within the time to walk in and prepare.
    /// </summary>
    [Fact]
    public void Every_guard_that_shoots_in_the_reference_also_shoots_under_the_rules()
    {
        FairnessSettings settings = Variant(Base, FairnessVariant.C);
        int compared = 0;
        for (float angle = 0f; angle < 360f; angle += 30f)
        {
            foreach (float distance in new[] { 80f, 180f, 280f, 380f, 430f })
            {
                Vector2 offset = TopDown.Core.Geometry.Geo.FromAngle(TopDown.Core.Geometry.Geo.DegToRad(angle)) * distance;
                LevelDefinition level = Duel(offset, angle + 180f);
                float reference = Play(World(level, null), 4f).First<ShotFired>(EnemyShot);
                if (float.IsNaN(reference)) continue;
                GameWorld world = World(level, settings);
                Actor guard = world.Actors.First(a => !a.IsPlayer);
                Vector2 delta = default;
                float shot = float.NaN;
                Play(world, 6f, null, (w, time) =>
                {
                    if (!float.IsNaN(shot) || w.Projectiles.Count == 0) return;
                    (shot, delta) = (time, guard.Position - w.Player.Position);
                });
                Assert.False(float.IsNaN(shot), $"no shot under the rules from {offset}");
                Vector2 half = world.Fairness!.EnvelopeHalfSize;
                Assert.True(MathF.Abs(delta.X) <= half.X + 2f && MathF.Abs(delta.Y) <= half.Y + 2f, $"shot from outside the view at {offset}: {delta}");
                // At most: the walk in at running speed (180 u/s) from the edge of sight, the preparation and a margin.
                Assert.True(shot <= reference + 200f / 180f + settings.Engagement.PrepareTime + 0.6f, $"{offset}: {shot:0.00} s against {reference:0.00} s");
                compared++;
            }
        }

        Assert.True(compared >= 50, $"{compared} placements compared");
    }

    [Fact]
    public void A_broken_aim_is_prepared_again()
    {
        FairnessSettings settings = Variant(Base, FairnessVariant.C);
        GameWorld world = World(Duel(Above200, 90f), settings);
        Vector2 home = world.Player.Position;
        // The player stands still for the first shot, is then taken out of sight range for half a second, and comes back.
        Run run = Play(world, 2.2f, null, (w, time) =>
        {
            w.Player.Health = 1e9f;
            if (time is > 0.7f and < 1.2f) w.Player.Position = home + new Vector2(0f, 700f);
            else if (time >= 1.2f && w.Player.Position != home) w.Player.Position = home;
        });
        List<float> aims = run.All<AimStarted>();
        List<float> shots = run.All<ShotFired>(EnemyShot);
        Assert.True(aims.Count >= 2, $"{aims.Count} preparations");
        float back = aims.First(a => a > 1.2f);
        Assert.DoesNotContain(shots, s => s > 0.75f + settings.Engagement.AimGrace && s < back + settings.Engagement.PrepareTime - 1.5f * Dt);
        Assert.Contains(shots, s => s >= back + settings.Engagement.PrepareTime - 1.5f * Dt);
    }

    [Fact]
    public void An_attacked_guard_may_answer_from_outside_the_view_when_the_setting_allows_it()
    {
        LevelDefinition level = Duel(new Vector2(0f, -360f), 90f);
        float FirstShotFrom(float returnFire)
        {
            FairnessSettings settings = Variant(Base, FairnessVariant.C);
            settings.Engagement.ReturnFireTime = returnFire;
            GameWorld world = World(level, settings);
            Actor guard = world.Actors.First(a => !a.IsPlayer);
            guard.Brain!.OnAttacked(world.Player);
            float distance = float.NaN;
            Play(world, 3f, null, (w, _) =>
            {
                if (float.IsNaN(distance) && w.Projectiles.Count > 0) distance = MathF.Abs(guard.Position.Y - w.Player.Position.Y);
            });
            return distance;
        }

        Assert.True(FirstShotFrom(0f) <= 615f / 2f - 48f + 2f);
        // With three seconds to answer, it shoots from where it stands (it still walks to its preferred range meanwhile).
        Assert.True(FirstShotFrom(3f) > 615f / 2f - 48f + 2f);
    }

    /// <summary>
    /// The option against shooting guards from where they may not shoot back: a player who fires a firearm may be
    /// answered from outside the view for a while. Swinging a bat from afar gives no such right.
    /// </summary>
    [Fact]
    public void A_guard_may_answer_a_player_who_fires_from_outside_the_view_when_the_setting_allows_it()
    {
        float FirstShotFrom(float answer, string playerWeapon)
        {
            LevelDefinition level = Duel(new Vector2(0f, -360f), 90f);
            level.Player.WeaponId = playerWeapon;
            FairnessSettings settings = Variant(Base, FairnessVariant.C);
            settings.Engagement.AnswerShotsTime = answer;
            GameWorld world = World(level, settings);
            Actor guard = world.Actors.First(a => !a.IsPlayer);
            float distance = float.NaN;
            // The player attacks away from the guard, so that nothing it does can hit it.
            Play(world, 3f, (w, _) => new PlayerCommands { AimTarget = w.Player.Position + new Vector2(0f, 200f), AttackPressed = true, AttackHeld = true }, (w, _) =>
            {
                if (float.IsNaN(distance) && w.Projectiles.Any(p => p.Owner == guard)) distance = MathF.Abs(guard.Position.Y - w.Player.Position.Y);
            });
            return distance;
        }

        float edge = 615f / 2f - 48f + 2f;
        Assert.True(FirstShotFrom(0f, "pistol") <= edge, "without the setting the guard walks in first");
        Assert.True(FirstShotFrom(2f, "pistol") > edge, "with the setting it answers from where it stands");
        Assert.True(FirstShotFrom(2f, "bat") <= edge, "a melee swing is not a shot to answer");
    }

    /// <summary>The option for point-blank encounters: below a distance, another preparation time applies.</summary>
    [Fact]
    public void At_close_range_the_preparation_may_be_shorter()
    {
        FairnessSettings settings = Variant(Base, FairnessVariant.C);
        settings.Engagement.CloseRange = 140f;
        settings.Engagement.ClosePrepareTime = 0.4f;
        float near = Play(World(Duel(new Vector2(0f, -100f), 90f), settings), 1.5f).First<ShotFired>(EnemyShot);
        float far = Play(World(Duel(new Vector2(0f, -200f), 90f), settings), 1.5f).First<ShotFired>(EnemyShot);
        Assert.InRange(near, 0.4f, 0.4f + 0.03f);
        Assert.InRange(far, settings.Engagement.PrepareTime, settings.Engagement.PrepareTime + 0.03f);
    }

    [Fact]
    public void Without_the_envelope_only_the_preparation_remains()
    {
        FairnessSettings settings = Variant(Base, FairnessVariant.C);
        settings.Engagement.Envelope = false;
        Run run = Play(World(Duel(new Vector2(0f, -360f), 90f), settings), 2f);
        Assert.InRange(run.First<ShotFired>(EnemyShot), settings.Engagement.PrepareTime - 0.02f, settings.Engagement.PrepareTime + 0.06f);
    }

    [Fact]
    public void Bullets_are_left_alone()
    {
        // Same weapon definitions with and without the settings, and a bullet kills under the rules as it does without.
        ContentDatabase action = LoadProfile();
        foreach ((string id, WeaponDefinition weapon) in action.Definitions.Weapons)
        {
            WeaponDefinition other = Content.Definitions.Weapons[id];
            Assert.Equal((weapon.Range, weapon.ProjectileSpeed, weapon.Damage, weapon.FireRate, weapon.SpreadDegrees, weapon.Pellets),
                (other.Range, other.ProjectileSpeed, other.Damage, other.FireRate, other.SpreadDegrees, other.Pellets));
        }

        Run run = Play(World(Duel(Above200, 90f), Variant(Base, FairnessVariant.C)), 2f);
        Assert.False(float.IsNaN(run.First<PlayerDied>()), "a player who does not move is still shot dead");
    }

    // ------------------------------------------------------------------ settings

    [Fact]
    public void The_pack_loads_without_diagnostics_and_its_presets_change_what_they_say()
    {
        Assert.DoesNotContain(Content.Diagnostics.Items, d => d.Severity != Severity.Info && d.ToString().Contains("fairness", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(Content.Diagnostics.Items, d => d.Severity == Severity.Error);
        FairnessCatalog catalog = Content.Fairness!;
        Assert.Same(catalog.Settings, Content.Definitions.Fairness);
        FairnessSettings fast = catalog.Presets.Single(p => p.Name == "court-400-80").Settings;
        Assert.Equal((0.4f, 0.08f), (fast.Engagement.PrepareTime, fast.Engagement.SteadyTime));
        Assert.Equal(Base.Engagement.Margin, fast.Engagement.Margin);
        Assert.Equal(Base.Framing.Levels, fast.Framing.Levels);
        Assert.Equal(GenericFraming.Sight, catalog.Presets.Single(p => p.Name == "regle-vue").Settings.Framing.GenericRule);
        Assert.Equal(PixelZoomMode.Integer, catalog.Presets.Single(p => p.Name == "zoom-entier").Settings.Framing.PixelZoom);
        foreach (string scene in HallScenes.Append("a02_corridors").Append("a02_sight").Append("a02_opposed")) Assert.DoesNotContain(scene, Content.InvalidLevels);
    }

    [Fact]
    public void A_preset_applied_while_playing_replaces_the_rules_and_keeps_the_variant()
    {
        // The world starts in B; the preset, like every setting of the pack, says D: the variant in use stays.
        GameWorld world = World(Duel(Above200, 90f), Variant(Base, FairnessVariant.B));
        FairnessSettings preset = Content.Fairness!.Presets.Single(p => p.Name == "court-400-80").Settings;
        Assert.Equal(FairnessVariant.D, preset.Variant);
        world.Fairness!.Apply(preset);
        Assert.Equal(FairnessVariant.B, world.Fairness.Variant);
        world.Fairness.Variant = FairnessVariant.C;
        Run run = Play(world, 1f);
        Assert.InRange(run.First<ShotFired>(EnemyShot) - run.First<AimStarted>(), 0.4f - 1.5f * Dt, 0.4f + 1.5f * Dt);
    }
}
