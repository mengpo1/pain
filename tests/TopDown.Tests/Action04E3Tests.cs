using System.Numerics;
using System.Text.Json;
using TopDown.Content;
using TopDown.Content.Json;
using TopDown.Core.Ai;
using TopDown.Core.Definitions;
using TopDown.Core.Difficulty;
using TopDown.Core.Ground;
using TopDown.Core.World;
using TopDown.Desktop;

namespace TopDown.Tests;

/// <summary>
/// ACTION-04/E3a (mengpo1/pain#59, specification R3 of #58): the four levels of the pack action04, on the real content of
/// the integration chain. The matrix and its order (T3), the player untouched (T8), the coefficients of the floor kept to
/// the struggle (T14: getting up, T15: knock-out), a knocked-out enemy that contests its execution (T16 to T19), the camera
/// D (T6), the symmetry of the engine (T7), and the layer of the future styles (T27). T4 and T20 are measures:
/// Probes/Action04E3Probes.cs. T1 is Action04IdentityTraceTests.
/// </summary>
public class Action04E3Tests
{
    private const float Dt = 1f / 120f;
    private static readonly string[] AllLevels = ["easy", "normal", "hard", "extreme"];

    public static TheoryData<string> Levels => [.. AllLevels];

    // Our own load: these tests change the level and the floor rules of its definitions.
    private static readonly Lazy<ContentDatabase> Loaded = new(() => Action04Support.Chain(withAction04: true));
    private static ContentDatabase Pack => Loaded.Value;

    private static T Copy<T>(T value) => JsonSerializer.Deserialize<T>(JsonSerializer.Serialize(value, ContentJson.Options), ContentJson.Options)!;

    /// <summary>The content's definitions with a level, a change of the floor rules and styles, for one world.</summary>
    private static GameWorld Create(LevelDefinition scene, string? level, int seed = 1, Action<GroundSettings>? floor = null, Func<Actor, CombatStyle?>? styles = null,
        ModifierDefinition? modifier = null)
    {
        DefinitionSet definitions = Pack.Definitions;
        GroundSettings shared = definitions.Ground!;
        definitions.Ground = Copy(shared);
        floor?.Invoke(definitions.Ground);
        definitions.StyleOf = styles;
        try
        {
            return DifficultySelection.CreateWorld(scene, definitions, seed, modifier, level is null ? null : Pack.Difficulty!.Level(level));
        }
        finally
        {
            definitions.Ground = shared;
            definitions.StyleOf = null;
        }
    }

    /// <summary>The empty room of a03e1_lateral: the player, and dormant characters around it.</summary>
    private static LevelDefinition Room(string playerWeapon, params (string Definition, Vector2 Offset, string Weapon)[] others)
    {
        LevelDefinition room = BodyWidthTests.Copy(Pack.Levels["a03e1_lateral"]);
        room.Weapons.Clear();
        room.Actors.Clear();
        room.Player.Position = new Vector2(8f, 5f);
        room.Player.WeaponId = playerWeapon;
        foreach ((string definition, Vector2 offset, string weapon) in others)
            room.Actors.Add(new LevelActor { Id = $"a{room.Actors.Count}", Definition = definition, Behavior = AiBehavior.Dormant, WeaponId = weapon, Position = room.Player.Position + offset });
        return room;
    }

    private static readonly Vector2 Contact = new(0.7f, -0.3f);
    private static readonly Vector2 Far = new(-6f, 4f);

    private static void KnockOut(GameWorld world, Actor target, float seconds) =>
        world.Combat.ApplyHit(target, new Hit(0f, "door", true, seconds, Vector2.UnitX, 0f, null, HitMethod.Door));

    private static void Step(GameWorld world, bool press = false, bool letGo = false) =>
        world.Step(Dt, new PlayerCommands { StrugglePressed = press, PickupOrThrowPressed = letGo, AimTarget = world.Player.Position + Vector2.UnitX * 20f });

    /// <summary>E3b R4 gives Easy and Normal executions of one press: put aside to look at a struggle there (Action04E3bSinglePressTests has the rule).</summary>
    private static void Struggles(GroundSettings floor) => floor.Struggle.SinglePress.Clear();

    /// <summary>The player and a knocked-out thug at contact, the player starting to finish it off.</summary>
    private sealed class Scene
    {
        public Scene(string? level, float knockedOut = 2.6f, string position = GroundSettings.Lateral, int seed = 1, string weapon = "none",
            Action<GroundSettings>? floor = null, string? reversal = null, (string, Vector2, string)? third = null)
        {
            var others = new List<(string, Vector2, string)> { ("thug", Contact, "none") };
            if (third is { } t) others.Add(t);
            World = Create(Room(weapon, [.. others]), level, seed, floor);
            Ground.PreferOverride = position;
            Ground.ReversalOverride = reversal;
            Enemy = World.Actors[1];
            KnockOut(World, Enemy, knockedOut);
            Assert.False(Ground.StateOf(Enemy).Conscious);
            World.Step(Dt, new PlayerCommands { InteractPressed = true, AimTarget = Enemy.Position });
            Assert.Equal(ActorState.Executing, World.Player.State);
            Assert.Equal(ActorState.BeingExecuted, Enemy.State);
        }

        public GameWorld World { get; }
        public Actor Enemy { get; }
        public GroundSystem Ground => World.Ground!;
        public Struggle? Struggle => Ground.StruggleOf(Enemy);
        public GroundState State => Ground.StateOf(Enemy);

        /// <summary>Steps until the struggle begins (or gives up after a second).</summary>
        public Struggle Begin()
        {
            for (int i = 0; i < 120 && Struggle is null; i++) Step(World);
            return Struggle ?? throw new InvalidOperationException("No struggle.");
        }

        /// <summary>Steps until the condition holds, the player pressing at a rate; the time it took.</summary>
        public float Until(Func<bool> done, float rate = 0f, float limit = 20f)
        {
            float start = World.Time, budget = 1f;
            while (!done())
            {
                Assert.True(World.Time - start < limit, "never happened");
                bool press = rate > 0f && budget >= 1f - 1e-4f;
                if (press) budget -= 1f;
                Step(World, press);
                budget += rate * Dt;
            }

            return World.Time - start;
        }

        public T? Last<T>() where T : GameEvent => World.Events.OfType<T>().LastOrDefault();
    }

    // ---------------- T3a, T12: the pack ----------------

    [Fact]
    public void The_pack_brings_the_four_levels_with_exactly_the_matrix_of_R3_and_no_diagnostic()
    {
        Assert.Empty(Pack.Diagnostics.Errors);
        Assert.DoesNotContain(Pack.Diagnostics.Warnings, w => w.Source.Contains("difficulty", StringComparison.Ordinal) || w.Source.Contains("action04", StringComparison.Ordinal));
        Assert.Equal(AllLevels, Pack.Difficulty!.Names);
        var matrix = new Dictionary<string, float[]>
        {
            // Easy, Normal, Hard, Extreme (R3 § 3.4, E3-10 for Extreme).
            [DifficultyKeys.PressRate] = [0.75f, 1f, 1.25f, 1.25f],
            [DifficultyKeys.Strength] = [0.9f, 1f, 1.1f, 1.1f],
            [DifficultyKeys.Resistance] = [0.9f, 1f, 1f, 1.05f],
            [DifficultyKeys.AlertAllies] = [0.75f, 1f, 1.25f, 1.5f],
            [DifficultyKeys.Hearing] = [0.8f, 1f, 1.15f, 1.3f],
            [DifficultyKeys.VisionRange] = [0.85f, 1f, 1f, 1f],
            [DifficultyKeys.VisionAngle] = [0.9f, 1f, 1.1f, 1.2f],
            [DifficultyKeys.Endurance] = [1f, 1f, 1f, 1f],
            [DifficultyKeys.LoseTarget] = [1f, 1f, 1f, 1f],
            [DifficultyKeys.Search] = [1f, 1f, 1f, 1f],
            [DifficultyKeys.CloseDetection] = [1f, 1f, 1f, 1f],
            [DifficultyKeys.Balance] = [1f, 1f, 1f, 4f], // E3b (E3-8)
        };
        Assert.Equal(DifficultyKeys.Ranges.Keys.Order(), matrix.Keys.Order());
        foreach ((string key, float[] row) in matrix)
        {
            Assert.Equal(row, AllLevels.Select(l => Pack.Difficulty.Level(l)!.Coefficient(key)));
            Assert.Equal(row.Order(), row); // T3a
        }

        Assert.Equal([false, false, true, true], AllLevels.Select(l => Pack.Difficulty.Level(l)!.ContestKnockedOut));
        Assert.All(AllLevels, l => Assert.True(Pack.Difficulty.Level(l)!.DuoEscapable)); // E4 not started
        Assert.Empty(Pack.Difficulty.Normal.Enemies);
        Assert.True(Pack.Difficulty.Normal.IsNeutral);
    }

