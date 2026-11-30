using System.Numerics;
using TopDown.Content;
using TopDown.Core.Definitions;
using TopDown.Core.Gameplay;
using TopDown.Core.World;
using static TopDown.Tests.TestContent;

namespace TopDown.Tests;

/// <summary>
/// Score feedback (SCORE-01): points for a knockdown the player causes, once per victim and outside the
/// combo; and a summary event when a combo of two kills or more runs out.
/// </summary>
public class ScoreFeedbackTests
{
    private const int KnockdownPoints = 100;

    private static DefinitionSet Rules(bool knockdownPoints = true, bool enabled = true) => Definitions(rules =>
    {
        rules.Score.Enabled = enabled;
        if (knockdownPoints) rules.Score.Points[ScoreTracker.KnockdownKey] = KnockdownPoints;
    });

    /// <summary>The player (bare hands) at (2, 2), dummies (dormant) as given.</summary>
    private static GameWorld Arena(DefinitionSet definitions, string? playerWeapon = null, params LevelActor[] actors) =>
        World(new LevelDefinitionBuilder(Room(20, 8), new Vector2(2, 2), playerWeapon: playerWeapon).With(actors).Build(), definitions);

    private static Actor Dummy(GameWorld world, int index = 0) => world.Actors.Where(a => a != world.Player).ElementAt(index);

    /// <summary>Steps the world and gathers every event it produced.</summary>
    private static List<GameEvent> Steps(GameWorld world, float seconds, PlayerCommands commands = default)
    {
        var events = new List<GameEvent>();
        int steps = (int)MathF.Round(seconds / Dt);
        for (int i = 0; i < steps; i++)
        {
            world.ClearEvents();
            world.Step(Dt, commands);
            events.AddRange(world.Events);
            commands.AttackPressed = false;
            commands.InteractPressed = false;
            commands.PickupOrThrowPressed = false;
        }

        return events;
    }

    private static List<GameEvent> Punch(GameWorld world, Actor target) => Steps(world, 0.1f, Aim(world, target.Position, attack: true));

    /// <summary>Walks the player up to <paramref name="distance"/> from the target (a punch reaches 26 to 27 units).</summary>
    private static List<GameEvent> Approach(GameWorld world, Actor target, float distance = 20f)
    {
        var events = new List<GameEvent>();
        for (int i = 0; i < 600 && Vector2.Distance(world.Player.Position, target.Position) > distance; i++)
        {
            Vector2 toward = Vector2.Normalize(target.Position - world.Player.Position);
            events.AddRange(Steps(world, Dt, new PlayerCommands { Move = toward, AimTarget = target.Position }));
        }

        return events;
    }

    /// <summary>Bare-handed execution of a downed target, from close by: a press per blow until it dies (2 s at most).</summary>
    private static List<GameEvent> Execute(GameWorld world, Actor target)
    {
        List<GameEvent> events = Approach(world, target);
        events.AddRange(Steps(world, 0.05f, new PlayerCommands { InteractPressed = true, AimTarget = target.Position }));
        for (int i = 0; i < 13 && target.IsAlive; i++)
            events.AddRange(Steps(world, 0.15f, new PlayerCommands { AttackPressed = true, AimTarget = target.Position }));
        events.AddRange(Steps(world, 0.2f));
        return events;
    }

    private static IEnumerable<PointsScored> Knockdowns(IEnumerable<GameEvent> events) => events.OfType<PointsScored>().Where(p => p.Knockdown);

    private static IEnumerable<PointsScored> Kills(IEnumerable<GameEvent> events) => events.OfType<PointsScored>().Where(p => !p.Knockdown);

    // ------------------------------------------------------------------ knockdowns

    [Fact]
    public void A_knockdown_by_the_player_scores_where_the_victim_fell_without_counting_as_a_kill()
    {
        GameWorld world = Arena(Rules(), actors: Enemy("dummy", 2.8f, 2));
        Actor dummy = Dummy(world);

        List<GameEvent> events = Punch(world, dummy);

        Assert.Equal(ActorState.KnockedDown, dummy.State);
        PointsScored points = Assert.Single(events.OfType<PointsScored>());
        Assert.True(points.Knockdown);
        Assert.Equal(KnockdownPoints, points.Points);
        Assert.Equal(HitMethod.Melee, points.Method);
        Assert.True(Vector2.Distance(points.Position, dummy.Position) < 16f);
        Assert.Equal(KnockdownPoints, world.Score.Total);
        Assert.Equal(0, world.Score.Kills);
        Assert.Equal(0, world.Score.Combo);
    }

