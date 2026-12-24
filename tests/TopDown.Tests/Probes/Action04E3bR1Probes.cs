using System.Globalization;
using System.Numerics;
using System.Text;
using TopDown.Content;
using TopDown.Core.Definitions;
using TopDown.Core.World;
using TopDown.Desktop;

namespace TopDown.Tests.Probes;

/// <summary>
/// ACTION-04/E3b R1 (docs/review/action-04-e3b): what one real punch does to the run of an enemy. Inert in a normal test run
/// (PAIN_PROBE_OUT, as Action04E3bProbes). It runs unchanged on the first delivery (5a275f2): the brake is then absent and only
/// the variant "before" is written.
/// </summary>
public class Action04E3bR1Probes
{
    private const float Dt = 1f / 120f;
    private const int Seeds = 40;
    private static readonly Lazy<ContentDatabase> Loaded = new(() => Action04Support.Chain(withAction04: true));
    private static ContentDatabase Pack => Loaded.Value;

    private static readonly System.Reflection.PropertyInfo? Kept = typeof(PunchSettings).GetProperty("SpeedKept");

    private readonly record struct Contact(float Before, float After, float Advance, float Recoil, float Resume, float Reply);

    private static Contact? Measure(LevelDefinition scene, string level, int seed)
    {
        GameWorld world = DifficultySelection.CreateWorld(scene, Pack.Definitions, seed, null, Pack.Difficulty!.Level(level));
        Actor enemy = world.Actors[1], player = world.Player;
        while (world.Time < 6f)
        {
            float distance = Vector2.Distance(enemy.Position, player.Position);
            Vector2 before = enemy.Velocity;
            // In time for the blow (0.04 s after the press) to land at 21 to 27 units, whatever the speed of the enemy.
            float closing = Vector2.Dot(before, Vector2.Normalize(player.Position - enemy.Position)) * 0.05f;
            world.ClearEvents();
            world.Step(Dt, new PlayerCommands { AimTarget = enemy.Position, AttackPressed = distance <= 26.5f - seed % 6 + closing });
            if (player.IsDown) return null;
            if (world.Events.OfType<ActorHit>().FirstOrDefault(h => h.Target == enemy) is not { } hit) continue;

            Vector2 at = enemy.PreviousPosition, towards = -hit.Direction;
            float after = Vector2.Dot(enemy.Velocity, towards), advance = 0f, recoil = 0f, started = world.Time;
            float resume = float.NaN, reply = float.NaN;
            while (world.Time < started + 1.5f)
            {
                float along = Vector2.Dot(enemy.Position - at, towards);
                if (float.IsNaN(resume))
                {
                    advance = MathF.Max(advance, along);
                    recoil = MathF.Max(recoil, -along);
                    if (enemy.CanAct && (enemy.MoveIntent != Vector2.Zero || enemy.State == ActorState.Attacking)) resume = world.Time - started;
                }

                if (float.IsNaN(reply) && enemy.State == ActorState.Attacking) reply = world.Time - started;
                world.Step(Dt, new PlayerCommands { AimTarget = enemy.Position });
            }

            return new Contact(Vector2.Dot(before, towards), after, advance, recoil, resume, reply);
        }

        return null;
    }

    private static float Median(IEnumerable<float> values)
    {
        var list = values.Where(v => !float.IsNaN(v)).Order().ToList();
        return list.Count == 0 ? float.NaN : list[list.Count / 2];
    }

    [Fact]
    public void One_punch_on_the_run()
    {
        if (Environment.GetEnvironmentVariable("PAIN_PROBE_OUT") is not { Length: > 0 } folder) return;
        var text = new StringBuilder("R1. One real punch on an enemy that runs at the player (a04_poing), 40 seeds, medians. Units and units/s along the line of the punch.\n"
            + "before, after: speed towards the player just before the punch and at the end of the step of the punch. advance: how much closer it still comes.\n"
            + "recoil: how far it goes back. resumes, replies: seconds until it moves again, until its own blow starts (nan: not within 1.5 s).\n");
        PunchSettings punches = Pack.Definitions.Punches!;
        object? trial = Kept?.GetValue(punches);
        var variants = new List<(string Name, object? Kept, float Recoil)> { ("before R1", null, 0.5f) };
        System.Reflection.PropertyInfo? recoil = typeof(PunchSettings).GetProperty("Recoil");
        if (Kept is not null)
        {
            var stop = new Dictionary<string, float> { ["easy"] = 0f, ["normal"] = 0f, ["hard"] = 0f, ["extreme"] = 0f };
            variants.Add(("R1 trial values", trial, 0.5f));
            variants.Add(("full stop", stop, 0.5f));
            variants.Add(("stop, recoil x2", stop, 1f));
        }

        try
        {
            foreach (string enemy in new[] { "thug", "guard", "dog", "brute" })
            {
                foreach (string level in new[] { "easy", "normal", "hard", "extreme" })
                {
                    text.AppendLine($"\n{enemy}, {level}");
                    foreach ((string name, object? kept, float shove) in variants)
                    {
                        Kept?.SetValue(punches, kept);
                        recoil?.SetValue(punches, shove);
                        LevelDefinition scene = BodyWidthTests.Copy(Pack.Levels["a04_poing"]);
                        scene.Actors[0].Definition = enemy;
                        var hits = Enumerable.Range(1, Seeds).Select(s => Measure(scene, level, s)).OfType<Contact>().ToList();
                        text.AppendLine(string.Create(CultureInfo.InvariantCulture,
                            $"  {name,-16} {hits.Count,2} hits  before {Median(hits.Select(h => h.Before)),6:0}  after {Median(hits.Select(h => h.After)),6:0}  advance {Median(hits.Select(h => h.Advance)),5:0.00}  recoil {Median(hits.Select(h => h.Recoil)),5:0.00}  resumes {Median(hits.Select(h => h.Resume)):0.000}  replies {Median(hits.Select(h => h.Reply)):0.000}"));
                    }
                }
            }
        }
        finally
        {
            Kept?.SetValue(punches, trial);
            recoil?.SetValue(punches, 0.5f);
        }

        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, "r1_un_coup.txt"), text.ToString());
    }
}
