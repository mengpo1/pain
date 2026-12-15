using System.Numerics;
using TopDown.Core.Definitions;
using TopDown.Core.Ground;
using TopDown.Core.World;
using static TopDown.Tests.Action03Support;
using static TopDown.Tests.TestContent;

namespace TopDown.Tests;

/// <summary>
/// Helpers of the ACTION-03/E1 tests (docs/review/action-03-e1): the E1 trial values on top of the E0 test settings
/// (silent AI, every press scripted), and a pair of attackers on one victim.
/// </summary>
internal static class Action03E1Support
{
    /// <summary>The E1 values of the pack (3 presses, 1 after a won struggle, net advantages 3/4/5/6, pairs, counters).</summary>
    public static void E1(GroundSettings s)
    {
        s.GetUp.Presses = 3f;
        s.GetUp.PressesAfterEscape = 1f;
        s.Positions[GroundSettings.Lateral] = new PositionSettings { Start = 0.3f, Attacker = 1f, Defender = 1f, PushSpeed = 260f, Stagger = 0.6f };
        s.Positions[GroundSettings.LateralHold] = new PositionSettings { Start = 0.4f, Attacker = 1f, Defender = 1f, PushSpeed = 220f, Stagger = 0.7f };
        s.Positions[GroundSettings.Mounted] = new PositionSettings { Start = 0.5f, Attacker = 1f, Defender = 1f, PushSpeed = 200f, Stagger = 0.9f };
        s.WeaponForce["default"] = 1f;
        s.WeaponForce["bat"] = 1.25f;
        s.Counters.Enabled = true;
        s.Counters.ByPosition["lateral"] = ["kneel", "projection", "push"];
        s.Counters.ByPosition["lateralHold"] = ["projection", "kneel", "push"];
        s.Counters.ByPosition["mounted"] = ["projection", "kneel", "push"];
        s.Counters.ByPosition["default"] = ["projection", "kneel", "push"];
        s.Counters.Leg.Chance = 0f;
        s.Duo.Enabled = true;
        s.Duo.Configurations["lateral"] = [DuoSettings.LateralPair, DuoSettings.HoldAndStrike, DuoSettings.DoubleHold];
        s.Duo.Configurations["mounted"] = [DuoSettings.HoldAndStrike, DuoSettings.DoubleHold];
        s.Duo.Configurations["default"] = [DuoSettings.HoldAndStrike, DuoSettings.LateralPair, DuoSettings.DoubleHold];
        s.Animations["duo.holder"] = ["struggle.hold"];
        s.Animations["counter.kneel"] = ["pain.kneel"];
    }

    public static DefinitionSet Definitions(Action<GroundSettings>? configure = null)
    {
        DefinitionSet set = Action03Support.Definitions(s =>
        {
            E1(s);
            configure?.Invoke(s);
        });
        var actors = (Dictionary<string, ActorDefinition>)set.Actors;
        // A character of another side, for an AI attacked by AI.
        actors["rival"] = new ActorDefinition { Id = "rival", Faction = "rival", Health = 100, Radius = 10, Ai = new AiDefinition { Behavior = AiBehavior.Dormant } };
        actors["dummy"].Wound = new WoundDefinition { CrawlSpeed = 30f };
        // Another kind of attacker of the same side, for pairs of unequal members.
        actors["heavy"] = new ActorDefinition { Id = "heavy", Faction = "enemy", Health = 100, Radius = 10, Ai = new AiDefinition { Behavior = AiBehavior.Dormant } };
        return set;
    }

    /// <summary>
    /// Two attackers on one victim. The victim (the player, or a dormant character of another side) lies conscious
    /// (or knocked out for <paramref name="knockedOut"/> s) facing +X; the first attacker engages, the second joins.
    /// </summary>
    internal sealed class Pair
    {
        public Pair(bool playerDefends = true, string? configuration = null, Action<GroundSettings>? configure = null,
            ExecutionAnimation first = ExecutionAnimation.Stomp, float knockedOut = 0f, string[]? map = null, Vector2? at = null,
            string? firstWeapon = "none", string? secondWeapon = "none", bool third = false, bool join = true,
            Vector2? firstAt = null, Vector2? secondAt = null, string attackers = "dummy", string? secondKind = null)
        {
            DefinitionSet set = Definitions(s =>
            {
                if (configuration is not null) s.Duo.Prefer = configuration;
                configure?.Invoke(s);
            });
            set.Weapons["unarmed"].Execution.Animations = [first];
            Vector2 c = at ?? new Vector2(7, 4);
            var actors = new List<LevelActor>
            {
                Enemy(attackers, (firstAt ?? new Vector2(c.X, c.Y - 0.8f)).X, (firstAt ?? new Vector2(c.X, c.Y - 0.8f)).Y, facing: 90f, weapon: firstWeapon),
                Enemy(secondKind ?? attackers, (secondAt ?? new Vector2(c.X, c.Y + 0.9f)).X, (secondAt ?? new Vector2(c.X, c.Y + 0.9f)).Y, facing: 270f, weapon: secondWeapon),
            };
            if (third) actors.Add(Enemy("dummy", c.X + 2.5f, c.Y, weapon: "none"));
            if (!playerDefends) actors.Add(Enemy("rival", c.X, c.Y));
            Vector2 player = playerDefends ? c : new Vector2(2, 2);
            World = TestContent.World(new LevelDefinitionBuilder(map ?? Room(16, 9), player).With([.. actors]).Build(), set);
            First = World.Actors[1];
            Second = World.Actors[2];
            Third = third ? World.Actors[3] : null;
            Defender = playerDefends ? World.Player : World.Actors[^1];
            Defender.Facing = 0f;
            if (knockedOut > 0f) Floor(World, Defender, HitMethod.Door, "door", knockedOut);
            else Floor(World, Defender, HitMethod.Thrown, "thrown");
            Defender.Velocity = Vector2.Zero;
            Assert.True(World.Combat.TryExecute(First));
            if (join) Assert.True(World.Combat.TryExecute(Second), "the second attacker joins");
        }