    [Fact]
    public void Knocking_the_same_victim_down_again_scores_nothing_more()
    {
        GameWorld world = Arena(Rules(), actors: Enemy("dummy", 2.8f, 2));
        Actor dummy = Dummy(world);
        var events = new List<GameEvent>();

        events.AddRange(Punch(world, dummy));
        // The punch throws it out of reach: step up and hit it again on the floor (it goes down again).
        events.AddRange(Steps(world, 0.4f));
        events.AddRange(Approach(world, dummy));
        events.AddRange(Punch(world, dummy));
        Assert.Equal(2, events.OfType<ActorKnockedDown>().Count(e => e.Target == dummy));
        // And once it is back on its feet, any other knockdown the player causes (a thrown weapon here).
        for (int i = 0; i < 600 && !dummy.CanAct; i++) events.AddRange(Steps(world, Dt));
        Assert.True(dummy.CanAct, $"still {dummy.State}");
        world.ClearEvents();
        world.Combat.ApplyHit(dummy, new Hit(0f, "thrown", true, 2f, Vector2.UnitX, 0f, world.Player, HitMethod.Thrown));
        events.AddRange(world.Events);

        Assert.Equal(3, events.OfType<ActorKnockedDown>().Count(e => e.Target == dummy));
        Assert.Single(Knockdowns(events));
        Assert.Equal(KnockdownPoints, world.Score.Total);
    }

    [Fact]
    public void A_knockdown_then_an_execution_scores_both_and_the_kill_as_before()
    {
        GameWorld world = Arena(Rules(), actors: Enemy("dummy", 2.8f, 2));
        Actor dummy = Dummy(world);

        List<GameEvent> events = Punch(world, dummy);
        events.AddRange(Execute(world, dummy));

        Assert.False(dummy.IsAlive);
        Assert.Equal([KnockdownPoints], Knockdowns(events).Select(p => p.Points));
        PointsScored kill = Assert.Single(Kills(events));
        Assert.Equal(HitMethod.Execution, kill.Method);
        Assert.Equal(500, kill.Points);
        Assert.Equal(1, kill.Combo);
        Assert.Equal(KnockdownPoints + 500, world.Score.Total);
        Assert.Equal(1, world.Score.Kills);
    }

    [Fact]
    public void A_direct_kill_scores_as_before_and_no_knockdown()
    {
        GameWorld world = Arena(Rules(), "revolver", Enemy("dummy", 10, 2));

        List<GameEvent> events = Steps(world, 0.6f, Aim(world, TileCenter(10, 2), attack: true));

        Assert.Empty(Knockdowns(events));
        Assert.Equal([300], Kills(events).Select(p => p.Points));
        Assert.Equal(300, world.Score.Total);
    }

    [Fact]
    public void Knockdowns_by_enemies_without_a_source_or_of_the_player_score_nothing()
    {
        GameWorld world = Arena(Rules(), actors: [Enemy("dummy", 10, 2), Enemy("dummy", 10, 5)]);
        Actor first = Dummy(world), second = Dummy(world, 1);
        var events = new List<GameEvent>();

        Hit Shove(Actor? source) => new(0f, "unarmed", true, 2f, Vector2.UnitX, 0f, source, HitMethod.Melee);
        world.ClearEvents();
        world.Combat.ApplyHit(first, Shove(second));        // an enemy floors another
        world.Combat.ApplyHit(second, Shove(null));         // nobody to credit
        world.Combat.ApplyHit(world.Player, Shove(first));  // the player is floored
        events.AddRange(world.Events);

        Assert.Equal(3, events.OfType<ActorKnockedDown>().Count());
        Assert.Empty(events.OfType<PointsScored>());
        Assert.Equal(0, world.Score.Total);
    }

    /// <summary>The scoring rule for a knockdown credited to the player through a door (the hit a door gives, applied directly).</summary>
    [Fact]
    public void A_door_hit_credited_to_the_player_scores_its_knockdown()
    {
        GameWorld world = Arena(Rules(), actors: Enemy("dummy", 10, 2));
        Actor dummy = Dummy(world);

        world.ClearEvents();
        world.Combat.ApplyHit(dummy, new Hit(0f, "door", true, 2f, Vector2.UnitX, 160f, world.Player, HitMethod.Door));

        PointsScored points = Assert.Single(world.Events.OfType<PointsScored>());
        Assert.True(points.Knockdown);
        Assert.Equal(HitMethod.Door, points.Method);
    }