    private static readonly string[] AddedScenes = ["a04_assomme", "a04_perception", "a04_portee", "a04_angle", "a04_bruit", "a04_alerte", "a04_poing", "a04_poings_deux", "a04_poings_temoins", "a04_chien", "a04_chien_interrompu"];

    [Fact]
    public void The_pack_adds_eleven_scenes_to_the_menu_of_the_chain()
    {
        ContentDatabase chain = Action04Support.Chain(withAction04: false);
        Assert.Equal([.. chain.Game.ExtraLevels, .. AddedScenes], Pack.Game.ExtraLevels);
        Assert.Equal(Pack.Game.ExtraLevels, Pack.PlayableExtraLevels.Select(l => l.Id));
        foreach (string language in new[] { "fr", "en" })
            foreach (string scene in AddedScenes)
            {
                Assert.True(Pack.CreateLocalizer(language).Has($"level.{scene}.name"));
                Assert.True(Pack.CreateLocalizer(language).Has($"level.{scene}.intro"));
                Assert.All(Pack.Levels[scene].Objectives, o => Assert.True(Pack.CreateLocalizer(language).Has(o.TextKey!)));
            }
    }

    // ---------------- T1: Normal on the scenes the base does not have ----------------

    [Fact]
    public void Normal_plays_the_new_scenes_exactly_as_without_a_difficulty()
    {
        foreach (string scene in AddedScenes)
            foreach (bool sturdy in new[] { false, true })
            {
                string Run(string? level) => Action04IdentityTraceTests.Trace(Pack, Pack.Levels[scene], null, sturdy, (l, _, seed, _) => Create(l, level, seed));
                Assert.Equal(Run(null), Run("normal"));
            }
    }

    // ---------------- T8: the player ----------------

    [Theory]
    [MemberData(nameof(Levels))]
    public void The_player_is_never_changed_and_the_enemies_get_the_table_of_the_specification(string level)
    {
        GameWorld world = Create(Room("none", ("thug", Contact, "none"), ("dog", Far, "none"), ("brute", new Vector2(-6f, -3f), "none")), level);
        GroundSettings settings = world.Ground!.Settings;
        Assert.Null(world.Player.Tuning);
        Assert.Null(world.Player.StyledGround);
        Assert.Equal(settings.ValuesOf("player"), world.Ground.ValuesOf(world.Player));
        Assert.Equal(settings.ValuesOf("player"), world.Ground.OwnValuesOf(world.Player));

        // Movement and weapon: the same walk, health and shots as without a difficulty (the enemies are far and dormant).
        string Walk(string? with)
        {
            GameWorld alone = Create(Room("pistol"), with);
            alone.Player.Health -= 1f;
            for (int i = 0; i < 180; i++) alone.Step(Dt, new PlayerCommands { Move = new Vector2(MathF.Cos(i * 0.05f), MathF.Sin(i * 0.03f)), Run = i > 90, AttackPressed = i % 30 == 0, AttackHeld = true, AimTarget = new Vector2(400f, 40f) });
            return $"{alone.Player.Position} {alone.Player.Velocity} {alone.Player.Health} {alone.Player.Weapon!.Ammo} {string.Join(';', alone.Events.OfType<ShotFired>().Select(s => s.ToString()))}";
        }

        Assert.Equal(Walk(null), Walk(level));

        int at = Array.IndexOf(AllLevels, level);
        void Check(int actor, float[] rate, float[] strength, float[] resistance)
        {
            ActorGroundValues values = world.Ground.ValuesOf(world.Actors[actor]);
            Assert.Equal(rate[at], values.PressRate, 4);
            Assert.Equal(strength[at], values.Strength, 4);
            Assert.Equal(strength[at], values.Attack, 4);
            Assert.Equal(strength[at], values.Escape, 4);
            Assert.Equal(resistance[at], values.Resistance, 4);
            Assert.Equal(settings.ValuesOf(world.Actors[actor].Definition.Id).Reaction, values.Reaction);
            Assert.Equal(settings.ValuesOf(world.Actors[actor].Definition.Id).Endurance, values.Endurance);
        }

        Check(1, [1.5f, 2f, 2.5f, 2.5f], [0.9f, 1f, 1.1f, 1.1f], [0.9f, 1f, 1f, 1.05f]);
        Check(2, [2.25f, 3f, 3.75f, 3.75f], [0.72f, 0.8f, 0.88f, 0.88f], [0.72f, 0.8f, 0.8f, 0.84f]);
        Check(3, [1.5f, 2f, 2.5f, 2.5f], [1.125f, 1.25f, 1.375f, 1.375f], [1.125f, 1.25f, 1.25f, 1.3125f]);
    }

    // ---------------- T14 (E3-1): getting up ----------------

    /// <summary>Time a thug left alone takes to be able to act again after a fall.</summary>
    private static float UpAgain(string? level, HitMethod method, float seconds, int seed, float presses = 0f)
    {
        GameWorld world = Create(Room("none", ("thug", new Vector2(5f, 0f), "none")), level, seed, s => { if (presses > 0f) s.GetUp.Presses = presses; });
        Actor thug = world.Actors[1];
        world.Combat.ApplyHit(thug, new Hit(0f, "door", true, seconds, Vector2.UnitX, 0f, null, method));
        while (!thug.CanAct && world.Time < 20f) world.Step(Dt, default);
        return world.Time;
    }

    [Theory]
    [InlineData(HitMethod.Thrown, 2f, 0f)]
    [InlineData(HitMethod.Door, 2.6f, 0f)]
    [InlineData(HitMethod.Door, 1f, 13f)] // a long effort: a rate read from the level would show
    public void An_enemy_left_alone_gets_up_in_the_same_time_at_every_level(HitMethod method, float seconds, float presses)
    {
        for (int seed = 1; seed <= 5; seed++)
        {
            float normal = UpAgain(null, method, seconds, seed, presses);
            Assert.InRange(normal, 0.5f, 19f);
            foreach (string level in AllLevels) Assert.Equal(normal, UpAgain(level, method, seconds, seed, presses));
        }
    }

