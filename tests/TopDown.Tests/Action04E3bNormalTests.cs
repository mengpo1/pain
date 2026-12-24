using System.Collections.Concurrent;
using System.Numerics;
using TopDown.Content;
using TopDown.Core.Definitions;
using TopDown.Core.World;

namespace TopDown.Tests;

/// <summary>
/// ACTION-04/E3b R1 and R2: Normal is no longer the base in every run, because the owner asked for it. Each run of T1 (chain and
/// pack action04, every level and modifier) is played twice side by side, with the asked changes and without. The first step where
/// anything differs must be one where a change acted. Without them, Action04IdentityTraceTests holds every run to the base.
/// </summary>
public class Action04E3bNormalTests
{
    private const float Dt = 1f / 60f;

    /// <summary>The script of T1, step <paramref name="i"/>.</summary>
    private static PlayerCommands Script(GameWorld world, int i)
    {
        float t = i * Dt;
        return new PlayerCommands
        {
            Move = new Vector2(MathF.Cos(t * 0.7f), MathF.Sin(t * 0.5f)),
            AimTarget = world.Player.Position + new Vector2(MathF.Cos(t), MathF.Sin(t)) * 100f,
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
                || x.StateTimer != y.StateTimer || x.Weapon?.Definition.Id != y.Weapon?.Definition.Id) return false;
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
            a.Step(Dt, Script(a, i));
            b.Step(Dt, Script(b, i));
            if (Same(a, b)) continue;
            if (a.Events.OfType<ActorHit>().Any(h => h is { Method: HitMethod.Melee, DamageType: StrikeValues.PunchType } && h.Target.PunchSpeedKept < 1f)) return "punch";
            if (a.Events.OfType<ActorKilled>().Any(k => k.Method == HitMethod.Execution && a.Ground!.Settings.DiesWhenMounted(k.Victim.Definition.Id)
                && k.Killer is { } by && ExecutionPose.IsAstride(by.ExecutionAnimation))) return "mount";
            return "?";
        }

        return null;
    }

    [Fact]
    public void In_Normal_the_first_difference_of_every_run_is_an_asked_change()
    {
        ContentDatabase with = Action04Support.Chain(withAction04: true), without = Action04Support.Chain(withAction04: true);
        without.Definitions.Punches!.SpeedKept = null;
        without.Definitions.Ground!.Actors["dog"].DiesWhenMounted = null;
        var modifiers = with.Definitions.Modifiers.Values.Select(m => (m.Id, (ModifierDefinition?)m)).Prepend(("none", null));
        string[] levels = [.. Action04Support.Chain(withAction04: false).Levels.Keys.Order(StringComparer.Ordinal)];
        var runs = (from m in modifiers from l in levels from sturdy in new[] { false, true } select (Modifier: m, Level: l, Sturdy: sturdy)).ToList();
        Assert.Equal(408, runs.Count);
        var found = new ConcurrentDictionary<string, string>();
        Parallel.ForEach(runs, run =>
        {
            if (FirstDifference(with, without, run.Level, run.Modifier.Item2, run.Sturdy) is { } cause)
                found[$"{run.Modifier.Item1}/{run.Level}{(run.Sturdy ? "/sturdy" : "")}"] = cause;
        });

        if (Environment.GetEnvironmentVariable("PAIN_PROBE_OUT") is { Length: > 0 } folder)
        {
            Directory.CreateDirectory(folder);
            File.WriteAllLines(Path.Combine(folder, "normal_premiers_ecarts.txt"),
                found.OrderBy(p => p.Key, StringComparer.Ordinal).Select(p => $"{p.Value,-6} {p.Key}").Prepend($"{found.Count} of {runs.Count} runs differ in Normal ({string.Join(", ", found.Values.GroupBy(v => v).Select(g => $"{g.Key} {g.Count()}"))}). First cause, run:"));
        }

        Assert.NotEmpty(found);
        Assert.DoesNotContain("?", found.Values);
    }
}