    [Fact]
    public void A_wounded_enemy_crawling_gives_no_knockdown_points_and_its_kill_counts_once()
    {
        DefinitionSet definitions = Rules();
        definitions.Actor("dummy").Wound = new WoundDefinition { CrawlSpeed = 30f };
        definitions.Weapon("pistol").WoundChance = 1f;
        GameWorld world = Arena(definitions, "pistol", Enemy("dummy", 10, 2));
        Actor dummy = Dummy(world);
        Hit bullet = new(100f, "bullet", false, 0f, Vector2.UnitX, 120f, world.Player, HitMethod.Firearm, definitions.Weapon("pistol"));
        var events = new List<GameEvent>();

        world.ClearEvents();
        world.Combat.ApplyHit(dummy, bullet);
        events.AddRange(world.Events);
        Assert.True(dummy.IsWounded);
        Assert.Single(events.OfType<ActorWounded>());
        Assert.Empty(events.OfType<PointsScored>());

        world.ClearEvents();
        world.Combat.ApplyHit(dummy, bullet);
        events.AddRange(world.Events);

        Assert.False(dummy.IsAlive);
        Assert.Empty(Knockdowns(events));
        Assert.Equal([300], Kills(events).Select(p => p.Points));
        Assert.Equal(1, world.Score.Kills);
        Assert.Equal(300, world.Score.Total);
    }

    [Fact]
    public void Without_knockdown_points_in_the_rules_a_knockdown_scores_nothing()
    {
        GameWorld world = Arena(Rules(knockdownPoints: false), actors: Enemy("dummy", 2.8f, 2));

        List<GameEvent> events = Punch(world, Dummy(world));

        Assert.Single(events.OfType<ActorKnockedDown>());
        Assert.Empty(events.OfType<PointsScored>());
        Assert.Equal(0, world.Score.Total);
    }

    [Fact]
    public void Knockdown_points_leave_the_combo_alone()
    {
        GameWorld world = Arena(Rules(), "revolver", Enemy("dummy", 10, 2), Enemy("dummy", 2.8f, 5));
        Actor near = Dummy(world, 1);

        Steps(world, 0.6f, Aim(world, TileCenter(10, 2), attack: true));
        Assert.Equal(1, world.Score.Combo);
        float before = world.Score.ComboTimeLeft;
        // The second dummy is floored by a thrown weapon one second later: not a kill, not multiplied.
        world.ClearEvents();
        world.Combat.ApplyHit(near, new Hit(0f, "thrown", true, 2f, Vector2.UnitX, 0f, world.Player, HitMethod.Thrown));

        Assert.Equal([KnockdownPoints], world.Events.OfType<PointsScored>().Select(p => p.Points));
        Assert.Equal(1, world.Score.Combo);
        Assert.Equal(before, world.Score.ComboTimeLeft);
        Assert.Equal(1, world.Score.Kills);
        Assert.Equal(300 + KnockdownPoints, world.Score.Total);
    }

    // ------------------------------------------------------------------ end of a combo

    [Fact]
    public void A_combo_reports_its_summary_once_when_it_runs_out()
    {
        GameWorld world = Arena(Rules(), "revolver", Enemy("dummy", 10, 2), Enemy("dummy", 10, 4));
        var events = new List<GameEvent>();
        events.AddRange(Steps(world, 0.6f, Aim(world, TileCenter(10, 2), attack: true)));
        events.AddRange(Steps(world, 0.6f, Aim(world, TileCenter(10, 4), attack: true)));
        Assert.Equal(2, world.Score.Combo);
        float lastKill = world.Time - (world.Score.ComboWindow - world.Score.ComboTimeLeft);

        float? endedAt = null;
        for (int i = 0; i < 600 && endedAt is null; i++)
        {
            List<GameEvent> step = Steps(world, Dt);
            events.AddRange(step);
            if (step.OfType<ComboEnded>().Any()) endedAt = world.Time;
        }

        ComboEnded ended = Assert.Single(events.OfType<ComboEnded>());
        Assert.Equal(2, ended.Count);
        Assert.Equal(300 + 600, ended.Points);
        // The combo window is unchanged (3 s in these rules): the summary comes when it closes.
        Assert.InRange(endedAt!.Value - lastKill, world.Score.ComboWindow - Dt, world.Score.ComboWindow + 2 * Dt);
        Assert.Equal(0, world.Score.Combo);
        Assert.Equal(300 + 600, world.Score.Total);
        Assert.Empty(Steps(world, 4f).OfType<ComboEnded>());
    }