    [Theory]
    [MemberData(nameof(Levels))]
    public void In_a_struggle_the_enemy_presses_at_the_rate_of_the_level(string level)
    {
        // Conscious, and nobody can win: the steps are nil.
        GameWorld world = Create(Room("none", ("thug", Contact, "none")), level, floor: s =>
        {
            Struggles(s);
            s.Struggle.AttackerStep = s.Struggle.DefenderStep = 0f;
            s.Ai.Jitter = 0f;
        });
        Actor thug = world.Actors[1];
        world.Combat.ApplyHit(thug, new Hit(0f, "thrown", true, 2f, Vector2.UnitX, 0f, null, HitMethod.Thrown));
        world.Step(Dt, new PlayerCommands { InteractPressed = true, AimTarget = thug.Position });
        while (world.Ground!.StruggleOf(thug) is null) { Step(world); Assert.True(world.Time < 60f); }
        int before = thug.Ground!.Counted;
        for (int i = 0; i < 120 * 12; i++) Step(world);
        float rate = 2f * level switch { "easy" => 0.75f, "normal" => 1f, _ => 1.25f };
        Assert.InRange(thug.Ground.Counted - before, (12f - 0.3f) * rate - 1f, (12f - 0.3f) * rate + 1.01f);
    }

    [Fact]
    public void After_a_won_struggle_a_conscious_enemy_gets_up_as_in_Normal()
    {
        static float Rise(string? level)
        {
            GameWorld world = Create(Room("none", ("thug", Contact, "none")), level, floor: s => { Struggles(s); s.Ai.Jitter = 0f; s.GetUp.PressesAfterEscape = 4f; });
            world.Ground!.PreferOverride = GroundSettings.Mounted;
            Actor thug = world.Actors[1];
            world.Combat.ApplyHit(thug, new Hit(0f, "thrown", true, 2f, Vector2.UnitX, 0f, null, HitMethod.Thrown));
            world.Step(Dt, new PlayerCommands { InteractPressed = true, AimTarget = thug.Position });
            while (!world.Events.OfType<StruggleEnded>().Any()) { Step(world); Assert.True(world.Time < 60f); }
            Assert.Equal(StruggleOutcome.DefenderBrokeFree, world.Events.OfType<StruggleEnded>().Last().Outcome);
            float won = world.Time;
            while (!world.Events.OfType<ActorRose>().Any(r => r.Actor == thug)) { Step(world); Assert.True(world.Time < 60f); }
            return world.Time - won;
        }

        float normal = Rise(null);
        Assert.InRange(normal, 0.3f + 3f / 2f - 0.02f, 0.3f + 3f / 2f + 0.03f);
        foreach (string level in AllLevels) Assert.InRange(Rise(level), normal - 0.02f, normal + 0.02f);
    }

    // ---------------- T15 (E3-2): who is knocked out, and for how long ----------------

    [Fact]
    public void Every_fall_knocks_out_the_same_characters_for_the_same_time_at_every_level()
    {
        // The enemy as the victim, then as the author of the blow, for each cause; and the limit of 1.5 of a punch
        // from both sides: 1.4 × 1.1 would pass it, 1.5 × 0.9 would lose it, 1 / (0.66 × 1.1) would lose it.
        (HitMethod Method, string Type)[] causes =
        [
            (HitMethod.Door, "door"), (HitMethod.Melee, "blunt"), (HitMethod.Melee, "unarmed"), (HitMethod.Thrown, "blunt"), (HitMethod.Firearm, "bullet"),
        ];
        (float Strength, float Resistance)[] thugs = [(1f, 1f), (1.4f, 1f), (1.5f, 1f), (1f, 0.66f), (1f, 0.7f)];
        int knockedOut = 0, conscious = 0;
        foreach ((HitMethod method, string type) in causes)
            foreach ((float strength, float resistance) in thugs)
                foreach (bool author in new[] { false, true })
                {
                    float Fall(string? level)
                    {
                        GameWorld world = Create(Room("none", ("thug", Contact, "none")), level,
                            floor: s => s.Actors["thug"] = new ActorGroundSettings { Strength = strength, Resistance = resistance });
                        Actor thug = world.Actors[1], victim = author ? world.Player : thug, source = author ? thug : world.Player;
                        // Fall by fall, not blow by blow: whoever is punched takes some first (E3b, R3 § 3.11.5 and 3.14).
                        int blows = type == "unarmed" && method == HitMethod.Melee ? (int)victim.Strike.Balance : 1;
                        for (int n = 0; n < blows; n++) world.Combat.ApplyHit(victim, new Hit(0f, type, true, 1.7f, Vector2.UnitX, 0f, source, method));
                        Assert.Equal(ActorState.KnockedDown, victim.State);
                        return world.Ground!.StateOf(victim).KnockedOutLeft;
                    }

                    float normal = Fall(null);
                    if (normal > 0f) knockedOut++;
                    else conscious++;
                    foreach (string level in AllLevels) Assert.Equal(normal, Fall(level));
                }

        Assert.True(knockedOut > 0 && conscious > 0);
    }

    // ---------------- T16 (E3-3): who contests ----------------

    [Theory]
    [InlineData(null, false)]
    [InlineData("easy", false)]
    [InlineData("normal", false)]
    [InlineData("hard", true)]
    [InlineData("extreme", true)]
    public void A_knocked_out_enemy_contests_its_execution_in_hard_and_extreme_only(string? level, bool contests)
    {
        foreach (string position in new[] { GroundSettings.Lateral, GroundSettings.Mounted })
        {
            var scene = new Scene(level, position: position);
            if (contests)
            {
                Struggle struggle = scene.Begin();
                Assert.Equal(position, struggle.Position);
                // E3-4: the head start of the position, the same as for a conscious enemy; no blow landed before.
                Assert.Equal(position == GroundSettings.Lateral ? 0.3f : 0.5f, struggle.StartGauge);
                Assert.Equal(0, scene.World.Player.ExecutionStrikesDone);
                Assert.False(scene.State.Conscious);
                scene.Until(() => scene.Struggle is null, rate: 10f);
                Assert.Equal(StruggleOutcome.AttackerWon, scene.Last<StruggleEnded>()!.Outcome);
                scene.Until(() => !scene.Enemy.IsAlive, limit: 2f);
            }
            else
            {
                scene.Until(() => !scene.Enemy.IsAlive, rate: 10f, limit: 2f);
                Assert.Empty(scene.World.Events.OfType<StruggleStarted>());
            }
        }
    }

    [Theory]
    [MemberData(nameof(Levels))]
    public void Neither_the_player_nor_a_wounded_enemy_gains_the_exception_whoever_attacks(string level)
    {
        GameWorld world = Create(Room("pistol", ("thug", Contact, "none"), ("thug", Far, "none")), level);
        Actor player = world.Player, thug = world.Actors[1], other = world.Actors[2];
        GroundSystem ground = world.Ground!;
        bool may = level is "hard" or "extreme";

        // The player knocked out, executed by an enemy: no contest at any level.
        world.Combat.ApplyHit(player, new Hit(0f, "door", true, 2.6f, Vector2.UnitX, 0f, null, HitMethod.Door));
        Assert.False(ground.Contests(thug, player));
        ground.StateOf(player).KnockedOutLeft = 0f;
        Assert.True(ground.Contests(thug, player));

        // The enemy knocked out: the rule belongs to the victim, whoever attacks it (S-4).
        KnockOut(world, thug, 2.6f);
        Assert.Equal(may, ground.Contests(player, thug));
        Assert.Equal(may, ground.Contests(other, thug));

        // A wounded one crawls: never.
        KnockOut(world, other, 2.6f);
        Assert.True(world.Combat.WoundBy(other, new Hit(0f, "bullet", false, 0f, Vector2.UnitX, 0f, player, HitMethod.Firearm)));
        Assert.False(ground.Contests(player, other));

    }

