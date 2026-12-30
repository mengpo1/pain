using System.Collections.Concurrent;
using System.Numerics;
using TopDown.Content;
using TopDown.Core.Definitions;
using TopDown.Core.World;

namespace TopDown.Tests;

/// <summary>
/// ACTION-04/E3b R1 to R4: Normal is no longer the base in every run, because the owner asked for it. Each run of T1 (chain and
/// pack action04, every level and modifier) is played twice side by side, with the asked changes and without. The first step where
/// anything differs must be one where a change acted. Without them, Action04IdentityTraceTests holds every run to the base.
/// The same comparison is made at every level between the settings of R2 (2a8d286) and those of R3, then between R3 and R4.
/// </summary>
public class Action04E3bNormalTests
{
    private const float Dt = 1f / 60f;

    /// <summary>The script of T1, step <paramref name="i"/>. In double, then rounded: the same on every machine (anomaly #50).</summary>
    private static PlayerCommands Script(GameWorld world, int i)
    {
        float t = i * Dt;
        return new PlayerCommands
        {
            Move = new Vector2((float)Math.Cos(t * 0.7f), (float)Math.Sin(t * 0.5f)),
            AimTarget = world.Player.Position + new Vector2((float)Math.Cos(t), (float)Math.Sin(t)) * 100f,
            AttackPressed = i % 24 == 0, AttackHeld = (i / 60) % 2 == 0,
            InteractPressed = i % 180 == 5, PickupOrThrowPressed = i % 300 == 11, ReloadPressed = i % 400 == 13,
            StrugglePressed = i % 12 == 3,
        };
    }

    private static bool Same(GameWorld a, GameWorld b)
    {
        if (a.Outcome != b.Outcome || a.Actors.Count != b.Actors.Count || a.Events.Count != b.Events.Count) return false;
        for (int i = 0; i < a.Events.Count; i++) if (a.Events[i].GetType() != b.Events[i].GetType()) return false;
        for (int i = 0; i < a.Actors.Count; i++)
        {
            Actor x = a.Actors[i], y = b.Actors[i];
            if (x.Position != y.Position || x.Velocity != y.Velocity || x.Facing != y.Facing || x.Health != y.Health || x.State != y.State
                || x.StateTimer != y.StateTimer || x.AttackCooldown != y.AttackCooldown || x.Weapon?.Definition.Id != y.Weapon?.Definition.Id) return false;
        }

        return true;
    }

    /// <summary>Null: the two runs never differ. Else what acted on the step where they first do, or "?".</summary>
    private static string? FirstDifference(ContentDatabase with, ContentDatabase without, string level, ModifierDefinition? modifier, bool sturdy)
    {
        GameWorld a = GameWorld.Create(with.Levels[level], with.Definitions, seed: 7, modifier: modifier);
        GameWorld b = GameWorld.Create(without.Levels[level], without.Definitions, seed: 7, modifier: modifier);
        if (sturdy) a.Player.Health = b.Player.Health = 100000f;
        for (int i = 0; i < 60 * 30 && a.Outcome == WorldOutcome.Playing; i++)
        {
            a.ClearEvents();
            b.ClearEvents();
            bool alone = a.Player.ExecutesAlone;
            a.Step(Dt, Script(a, i));
            b.Step(Dt, Script(b, i));
            if (Same(a, b)) continue;
            var punched = a.Events.OfType<ActorHit>().Where(h => h is { Method: HitMethod.Melee, DamageType: StrikeValues.PunchType } && h.Target.PunchSpeedKept < 1f).ToList();
            if (punched.Any(h => h.Target.IsPlayer)) return "player punched";
            if (punched.Count > 0) return "enemy punched";
            if (a.Events.OfType<ActorKilled>().Any(k => k.Method == HitMethod.Execution && a.Ground!.Settings.DiesWhenMounted(k.Victim.Definition.Id)
                && k.Killer is { } by && ExecutionPose.IsAstride(by.ExecutionAnimation))) return "mount";
            if (alone || a.Player.ExecutesAlone) return "one press";
            return "?";
        }

        return null;
    }