    [Fact]
    public void A_single_kill_ends_without_a_summary()
    {
        GameWorld world = Arena(Rules(), "revolver", Enemy("dummy", 10, 2));

        List<GameEvent> events = Steps(world, 0.6f, Aim(world, TileCenter(10, 2), attack: true));
        events.AddRange(Steps(world, 4f));

        Assert.Equal(0, world.Score.Combo);
        Assert.Empty(events.OfType<ComboEnded>());
    }

    [Fact]
    public void After_a_combo_runs_out_the_next_kills_start_a_new_one()
    {
        GameWorld world = Arena(Rules(), "revolver",
            Enemy("dummy", 10, 1), Enemy("dummy", 10, 2), Enemy("dummy", 10, 4), Enemy("dummy", 10, 5));
        var events = new List<GameEvent>();
        events.AddRange(Steps(world, 0.6f, Aim(world, TileCenter(10, 1), attack: true)));
        events.AddRange(Steps(world, 0.6f, Aim(world, TileCenter(10, 2), attack: true)));
        events.AddRange(Steps(world, 3.5f));
        events.AddRange(Steps(world, 0.6f, Aim(world, TileCenter(10, 4), attack: true)));
        Assert.Equal(1, world.Score.Combo);
        events.AddRange(Steps(world, 0.6f, Aim(world, TileCenter(10, 5), attack: true)));
        Assert.Equal(2, world.Score.Combo);
        events.AddRange(Steps(world, 3.5f));

        Assert.Equal([(2, 900), (2, 900)], events.OfType<ComboEnded>().Select(e => (e.Count, e.Points)));
        Assert.Equal(4, world.Score.Kills);
        Assert.Equal(2, world.Score.BestCombo);
        Assert.Equal(900 + 900, world.Score.Total);
    }

    [Fact]
    public void With_the_score_disabled_there_are_no_points_and_no_summary()
    {
        GameWorld world = Arena(Rules(enabled: false), "revolver", Enemy("dummy", 10, 2), Enemy("dummy", 10, 4), Enemy("dummy", 2.8f, 6));
        var events = new List<GameEvent>();

        world.ClearEvents();
        world.Combat.ApplyHit(Dummy(world, 2), new Hit(0f, "thrown", true, 2f, Vector2.UnitX, 0f, world.Player, HitMethod.Thrown));
        events.AddRange(world.Events);
        events.AddRange(Steps(world, 0.6f, Aim(world, TileCenter(10, 2), attack: true)));
        events.AddRange(Steps(world, 0.6f, Aim(world, TileCenter(10, 4), attack: true)));
        events.AddRange(Steps(world, 4f));

        Assert.Equal(2, world.Score.Kills);
        Assert.Equal(0, world.Score.Total);
        Assert.Empty(events.OfType<PointsScored>());
        Assert.Empty(events.OfType<ComboEnded>());
    }

    // ------------------------------------------------------------------ shipped content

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

    private static ContentDatabase Load(string modsRoot, params string[] mods) => ContentLoader.Load(new ContentLoadOptions
    {
        ContentRoot = Path.Combine(RepositoryRoot, "Content"),
        ModsRoot = modsRoot,
        EnabledMods = mods,
    });

    /// <summary>
    /// The action pack scores a knockdown 100 points (SCORE-01, A1). The thermal profiles inherit the value but
    /// keep the score off.
    /// </summary>
    [Theory]
    [InlineData("noct_prototype", false)]
    [InlineData("noct_inspired", false)]
    [InlineData(null, true)]
    public void Each_profile_keeps_its_score_rules(string? mod, bool enabled)
    {
        ContentDatabase content = mod is null
            ? Load(Path.Combine(RepositoryRoot, "Mods"))
            : Load(Path.Combine(RepositoryRoot, "Mods"), mod);

        Assert.Equal(enabled, content.Definitions.Rules.Score.Enabled);
        Assert.Equal(KnockdownPoints, content.Definitions.Rules.Score.Points[ScoreTracker.KnockdownKey]);
    }