    [Theory]
    [MemberData(nameof(Levels))]
    public void A_point_blank_shot_kills_the_knocked_out_enemy_without_a_struggle(string level)
    {
        GameWorld world = Create(Room("pistol", ("thug", Contact, "none")), level);
        Actor player = world.Player, thug = world.Actors[1];
        KnockOut(world, thug, 2.6f);
        world.Step(Dt, new PlayerCommands { InteractPressed = true, AimTarget = thug.Position });
        Assert.Equal(ExecutionAnimation.Shoot, player.ExecutionAnimation);
        for (int i = 0; i < 240 && thug.IsAlive; i++) world.Step(Dt, new PlayerCommands { AttackPressed = i % 20 == 0, AimTarget = thug.Position });
        Assert.False(thug.IsAlive);
        Assert.Empty(world.Events.OfType<StruggleStarted>());
    }

    [Fact]
    public void A_level_with_the_rule_and_no_coefficient_still_gives_it()
    {
        // A mod may keep the rule alone. The struggle then runs on the enemy's own values.
        GameWorld world = DifficultySelection.CreateWorld(Room("none", ("thug", Contact, "none")), Pack.Definitions, 1, null,
            new DifficultyLevel("hard", new Dictionary<string, float>(), contestKnockedOut: true));
        Actor thug = world.Actors[1];
        KnockOut(world, thug, 2.6f);
        Assert.Equal([DifficultyKeys.Balance], thug.Tuning!.Values.Select(v => v.Key)); // from punches.json, not from the level
        Assert.Null(thug.Tuning.Ground);
        Assert.Equal(world.Ground!.OwnValuesOf(thug), world.Ground.ValuesOf(thug));
        Assert.True(world.Ground.Contests(world.Player, thug));
    }

    [Theory]
    [MemberData(nameof(Levels))]
    public void An_empty_gun_serves_as_a_club_and_is_contested_by_the_rule(string level)
    {
        GameWorld world = Create(Room("pistol", ("thug", Contact, "none")), level);
        while (world.Player.Weapon!.TryConsumeAmmo()) { }
        Actor thug = world.Actors[1];
        KnockOut(world, thug, 2.6f);
        world.Step(Dt, new PlayerCommands { InteractPressed = true, AimTarget = thug.Position });
        Assert.Equal(ActorState.Executing, world.Player.State);
        Assert.NotEqual(ExecutionAnimation.Shoot, world.Player.ExecutionAnimation);
        for (int i = 0; i < 60; i++) Step(world);
        Assert.Equal(level is "hard" or "extreme", world.Events.OfType<StruggleStarted>().Any());
    }

    [Fact]
    public void Any_other_faction_is_hostile_the_engine_has_no_neutral_character()
    {
        // A third faction (a rival here) is an enemy of the player: it gets the level like the others.
        GameWorld world = Create(Room("none", ("a03e1_rival", Far, "none")), "hard");
        Assert.NotEqual("enemies", world.Actors[1].Faction);
        Assert.True(world.Actors[1].IsHostileTo(world.Player));
        Assert.True(world.Actors[1].Tuning!.ContestsKnockedOut);
    }

    [Fact]
    public void An_ally_of_the_player_knocked_out_never_contests()
    {
        DefinitionSet definitions = Action03Support.Definitions();
        ((Dictionary<string, ActorDefinition>)definitions.Actors)["ally"] = new ActorDefinition { Id = "ally", Faction = "player", Health = 100, Radius = 10, Ai = new AiDefinition { Behavior = AiBehavior.Dormant } };
        definitions.Difficulty = Pack.Difficulty!.Level("extreme");
        GameWorld world = GameWorld.Create(new LevelDefinitionBuilder(TestContent.Room(16, 7), new Vector2(3, 3)).With(TestContent.Enemy("dummy", 5f, 3), TestContent.Enemy("ally", 7f, 3)).Build(), definitions);
        Actor enemy = world.Actors[1], ally = world.Actors[2];
        KnockOut(world, enemy, 2f);
        KnockOut(world, ally, 2f);
        Assert.Null(ally.Tuning);
        Assert.False(world.Ground!.Contests(enemy, ally));
        Assert.True(world.Ground.Contests(world.Player, enemy));
    }

    [Fact]
    public void The_struggle_switched_off_by_the_settings_stays_off()
    {
        var scene = new Scene("extreme", floor: s => s.Struggle.Enabled = false);
        scene.Until(() => !scene.Enemy.IsAlive, rate: 10f, limit: 2f);
        Assert.Empty(scene.World.Events.OfType<StruggleStarted>());
    }

    [Theory]
    [InlineData("easy")]
    [InlineData("normal")]
    public void The_loader_and_the_model_refuse_the_exception_in_easy_and_normal(string level)
    {
        Assert.Throws<ArgumentException>(() => new DifficultyLevel(level, new Dictionary<string, float>(), contestKnockedOut: true));
        Assert.False(new DifficultyLevel("hard", new Dictionary<string, float>(), contestKnockedOut: true).IsNeutral);
    }

    // ---------------- T17 (E3-3): consciousness ----------------

    [Theory]
    [InlineData("hard")]
    [InlineData("extreme")]
    public void The_struggle_neither_shortens_nor_lengthens_the_knock_out_and_waking_up_changes_nothing_in_it(string level)
    {
        // The twin lies untouched; the other struggles all along (nobody wins: no step).
        var scene = new Scene(level, knockedOut: 2.6f, floor: s => { s.Struggle.AttackerStep = s.Struggle.DefenderStep = 0f; s.Ai.Jitter = 0f; });
        GameWorld alone = Create(Room("none", ("thug", new Vector2(5f, 0f), "none")), level);
        Actor twin = alone.Actors[1];
        KnockOut(alone, twin, 2.6f);
        alone.Step(Dt, default);
        var presses = new List<float>();
        float woke = 0f, twinWoke = 0f, gauge = 0f;
        for (int i = 0; i < 120 * 5; i++)
        {
            int counted = scene.State.Counted;
            Step(scene.World);
            alone.Step(Dt, default);
            if (scene.State.Counted > counted) presses.Add(scene.World.Time);
            if (woke == 0f) Assert.Equal(alone.Ground!.StateOf(twin).KnockedOutLeft, scene.State.KnockedOutLeft);
            // Out of a struggle, a knocked-out enemy does nothing.
            if (twinWoke == 0f) Assert.Equal((0, ActorState.KnockedDown, Vector2.Zero), (alone.Ground!.StateOf(twin).Counted, twin.State, twin.MoveIntent));
            if (twinWoke == 0f && alone.Events.OfType<ActorCameTo>().Any()) twinWoke = alone.Time;
            if (woke == 0f && scene.Last<ActorCameTo>() is not null)
            {
                woke = scene.World.Time;
                gauge = scene.Struggle!.Gauge;
            }
        }

        Assert.Equal(twinWoke, woke);
        Assert.InRange(woke, 2.6f - 0.01f, 2.6f + 0.02f);
        Assert.NotNull(scene.Struggle);
        Assert.Single(scene.World.Events.OfType<StruggleStarted>());
        Assert.Equal(gauge, scene.Struggle!.Gauge);
        // First press after the reaction on the floor (0.3 s, frozen), then one every 0.4 s, across the wake-up too.
        Assert.InRange(presses[0], 0.2f + 0.3f - 0.01f, 0.2f + 0.3f + 0.03f); // 0.2 s: the player gets into position
        Assert.Contains(presses, t => t < woke);
        Assert.Contains(presses, t => t > woke);
        for (int i = 1; i < presses.Count; i++) Assert.InRange(presses[i] - presses[i - 1], 0.4f - 0.01f, 0.4f + 0.01f);
    }

