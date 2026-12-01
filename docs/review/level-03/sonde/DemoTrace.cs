using System.Numerics;
using System.Text;
using TopDown.Content;
using TopDown.Core.Definitions;
using TopDown.Core.World;
using Xunit.Abstractions;

namespace TopDown.Tests;

/// <summary>LEVEL-03 probe: the real demo level, every actor's state each second for 60 s (player idle, then autopilot-like walk), to a file.</summary>
public class DemoTrace(ITestOutputHelper output)
{
    [Theory]
    [InlineData(null)]
    [InlineData("noct_inspired")]
    public void Trace(string? mod)
    {
        ContentDatabase content = DemoGeometry.Load(mod);
        var text = new StringBuilder();
        foreach (bool walk in new[] { false, true })
        {
            GameWorld world = GameWorld.Create(content.Levels["demo"], content.Definitions, seed: 7);
            Vector2[] route = [new(4, 20), new(7, 19), new(7, 15), new(7, 11), new(7, 7), new(14, 5), new(20, 4), new(26, 4), new(32, 3)];
            int leg = 0;
            for (int s = 1; s <= 60 * 120; s++)
            {
                var c = new PlayerCommands { AimTarget = world.Player.Position + Vector2.UnitX };
                if (walk && leg < route.Length)
                {
                    Vector2 goal = content.Levels["demo"].ToWorld(route[leg]);
                    if (Vector2.Distance(goal, world.Player.Position) < 8f) leg++;
                    else { c.Move = Vector2.Normalize(goal - world.Player.Position); c.AimTarget = goal; c.AttackPressed = s % 30 == 0; }
                }
                world.Step(1f / 120f, c);
                if (s % 120 != 0) continue;
                text.Append($"{(walk ? "walk" : "idle")} t={s / 120}:");
                foreach (Actor a in world.Actors) text.Append($" {a.Definition.Id}({a.Position.X:0.0},{a.Position.Y:0.0} {a.State} {a.Brain?.State} hp{a.Health:0})");
                text.AppendLine();
            }
        }
        string file = Path.Combine(Environment.GetEnvironmentVariable("LEVEL03_OUT") ?? "/tmp", $"trace-{mod ?? "action"}.txt");
        File.WriteAllText(file, text.ToString());
        output.WriteLine($"wrote {file}");
    }
}