    /// <summary>
    /// In a thermal level, what scores in the action pack scores nothing: a knockdown by the player, two quick
    /// kills. Kills are still counted (results screen), as before.
    /// </summary>
    [Theory]
    [InlineData("noct_prototype", "noct_demo")]
    [InlineData("noct_inspired", "outpost")]
    public void Nothing_scores_in_the_thermal_profiles(string mod, string id)
    {
        ContentDatabase content = Load(Path.Combine(RepositoryRoot, "Mods"), mod);
        GameWorld world = GameWorld.Create(content.Levels[id], content.Definitions, seed: 1);
        List<Actor> enemies = world.Actors.Where(a => a != world.Player && a.IsAlive && world.Player.IsHostileTo(a)).Take(3).ToList();
        Assert.Equal(3, enemies.Count);
        var events = new List<GameEvent>();

        world.ClearEvents();
        world.Combat.ApplyHit(enemies[0], new Hit(0f, "door", true, 2f, Vector2.UnitX, 0f, world.Player, HitMethod.Door));
        world.Combat.ApplyHit(enemies[1], new Hit(10_000f, "bullet", false, 0f, Vector2.UnitX, 0f, world.Player, HitMethod.Firearm));
        world.Combat.ApplyHit(enemies[2], new Hit(10_000f, "bullet", false, 0f, Vector2.UnitX, 0f, world.Player, HitMethod.Firearm));
        events.AddRange(world.Events);
        events.AddRange(Steps(world, 4f));

        Assert.Equal(2, world.Score.Kills);
        Assert.Equal(0, world.Score.Total);
        Assert.Empty(events.OfType<PointsScored>());
        Assert.Empty(events.OfType<ComboEnded>());
    }

    /// <summary>
    /// A real door: in cal_door the player runs into the closed door; it swings and floors the thug right behind
    /// it. The door's last pusher is the player, so the knockdown scores, as a door hit.
    /// </summary>
    [Fact]
    public void A_door_the_player_kicks_open_into_an_enemy_scores_its_knockdown()
    {
        ContentDatabase content = Load(Path.Combine(RepositoryRoot, "tools", "CalibrationScenes"), "calibration");
        GameWorld world = GameWorld.Create(content.Levels["cal_door"], content.Definitions, seed: 1);
        Actor thug = Dummy(world);
        var events = new List<GameEvent>();

        for (int i = 0; i < 360 && !thug.IsDown; i++)
            events.AddRange(Steps(world, Dt, new PlayerCommands { Move = Vector2.UnitX, AimTarget = world.Player.Position + new Vector2(400f, 0f) }));

        Assert.True(thug.IsDown);
        Assert.Contains(events.OfType<ActorKnockedDown>(), e => e.Target == thug && e.Method == HitMethod.Door && e.Source == world.Player);
        PointsScored points = Assert.Single(events.OfType<PointsScored>());
        Assert.True(points.Knockdown);
        Assert.Equal(HitMethod.Door, points.Method);
        Assert.Equal(KnockdownPoints, points.Points);
        Assert.Equal(KnockdownPoints, world.Score.Total);
        Assert.Equal(0, world.Score.Kills);
    }

    /// <summary>
    /// The manual check scene (tools/CalibrationScenes, mod "score_check", knockdowns at 100 for the session):
    /// punch the first thug, punch it again on the floor, finish it; punch and finish the second; wait. Points:
    /// +100, +500, +100, +1000, then "COMBO x2: 1500 pts" when the combo runs out. The second thug stays asleep
    /// until it is punched.
    /// </summary>
    [Fact]
    public void The_check_scene_shows_knockdown_points_kills_then_the_combo_summary()
    {
        ContentDatabase content = Load(Path.Combine(RepositoryRoot, "tools", "CalibrationScenes"), "score_check");
        Assert.Empty(content.Diagnostics.Items.Where(d => d.Severity != Severity.Info).Select(d => d.ToString()));
        Assert.Equal(KnockdownPoints, content.Definitions.Rules.Score.Points[ScoreTracker.KnockdownKey]);
        GameWorld world = GameWorld.Create(content.Levels["score_check"], content.Definitions, seed: 1);
        Actor first = Dummy(world), second = Dummy(world, 1);
        var events = new List<GameEvent>();

        events.AddRange(Approach(world, first));
        events.AddRange(Punch(world, first));
        events.AddRange(Approach(world, first));
        events.AddRange(Punch(world, first));
        events.AddRange(Execute(world, first));
        Assert.False(first.IsAlive);
        Assert.Equal(TopDown.Core.Ai.AiState.Dormant, second.Brain!.State);
        events.AddRange(Approach(world, second));
        events.AddRange(Punch(world, second));
        events.AddRange(Execute(world, second));
        Assert.False(second.IsAlive);
        Assert.Equal(2, world.Score.Combo);
        events.AddRange(Steps(world, 3.5f));

        Assert.Equal([(100, true), (500, false), (100, true), (1000, false)], events.OfType<PointsScored>().Select(p => (p.Points, p.Knockdown)));
        ComboEnded ended = Assert.Single(events.OfType<ComboEnded>());
        Assert.Equal((2, 1500), (ended.Count, ended.Points));
        Assert.Equal(1700, world.Score.Total);
    }
}