    [Fact]
    public void In_normal_an_enemy_that_wakes_up_before_the_last_blow_struggles_as_before()
    {
        foreach (string? level in new[] { null, "normal" })
        {
            var scene = new Scene(level, knockedOut: 0.25f, floor: Struggles);
            Struggle struggle = scene.Begin();
            Assert.True(scene.State.Conscious);
            Assert.True(struggle.StartGauge >= 0.3f);
        }
    }

    // ---------------- T18 (E3-3, E3-5): the enemy wins ----------------

    [Theory]
    [InlineData("hard", GroundSettings.Lateral, CounterSettings.KneelName, 3f)]
    [InlineData("hard", GroundSettings.Mounted, CounterSettings.ProjectionName, 2f)]
    [InlineData("extreme", GroundSettings.Lateral, CounterSettings.KneelName, 3f)]
    [InlineData("extreme", GroundSettings.Mounted, CounterSettings.ProjectionName, 2f)]
    public void An_enemy_that_wins_knocked_out_counters_stays_knocked_out_to_the_end_then_gets_up_by_one_press(string level, string position, string counter, float seconds)
    {
        // The reversal is asked for everywhere: it must be declined for the knocked-out one.
        var scene = new Scene(level, knockedOut: 3f, position: position, floor: s => s.Counters.Leg.Chance = 0f, reversal: ReversalSettings.Contextual);
        scene.Begin();
        float began = scene.World.Time;
        scene.Until(() => scene.Struggle is null);
        Assert.Equal(StruggleOutcome.DefenderBrokeFree, scene.Last<StruggleEnded>()!.Outcome);
        Assert.True(scene.World.Time - began >= 0.3f);
        Assert.Equal(counter, scene.Last<CounterAttack>()!.Kind);
        Assert.Equal(seconds, scene.World.Player.Ground!.CounterSeconds);
        Assert.Empty(scene.World.Events.OfType<Reversed>());
        // Astride the reversal is wanted and declined (wrong position first when lateral).
        Assert.Equal(position == GroundSettings.Mounted ? GroundSystem.BlockUnconscious : GroundSystem.BlockPosition, scene.Last<ReversalDeclined>()!.Reason);

        // Still knocked out, on the floor, doing nothing, for exactly what was left.
        Assert.False(scene.State.Conscious);
        Assert.InRange(scene.State.KnockedOutLeft - (3f - scene.World.Time), -0.01f, 0.01f);
        int counted = scene.State.Counted;
        while (scene.Last<ActorCameTo>() is null)
        {
            Assert.Equal(ActorState.KnockedDown, scene.Enemy.State);
            Assert.Equal(counted, scene.State.Counted);
            Step(scene.World);
        }

        Assert.InRange(scene.World.Time, 3f - 0.01f, 3f + 0.02f);
        // Then 0.25 s of delay, 0.3 s of reaction, one press, 0.1 s to stand: 0.65 s.
        float awake = scene.World.Time;
        scene.Until(() => scene.Enemy.State == ActorState.Active, limit: 2f);
        Assert.Equal(counted + 1, scene.State.Counted);
        Assert.InRange(scene.World.Time - awake, 0.63f, 0.68f);
    }

    [Fact]
    public void After_its_victory_the_player_may_try_again_and_the_enemy_contests_again_from_a_new_gauge()
    {
        var scene = new Scene("hard", knockedOut: 9f, floor: s => s.Counters.Leg.Chance = 0f);
        scene.Begin();
        scene.Until(() => scene.Struggle is null);
        float freed = scene.World.Time;
        // On its knees 3 s, then the usual half second before a new attempt; no immunity after that.
        while (scene.World.Player.State != ActorState.Executing && scene.World.Time - freed < 6f)
            scene.World.Step(Dt, new PlayerCommands
            {
                InteractPressed = (int)(scene.World.Time / Dt) % 10 == 0, AimTarget = scene.Enemy.Position,
                Move = scene.World.Player.State == ActorState.Active && Vector2.Distance(scene.World.Player.Position, scene.Enemy.Position) > 24f
                    ? Vector2.Normalize(scene.Enemy.Position - scene.World.Player.Position) : Vector2.Zero,
            });
        Assert.InRange(scene.World.Time - freed, 3.5f - 0.02f, 4.5f);
        Assert.False(scene.State.Conscious);
        Assert.Equal(0.3f, scene.Begin().StartGauge);
    }

    // ---------------- T19 (E3-3): interruptions ----------------

    [Fact]
    public void Letting_go_leaves_the_rest_of_the_knock_out_and_the_full_effort()
    {
        var scene = new Scene("hard", knockedOut: 3f);
        scene.Begin();
        Step(scene.World, letGo: true);
        Assert.Equal(StruggleOutcome.AttackerLetGo, scene.Last<StruggleEnded>()!.Outcome);
        Assert.Equal(ActorState.KnockedDown, scene.Enemy.State);
        Assert.InRange(scene.State.KnockedOutLeft - (3f - scene.World.Time), -0.01f, 0.01f);
        Assert.Equal(3f, scene.State.EffortNeeded);
        scene.Until(() => scene.Last<ActorCameTo>() is not null);
        Assert.InRange(scene.World.Time, 2.99f, 3.02f);
    }

    [Theory]
    [InlineData("stunned")]
    [InlineData("floored")]
    [InlineData("knocked out")]
    [InlineData("killed")]
    public void A_player_taken_out_of_the_struggle_leaves_the_enemy_with_the_rest_of_its_knock_out(string what)
    {
        var scene = new Scene("extreme", knockedOut: 3f);
        scene.Begin();
        Actor player = scene.World.Player;
        switch (what)
        {
            case "stunned": player.Stun(1f); break;
            case "floored": scene.World.Combat.ApplyHit(player, new Hit(0f, "thrown", true, 1f, Vector2.UnitX, 0f, null, HitMethod.Thrown)); break;
            case "knocked out": KnockOut(scene.World, player, 1f); break;
            default: scene.World.Combat.ApplyHit(player, new Hit(500f, "bullet", false, 0f, Vector2.UnitX, 0f, null, HitMethod.Firearm)); break;
        }

        Step(scene.World);
        Step(scene.World);
        Assert.Null(scene.Struggle);
        Assert.Equal(StruggleOutcome.Interrupted, scene.Last<StruggleEnded>()!.Outcome);
        Assert.Equal(ActorState.KnockedDown, scene.Enemy.State);
        Assert.InRange(scene.State.KnockedOutLeft - (3f - scene.World.Time), -0.01f, 0.01f);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("hard")]
    public void A_wound_that_neither_stuns_nor_floors_interrupts_nothing_whoever_is_hit(string? level)
    {
        // The rule of the engine at every level (here also without a difficulty, the enemy then conscious): a hit interrupts
        // the struggle only when it stuns, floors or kills.
        foreach (bool onPlayer in new[] { true, false })
        {
            var scene = new Scene("hard", knockedOut: 3f, third: ("a03e1_rival", Far, "none"));
            if (level is null) scene = new Scene(null, knockedOut: 0.1f, floor: Struggles, third: ("a03e1_rival", Far, "none"));
            Struggle struggle = scene.Begin();
            float left = scene.State.KnockedOutLeft;
            Actor hit = onPlayer ? scene.World.Player : scene.Enemy;
            hit.Health = 50f;
            scene.World.Combat.ApplyHit(hit, new Hit(20f, "bullet", false, 0f, Vector2.UnitX, 50f, scene.World.Actors[2], HitMethod.Firearm));
            Step(scene.World);
            Step(scene.World);
            Assert.True(hit.Health < 50f && hit.IsAlive);
            Assert.Same(struggle, scene.Struggle);
            Assert.InRange(scene.State.KnockedOutLeft - MathF.Max(0f, left - 2f * Dt), -0.001f, 0.001f);
        }
    }