        public GameWorld World { get; }
        public Actor First { get; }
        public Actor Second { get; }
        public Actor? Third { get; }
        public Actor Defender { get; }
        public GroundSystem Ground => World.Ground!;
        public Duo? Duo => Ground.DuoOf(Defender);
        public Struggle? Struggle => Ground.StruggleOf(Defender);

        /// <summary>Lets the attackers get into position: the struggle exists afterwards (conscious victim).</summary>
        public Struggle Begin()
        {
            for (int i = 0; i < 60 && Struggle is null; i++) World.Step(Dt, default);
            return Assert.IsType<Struggle>(Struggle);
        }

        /// <summary>
        /// Everybody presses at its own rate until the struggle ends (or <paramref name="until"/>). The AI members
        /// are pressed for by the test; the player presses its key. Returns the time spent.
        /// </summary>
        public float Fight(float firstRate, float secondRate, float defenderRate, float seconds = 30f, Func<bool>? until = null)
        {
            bool contested = Struggle is not null;
            int steps = (int)MathF.Round(seconds / Dt);
            float a = 1f, b = 1f, d = 1f;
            for (int i = 0; i < steps; i++)
            {
                if ((contested && Struggle is null) || until?.Invoke() == true) return i * Dt;
                var commands = new PlayerCommands();
                if (Tick(ref a, firstRate)) Ground.Press(First);
                if (Tick(ref b, secondRate)) Ground.Press(Second);
                if (Tick(ref d, defenderRate))
                {
                    if (Defender.IsPlayer) commands.StrugglePressed = true;
                    else Ground.Press(Defender);
                }

                World.Step(Dt, commands);
            }

            return steps * Dt;
        }

        private static bool Tick(ref float accumulator, float rate)
        {
            bool press = rate > 0f && accumulator >= 1f - 1e-4f;
            if (press) accumulator -= 1f;
            accumulator += rate * Dt;
            return press;
        }

        public StruggleOutcome? Outcome => World.Events.OfType<StruggleEnded>().LastOrDefault()?.Outcome;

        /// <summary>No reservation, pair or struggle points at somebody who is not in it any more.</summary>
        public void AssertConsistent() => Action03E1Support.AssertConsistent(World);
    }

    /// <summary>
    /// Every victim's executioner executes it, every pair link goes both ways and belongs to a live pair, every struggle
    /// is the one of its pair: no orphan lock.
    /// </summary>
    public static void AssertConsistent(GameWorld world)
    {
        foreach (Actor actor in world.Actors)
        {
            if (actor.Executioner is { } executioner)
            {
                Assert.Equal(ActorState.BeingExecuted, actor.State);
                Assert.Equal(ActorState.Executing, executioner.State);
                Assert.Same(actor, executioner.ExecutionTarget);
            }

            if (actor.State == ActorState.BeingExecuted) Assert.NotNull(actor.Executioner);
            if (actor.ExecutionPartner is { } partner)
            {
                Assert.Same(actor, partner.ExecutionPartner);
                Assert.Equal(ActorState.Executing, actor.State);
                Assert.NotNull(world.Ground?.DuoOf(actor));
            }
        }

        if (world.Ground is not { } ground) return;
        foreach (Duo duo in ground.Duos)
        {
            Assert.Same(duo.Leader, duo.Victim.Executioner);
            Assert.Same(duo.Assistant, duo.Leader.ExecutionPartner);
        }

        foreach (Struggle struggle in ground.Struggles)
        {
            Assert.Same(struggle.Attacker, struggle.Defender.Executioner);
            Assert.Same(ground.DuoOf(struggle.Defender)?.Assistant, struggle.Assistant);
        }
    }
}