    [Fact]
    public void In_Normal_the_first_difference_of_every_run_is_an_asked_change()
    {
        ContentDatabase with = Action04Support.Chain(withAction04: true), without = Action04Support.Chain(withAction04: true);
        without.Definitions.Punches!.SpeedKept = null;
        without.Definitions.Punches.Actors.Remove("player");
        without.Definitions.Ground!.Actors["dog"].DiesWhenMounted = null;
        without.Definitions.Ground.Struggle.SinglePress.Clear();
        string[] levels = [.. Action04Support.Chain(withAction04: false).Levels.Keys.Order(StringComparer.Ordinal)];
        Compare(with, without, levels, 408, "normal_premiers_ecarts", "Normal, the base with the asked changes and without");
    }

    [Theory]
    [InlineData("easy")]
    [InlineData("normal")]
    [InlineData("hard")]
    [InlineData("extreme")]
    public void From_R2_to_R3_the_first_difference_of_every_run_is_a_punch(string level)
    {
        ContentDatabase with = Action04Support.Chain(withAction04: true), without = Probes.Action04E3bR3Probes.AsR2(Action04Support.Chain(withAction04: true));
        // Set for the whole comparison: DifficultySelection.CreateWorld changes the shared definitions and cannot run in parallel.
        with.Definitions.Difficulty = with.Difficulty!.Level(level);
        without.Definitions.Difficulty = without.Difficulty!.Level(level);
        string[] levels = [.. with.Levels.Keys.Order(StringComparer.Ordinal)];
        // Every modifier when measuring (540 runs a level); none in the suite, for its length.
        bool all = Environment.GetEnvironmentVariable("PAIN_PROBE_OUT") is { Length: > 0 };
        Compare(with, without, levels, levels.Length * (all ? 12 : 2), $"r3_premiers_ecarts_{level}", $"{level}, R3 against R2", all);
    }

    [Theory]
    [InlineData("easy", true)]
    [InlineData("normal", true)]
    [InlineData("hard", false)]
    [InlineData("extreme", false)]
    public void From_R3_to_R4_the_first_difference_is_an_execution_of_one_press_and_nothing_differs_above_Normal(string level, bool concerned)
    {
        ContentDatabase with = Action04Support.Chain(withAction04: true), without = Action04Support.Chain(withAction04: true);
        without.Definitions.Ground!.Struggle.SinglePress.Clear();
        with.Definitions.Difficulty = with.Difficulty!.Level(level);
        without.Definitions.Difficulty = without.Difficulty!.Level(level);
        string[] levels = [.. with.Levels.Keys.Order(StringComparer.Ordinal)];
        bool all = Environment.GetEnvironmentVariable("PAIN_PROBE_OUT") is { Length: > 0 };
        var found = Compare(with, without, levels, levels.Length * (all ? 12 : 2), $"r4_premiers_ecarts_{level}", $"{level}, R4 against R3", all, some: concerned);
        Assert.All(found.Values, cause => Assert.Equal("one press", cause));
    }

    private static ConcurrentDictionary<string, string> Compare(ContentDatabase with, ContentDatabase without, string[] levels, int expected, string file, string title, bool allModifiers = true, bool some = true)
    {
        var modifiers = with.Definitions.Modifiers.Values.Where(_ => allModifiers).Select(m => (m.Id, (ModifierDefinition?)m)).Prepend(("none", null));
        var runs = (from m in modifiers from l in levels from sturdy in new[] { false, true } select (Modifier: m, Level: l, Sturdy: sturdy)).ToList();
        Assert.Equal(expected, runs.Count);
        var found = new ConcurrentDictionary<string, string>();
        Parallel.ForEach(runs, run =>
        {
            if (FirstDifference(with, without, run.Level, run.Modifier.Item2, run.Sturdy) is { } cause)
                found[$"{run.Modifier.Item1}/{run.Level}{(run.Sturdy ? "/sturdy" : "")}"] = cause;
        });

        if (Environment.GetEnvironmentVariable("PAIN_PROBE_OUT") is { Length: > 0 } folder)
        {
            Directory.CreateDirectory(folder);
            File.WriteAllLines(Path.Combine(folder, file + ".txt"),
                found.OrderBy(p => p.Key, StringComparer.Ordinal).Select(p => $"{p.Value,-15} {p.Key}").Prepend($"{found.Count} of {runs.Count} runs differ ({title}): {string.Join(", ", found.Values.GroupBy(v => v).Select(g => $"{g.Key} {g.Count()}"))}. First cause, run:"));
        }

        Assert.Equal(some, !found.IsEmpty);
        Assert.DoesNotContain("?", found.Values);
        return found;
    }
}