    [Fact]
    public void A_third_party_kills_the_knocked_out_enemy_in_the_struggle_by_the_usual_rules()
    {
        var scene = new Scene("hard", third: ("thug", Far, "none"));
        scene.Begin();
        scene.World.Combat.ApplyHit(scene.Enemy, new Hit(100f, "bullet", false, 0f, Vector2.UnitX, 0f, scene.World.Actors[2], HitMethod.Firearm));
        Step(scene.World);
        Assert.False(scene.Enemy.IsAlive);
        Assert.Null(scene.Struggle);
        Assert.NotEqual(ActorState.Executing, scene.World.Player.State);
    }

    [Theory]
    [InlineData("normal", false)]
    [InlineData("hard", true)]
    public void A_rival_that_executes_a_knocked_out_enemy_meets_the_same_rule(string level, bool contests)
    {
        GameWorld world = Create(Room("none", ("thug", new Vector2(4f, 0f), "none"), ("a03e1_rival", new Vector2(4.7f, 0.3f), "none")), level);
        Actor thug = world.Actors[1], rival = world.Actors[2];
        KnockOut(world, thug, 3f);
        Assert.True(world.Combat.TryExecute(rival));
        for (int i = 0; i < 60; i++) world.Step(Dt, default);
        Assert.Equal(contests, world.Events.OfType<StruggleStarted>().Any(s => s.Defender == thug));
    }

    // ---------------- T6: the camera D ----------------

    [Fact]
    public void D_admits_each_gunman_from_its_own_reach_at_every_level_and_under_every_modifier()
    {
        foreach (ModifierDefinition? modifier in Pack.Definitions.Modifiers.Values.Prepend(null))
            foreach (string level in AllLevels)
                foreach (string scene in new[] { "a02_hall", "i01_combinee" })
                {
                    GameWorld world = Create(Pack.Levels[scene], level, modifier: modifier);
                    foreach (Actor gunman in world.Actors.Where(a => !a.IsPlayer && a.Weapon is { Definition.IsFirearm: true }))
                    {
                        // T6a: min(weapon, vision used) + radius of the player; the level only shortens it, in Easy.
                        float vision = gunman.Definition.Ai.VisionRange * (level == "easy" ? 0.85f : 1f) * (modifier?.EnemyVision ?? 1f);
                        Assert.Equal(MathF.Min(gunman.Weapon!.Definition.Range, vision) + world.Player.Radius, world.Fairness!.Threats.ReachOf(gunman), 2);
                    }
                }
    }

    [Theory]
    [MemberData(nameof(Levels))]
    public void No_enemy_shoots_from_farther_than_the_reach_D_admits(string level)
    {
        // T6b: the player walks to the gunmen one after the other; every shot, the shooters already alerted included.
        int shots = 0;
        foreach (string scene in new[] { "a02_hall", "a02_hall_crowd", "a02_opposed" })
            for (int seed = 1; seed <= 3; seed++)
            {
                GameWorld world = Create(Pack.Levels[scene], level, seed);
                world.Player.Health = 1e6f;
                for (int i = 0; i < 120 * 12; i++)
                {
                    float t = i * Dt;
                    Vector2 at = world.Player.Position;
                    Actor? next = world.Actors.Where(a => !a.IsPlayer && a.IsAlive).OrderBy(a => Vector2.DistanceSquared(a.Position, at)).Skip((int)(t / 3f) % 3).FirstOrDefault();
                    // The reach before the step: a shooter killed in the same step has dropped its gun.
                    Dictionary<Actor, float> reach = world.Actors.Where(a => !a.IsPlayer).ToDictionary(a => a, world.Fairness!.Threats.ReachOf);
                    world.Step(Dt, new PlayerCommands { Move = next is null ? Vector2.Zero : Vector2.Normalize(next.Position - at), AimTarget = at + Vector2.UnitX * 50f });
                    foreach (ShotFired shot in world.Events.OfType<ShotFired>().Where(s => !s.Shooter.IsPlayer))
                    {
                        shots++;
                        float distance = Vector2.Distance(shot.Shooter.Position, world.Player.Position);
                        Assert.True(distance <= reach[shot.Shooter] + 4f, $"{scene} seed {seed} at {t:F2} s: {distance:F1} > {reach[shot.Shooter]:F1}");
                    }

                    world.ClearEvents();
                }
            }

        Assert.True(shots > 10, $"{shots} shots");
    }

    [Theory]
    [InlineData(null, false, true)]
    [InlineData("easy", false, true)]
    [InlineData(null, true, false)]
    [InlineData("easy", true, false)]
    public void T6c_a_guard_at_350_units_is_admitted_or_not_by_the_vision_it_uses(string? level, bool shadow, bool admitted)
    {
        // Vision 430: 430, 365.5 (Easy), 258 (Shadow), 219 (both); admitted within that + 10. Never a shot when it is not.
        LevelDefinition hall = Action02Support.Hall(Pack, 40);
        hall.Player.Position = new Vector2(19.5f, 19.5f);
        hall.Player.WeaponId = LevelBuilder.NoWeapon;
        hall.Actors.Add(Action02Support.Guard("tireur", new Vector2(19.5f + 350f / 32f, 19.5f), 180f, "pistol"));
        GameWorld world = Create(hall, level, modifier: shadow ? Pack.Definitions.Modifiers.Values.Single(m => m.EnemyVision == 0.6f) : null);
        Actor guard = world.Actors[1];
        Assert.Equal(admitted, Vector2.Distance(guard.Position, world.Player.Position) <= world.Fairness!.Threats.ReachOf(guard));
        for (int i = 0; i < 240; i++) world.Step(Dt, default);
        Assert.Equal(admitted, world.Events.OfType<ShotFired>().Any(s => s.Shooter == guard));
    }

    // ---------------- Perception in the scene of the pack ----------------

    [Theory]
    [InlineData("easy", 0)]
    [InlineData("normal", 2)]
    [InlineData("hard", 3)]
    [InlineData("extreme", 4)]
    public void In_the_perception_scene_the_level_decides_who_notices_and_who_is_told(string level, int alerted)
    {
        GameWorld world = Create(Pack.Levels["a04_perception"], level);
        for (int i = 0; i < 12; i++) world.Step(Dt, default);
        Assert.Equal(alerted, world.Actors.Count(a => a.Brain?.State == AiState.Chase));
    }

    // ---------------- R1: why a04_perception does not show it, then one scene per perception lever ----------------

    [Theory]
    [InlineData("easy", 0f, 0, true)]
    [InlineData("easy", 32f, 1, false)]
    [InlineData("normal", 0f, 2, false)]
    [InlineData("hard", 0f, 3, false)]
    [InlineData("extreme", 0f, 4, false)]
    public void In_the_first_perception_scene_one_step_is_enough_in_Easy_and_the_player_dies_at_every_level_that_sees(string level, float step, int alerted, bool survives)
    {
        // The reservation of the reception (R1): the counts are right, but the player is dead before they can be read, and the
        // objective of the scene (reach the exit) makes the player walk, which is enough to be seen in Easy as well.
        GameWorld world = Create(Pack.Levels["a04_perception"], level);
        float start = world.Player.Position.X;
        HashSet<Actor> chasing = [];
        for (int i = 0; i < 120 * 8; i++)
        {
            world.Step(Dt, world.Player.Position.X < start + step ? new PlayerCommands { Move = Vector2.UnitX, AimTarget = world.Player.Position + Vector2.UnitX * 50f } : default);
            chasing.UnionWith(world.Actors.Where(a => a.Brain?.State == AiState.Chase));
        }

        Assert.Equal(alerted, chasing.Count);
        Assert.Equal(survives, world.Player.IsAlive);
    }

