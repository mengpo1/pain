using System.Globalization;
using System.Numerics;
using System.Text;
using TopDown.Content;
using TopDown.Core.Ai;
using TopDown.Core.Definitions;
using TopDown.Core.Ground;
using TopDown.Core.World;
using TopDown.Desktop;

namespace TopDown.Tests.Probes;

/// <summary>
/// ACTION-04/E3b R4 (docs/review/action-04-e3b, § 14): when each blow of an execution lands after the press, with one press (R4) and
/// in R3. Inert in a normal test run (PAIN_PROBE_OUT, as Action04E3bProbes).
/// </summary>
public class Action04E3bR4Probes
{
    private const float Dt = 1f / 120f;

    [Fact]
    public void Times_of_an_execution()
    {
        if (Environment.GetEnvironmentVariable("PAIN_PROBE_OUT") is not { Length: > 0 } folder) return;
        ContentDatabase with = Action04Support.Chain(withAction04: true), without = Action04Support.Chain(withAction04: true);
        without.Definitions.Ground!.Struggle.SinglePress.Clear();
        var text = new StringBuilder("Seconds after the press (Normal): each blow, the death, the player free again; struggles seen.\n");
        foreach ((string weapon, string? position) in new[] { ("none", GroundSettings.Mounted), ("none", GroundSettings.Lateral), ("knife", null), ("pipe", null), ("bat", null), ("machete", null) })
        {
            text.Append(CultureInfo.InvariantCulture, $"\n{weapon} {position}\n");
            foreach (bool conscious in new[] { true, false }) text.Append(Line($"R4, one press, {(conscious ? "conscious" : "knocked out")}", with, weapon, position, conscious, _ => false));
            text.Append(Line("R3, knocked out, a press at every blow", without, weapon, position, false, _ => true));
            text.Append(Line("R3, knocked out, one press", without, weapon, position, false, _ => false));
            text.Append(Line("R3, conscious, 6 presses/s", without, weapon, position, true, i => i % 20 == 0));
            text.Append(Line("R3, conscious, one press", without, weapon, position, true, _ => false));
        }

        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, "r4_durees.txt"), text.ToString());
    }

    private static string Line(string title, ContentDatabase pack, string weapon, string? position, bool conscious, Func<int, bool> press)
    {
        LevelDefinition room = BodyWidthTests.Copy(pack.Levels["a04_poing"]);
        room.Actors.Clear();
        room.Weapons.Clear();
        room.Player.Position = new Vector2(8f, 5f);
        room.Player.WeaponId = weapon;
        foreach (float x in new[] { 8.65f, 17f }) room.Actors.Add(new LevelActor { Id = $"a{x}", Definition = "thug", Behavior = AiBehavior.Dormant, WeaponId = "none", Position = new Vector2(x, x < 9f ? 5f : 9f) });
        GameWorld world = DifficultySelection.CreateWorld(room, pack.Definitions, 1, null, pack.Difficulty!.Level("normal"));
        world.Ground!.PreferOverride = position;
        Actor thug = world.Actors[1];
        world.Combat.ApplyHit(thug, conscious
            ? new Hit(0f, "thrown", true, 2f, Vector2.UnitX, 0f, null, HitMethod.Thrown)
            : new Hit(0f, "door", true, 9f, Vector2.UnitX, 0f, null, HitMethod.Door));
        world.Step(Dt, new PlayerCommands { InteractPressed = true, StrugglePressed = true, AimTarget = thug.Position });
        float start = world.Time;
        var line = new StringBuilder();
        int struggles = 0;
        for (int i = 1; i < 120 * 8; i++)
        {
            world.ClearEvents();
            world.Step(Dt, new PlayerCommands { StrugglePressed = press(i), AimTarget = thug.Position });
            foreach (GameEvent e in world.Events)
            {
                if (e is ExecutionStrike s) line.Append(CultureInfo.InvariantCulture, $" {world.Time - start:0.000}{(s.Final ? " (last)" : "")}");
                if (e is StruggleStarted) struggles++;
            }

            if (world.Player.State != ActorState.Executing) { line.Append(CultureInfo.InvariantCulture, $", free {world.Time - start:0.000}"); break; }
        }

        return $"  {title,-42} blows{line}, {(thug.IsAlive ? "ALIVE" : "dead")}, struggles {struggles}\n";
    }
}