    [Fact]
    public void With_the_modifier_Shadow_the_first_perception_scene_is_the_same_at_every_level()
    {
        // A modifier saved from the menu also applies to --level: sight x0.6 = 240 at most, and the lookout is 371 away.
        ModifierDefinition shadow = Pack.Definitions.Modifiers["shadow"];
        foreach (string level in AllLevels)
        {
            GameWorld world = Create(Pack.Levels["a04_perception"], level, modifier: shadow);
            for (int i = 0; i < 120 * 8; i++) world.Step(Dt, default);
            Assert.All(world.Actors.Where(a => !a.IsPlayer), a => Assert.NotEqual(AiState.Chase, a.Brain!.State));
        }
    }

    /// <summary>The enemies that left their post, by their names in the scene, after five seconds of play.</summary>
    private static string[] WhoComes(string scene, DifficultyLevel level)
    {
        GameWorld world = DifficultySelection.CreateWorld(Pack.Levels[scene], Pack.Definitions, 1, null, level);
        Dictionary<Actor, Vector2> posts = world.Actors.Where(a => !a.IsPlayer).ToDictionary(a => a, a => a.Position);
        for (int i = 0; i < 120 * 5; i++)
        {
            PlayerCommands commands = default;
            if (scene == "a04_bruit" && i >= 60)
            {
                // Nobody notices the player as long as the window is whole; then it is punched, from where the player stands.
                if (i == 60) Assert.All(posts, p => Assert.Equal(p.Value, p.Key.Position));
                commands = new PlayerCommands { AimTarget = world.Player.Position - Vector2.UnitX * 20f, AttackPressed = i % 30 == 0 };
            }

            world.Step(Dt, commands);
        }

        // The crates keep everybody out of reach: the count can be read for as long as wanted.
        Assert.True(world.Player is { IsAlive: true, IsDown: false, Health: >= 100f });
        Assert.All(posts.Keys, a => Assert.True(Vector2.Distance(a.Position, world.Player.Position) > 40f));
        // Whoever comes is hunting or looking at the place of the noise; whoever does not has seen and heard nothing.
        bool Left(Actor a) => Vector2.Distance(a.Position, posts[a]) > 60f;
        Assert.All(posts.Keys, a => Assert.Equal(Left(a) ? AiState.Chase : AiState.Patrol, a.Brain!.State));
        return [.. posts.Keys.Where(Left).Select(a => a.LevelId!)];
    }

    [Theory]
    [InlineData("a04_portee", DifficultyKeys.VisionRange, 1, 3, 3, 3)]
    [InlineData("a04_angle", DifficultyKeys.VisionAngle, 1, 2, 3, 4)]
    [InlineData("a04_bruit", DifficultyKeys.Hearing, 1, 2, 3, 4)]
    [InlineData("a04_alerte", DifficultyKeys.AlertAllies, 2, 3, 4, 5)]
    public void Each_perception_scene_shows_one_lever_and_only_that_one(string scene, string lever, params int[] expected)
    {
        string[] normal = WhoComes(scene, Pack.Difficulty!.Normal);
        for (int i = 0; i < AllLevels.Length; i++)
        {
            DifficultyLevel level = Pack.Difficulty.Level(AllLevels[i])!;
            string[] came = WhoComes(scene, level);
            Assert.Equal(expected[i], came.Length);
            // The lever alone gives the same enemies; the level without it plays as Normal.
            Assert.Equal(came, WhoComes(scene, new DifficultyLevel(level.Name, level.Enemies.Where(e => e.Key == lever).ToDictionary())));
            Assert.Equal(normal, WhoComes(scene, new DifficultyLevel(level.Name, level.Enemies.Where(e => e.Key != lever).ToDictionary())));
        }
    }

    [Theory]
    [InlineData("easy", 62f)]
    [InlineData("normal", 68f)]
    [InlineData("hard", 74f)]
    [InlineData("extreme", 82f)]
    public void The_side_view_widens_with_the_level(string level, float blind)
    {
        // Half angle of a thug: 58.5, 65, 71.5, 78 degrees; seen just inside, not just outside.
        GameWorld world = Create(Room("none", ("thug", new Vector2(5f, 0f), "none")), level);
        Actor thug = world.Actors[1];
        thug.Facing = MathF.PI + blind * MathF.PI / 180f;
        Assert.False(thug.Brain!.CanSee(world.Player));
        thug.Facing = MathF.PI + (blind - 5f) * MathF.PI / 180f;
        Assert.True(thug.Brain.CanSee(world.Player));
    }

    [Theory]
    [InlineData("normal", false)]
    [InlineData("hard", true)]
    public void In_the_door_scene_the_enemy_behind_the_door_is_knocked_out_and_the_level_decides_the_rest(string level, bool contests)
    {
        GameWorld world = Create(Pack.Levels["a04_assomme"], level);
        Actor first = world.Actors[1];
        for (int i = 0; i < 120 * 4 && first.State != ActorState.KnockedDown; i++) world.Step(Dt, new PlayerCommands { Move = Vector2.UnitX, Run = true, AimTarget = first.Position });
        Assert.Equal(ActorState.KnockedDown, first.State);
        Assert.False(world.Ground!.StateOf(first).Conscious);
        for (int i = 0; i < 120 * 2 && first.IsAlive && world.Ground.StruggleOf(first) is null; i++)
        {
            bool near = world.Player.State == ActorState.Executing;
            world.Step(Dt, new PlayerCommands
            {
                Move = near ? Vector2.Zero : Vector2.Normalize(first.Position - world.Player.Position), AimTarget = first.Position,
                InteractPressed = !near && i % 10 == 0, StrugglePressed = near && i % 12 == 0,
            });
        }

        Assert.Equal(contests, world.Ground.StruggleOf(first) is not null);
        Assert.Equal(contests, first.IsAlive);
    }

    // ---------------- T7: the engine is the same for both sides ----------------

    [Fact]
    public void With_the_same_effective_values_the_player_and_the_enemy_break_free_alike()
    {
        // The enemy's own values divided by the coefficients of Extreme: both sides are at 1 in the struggle. Same scripted presses.
        static (StruggleOutcome Outcome, float Seconds) Duel(bool playerDefends, float defenderRate)
        {
            GameWorld world = Create(Room("none", ("thug", Contact, "none")), "extreme", floor: s =>
                s.Actors["thug"] = new ActorGroundSettings { Strength = 1f / 1.1f, Resistance = 1f / 1.05f, PressRate = 0f });
            GroundSystem ground = world.Ground!;
            ground.PreferOverride = GroundSettings.Lateral;
            Actor thug = world.Actors[1], defender = playerDefends ? world.Player : thug, attacker = playerDefends ? thug : world.Player;
            Assert.Equal(1f, ground.ValuesOf(thug).Attack, 5);
            world.Combat.ApplyHit(defender, new Hit(0f, "thrown", true, 2f, Vector2.UnitX, 0f, null, HitMethod.Thrown));
            if (playerDefends) Assert.True(world.Combat.TryExecute(thug));
            else world.Step(Dt, new PlayerCommands { InteractPressed = true, AimTarget = thug.Position });
            while (ground.StruggleOf(defender) is null) { world.Step(Dt, default); Assert.True(world.Time < 60f); }
            float start = world.Time, d = 1f, a = 1f;
            while (ground.StruggleOf(defender) is not null && world.Time - start < 30f)
            {
                if (d >= 1f - 1e-4f) { ground.Press(defender); d -= 1f; }
                if (a >= 1f - 1e-4f) { ground.Press(attacker); a -= 1f; }
                world.Step(Dt, default);
                d += defenderRate * Dt;
                a += 2f * Dt;
            }

            return (world.Events.OfType<StruggleEnded>().Last().Outcome, world.Time - start);
        }

        foreach (float rate in new[] { 1f, 3f, 5f, 8f })
        {
            var player = Duel(true, rate);
            var enemy = Duel(false, rate);
            Assert.Equal(player.Outcome, enemy.Outcome);
            Assert.InRange(enemy.Seconds - player.Seconds, -Dt * 1.5f, Dt * 1.5f);
        }
    }

    // ---------------- T27: the layer of the future styles (ACTION-05), tests only ----------------

    private static readonly CombatStyle Wrestler = new("test-wrestling", new Dictionary<string, float> { [CombatStyle.Strength] = 1.3f, [CombatStyle.Resistance] = 1.2f });
    private static readonly CombatStyle Escaper = new("test-escape", new Dictionary<string, float> { [CombatStyle.Escape] = 1.5f });
    private static readonly CombatStyle Neutral = new("test-neutral", new Dictionary<string, float> { [CombatStyle.Strength] = 1f });

    [Fact]
    public void Nothing_in_the_game_gives_a_style()
    {
        Assert.Null(Pack.Definitions.StyleOf);
        Assert.Null(Action04Support.Shipped().Definitions.StyleOf);
        Assert.Null(typeof(DefinitionSet).GetProperty("StyleOf")); // not public: out of reach of the game and the packs
    }

    [Fact]
    public void A_style_acts_on_the_player_as_on_an_enemy_before_the_difficulty_and_on_what_it_names_only()
    {
        LevelDefinition room = Room("none", ("thug", Contact, "none"));
        foreach (string level in AllLevels)
        {
            GameWorld plain = Create(room, level), player = Create(room, level, styles: a => a.IsPlayer ? Wrestler : null),
                enemy = Create(room, level, styles: a => a.IsPlayer ? null : Wrestler), escaper = Create(room, level, styles: _ => Escaper);
            DifficultyLevel difficulty = Pack.Difficulty!.Level(level)!;
            ActorGroundValues own = plain.Ground!.OwnValuesOf(plain.Actors[1]);

            // The player: the style alone, never the difficulty; the enemy beside it is the plain one.
            Assert.Equal(1.3f, player.Ground!.ValuesOf(player.Player).Attack, 5);
            Assert.Equal(1.2f, player.Ground.ValuesOf(player.Player).Resistance, 5);
            Assert.Equal(player.Ground.OwnValuesOf(player.Player), player.Ground.ValuesOf(player.Player));
            Assert.Null(player.Player.Tuning);
            Assert.Equal(plain.Ground.ValuesOf(plain.Actors[1]), player.Ground.ValuesOf(player.Actors[1]));

            // The enemy: style × difficulty in the struggle, the style alone elsewhere (getting up, knock-out condition).
            ActorGroundValues styled = enemy.Ground!.ValuesOf(enemy.Actors[1]);
            Assert.Equal(1.3f * difficulty.Coefficient(DifficultyKeys.Strength), styled.Escape, 4);
            Assert.Equal(1.2f * difficulty.Coefficient(DifficultyKeys.Resistance), styled.Resistance, 4);
            Assert.Equal(1.3f, enemy.Ground.OwnValuesOf(enemy.Actors[1]).Strength, 5);
            Assert.Equal(own.PressRate, enemy.Ground.OwnValuesOf(enemy.Actors[1]).PressRate);
            Assert.Equal(plain.Ground.ValuesOf(plain.Player), enemy.Ground.ValuesOf(enemy.Player));

            // Breaking free better does not make anybody finish better, nor stronger.
            ActorGroundValues free = escaper.Ground!.ValuesOf(escaper.Player);
            Assert.Equal((1f, 1f, 1.5f), (free.Strength, free.Attack, free.Escape));
        }
    }

    [Fact]
    public void Attack_and_escape_are_read_by_their_own_side_of_the_struggle()
    {
        foreach (bool attack in new[] { false, true })
        {
            var style = new CombatStyle("test-side", new Dictionary<string, float> { [attack ? CombatStyle.Attack : CombatStyle.Escape] = 1.5f });
            (float Attacker, float Defender) Steps(Func<Actor, CombatStyle?>? styles)
            {
                GameWorld world = Create(Room("none", ("thug", Contact, "none")), "normal", floor: Struggles, styles: styles);
                Actor thug = world.Actors[1];
                world.Combat.ApplyHit(thug, new Hit(0f, "thrown", true, 2f, Vector2.UnitX, 0f, null, HitMethod.Thrown));
                world.Step(Dt, new PlayerCommands { InteractPressed = true, AimTarget = thug.Position });
                while (world.Ground!.StruggleOf(thug) is null) { world.Step(Dt, default); Assert.True(world.Time < 60f); }
                Struggle struggle = world.Ground.StruggleOf(thug)!;
                return (world.Ground.AttackerStep(struggle), world.Ground.DefenderStep(struggle));
            }

            (float Attacker, float Defender) plain = Steps(null), styled = Steps(_ => style);
            Assert.Equal(plain.Attacker * (attack ? 1.5f : 1f), styled.Attacker, 5);
            Assert.Equal(plain.Defender * (attack ? 1f : 1.5f), styled.Defender, 5);
        }
    }

    [Fact]
    public void A_neutral_style_leaves_every_step_as_it_is()
    {
        foreach (string level in new[] { "normal", "extreme" })
        {
            int changed = 0;
            foreach (string scene in new[] { "i01_combinee", "a03e1_lateral" })
            {
                string Run(Func<Actor, CombatStyle?>? styles) =>
                    Action04IdentityTraceTests.Trace(Pack, Pack.Levels[scene], null, true, (l, _, seed, _) => Create(l, level, seed, styles: styles));
                Assert.Equal(Run(null), Run(_ => Neutral));
                if (Run(null) != Run(_ => Wrestler)) changed++;
            }

            // The scripted player may end a run without any struggle (it takes two punches to floor it).
            Assert.True(changed > 0, level);
        }
    }

    [Fact]
    public void A_style_refuses_what_is_not_a_positive_number_or_an_unknown_value()
    {
        Assert.Throws<ArgumentException>(() => new CombatStyle("x", new Dictionary<string, float> { ["combat.damage"] = 2f })); // never the damage
        Assert.Throws<ArgumentOutOfRangeException>(() => new CombatStyle("x", new Dictionary<string, float> { [CombatStyle.Strength] = 0f }));
        Assert.Throws<ArgumentOutOfRangeException>(() => new CombatStyle("x", new Dictionary<string, float> { [CombatStyle.Strength] = float.NaN }));
    }

    // ---------------- The log ----------------

    [Fact]
    public void The_log_says_what_the_level_changes_with_asked_and_used_when_a_bound_acts()
    {
        LevelDefinition room = Room("none", ("thug", Contact, "none"), ("thug", Far, "none"));
        Assert.Empty(DifficultySelection.Describe(Create(room, null)));
        Assert.Empty(DifficultySelection.Describe(Create(room, "normal")));
        string line = Assert.Single(DifficultySelection.Describe(Create(room, "hard")));
        Assert.StartsWith("thug x2: ", line);
        Assert.Contains("ground.pressRate 2 -> 2.5", line);
        Assert.Contains("contests knocked out", line);
        Assert.DoesNotContain("bounded", line);
        string bounded = Assert.Single(DifficultySelection.Describe(Create(room, "hard", floor: s => s.Actors["thug"] = new ActorGroundSettings { PressRate = 9f })));
        Assert.Contains("ground.pressRate 9 -> 10 (bounded, asked 11.25)", bounded);
    }
}
