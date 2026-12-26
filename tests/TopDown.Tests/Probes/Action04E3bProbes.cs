using System.Globalization;
using System.Numerics;
using System.Text;
using TopDown.Content;
using TopDown.Core.Definitions;
using TopDown.Core.Difficulty;
using TopDown.Core.World;
using TopDown.Desktop;

namespace TopDown.Tests.Probes;

/// <summary>
/// ACTION-04/E3b, T26 (specification R3, docs/review/action-04-e3b): bare hands against enemies that see the player and come.
/// Inert in a normal test run: set PAIN_PROBE_OUT to a directory, for instance
/// <c>PAIN_PROBE_OUT=/tmp/probe dotnet test tests/TopDown.Tests -c Release --filter Action04E3bProbes</c>. 40 fixed seeds, the same in
/// every case. Simulation seconds. A simulated steady rate is not a human hand.
/// </summary>
public class Action04E3bProbes
{
    private const float Dt = 1f / 120f;
    private const int Seeds = 40;
    private static readonly string[] Levels = ["easy", "normal", "hard", "extreme"];
    private static readonly float[] Rates = [1.5f, 2f, 2.5f, 3f, 3.5f, 4f, 4.5f];
    private static readonly Lazy<ContentDatabase> Loaded = new(() => Action04Support.Chain(withAction04: true));
    private static ContentDatabase Pack => Loaded.Value;
    private static string? Out => Environment.GetEnvironmentVariable("PAIN_PROBE_OUT") is { Length: > 0 } o ? o : null;
    private static string I(FormattableString s) => s.ToString(CultureInfo.InvariantCulture);

    private static void Save(string name, StringBuilder text)
    {
        Directory.CreateDirectory(Out!);
        File.WriteAllText(Path.Combine(Out!, name + ".txt"), text.ToString());
    }

    /// <summary>
    /// The player waits, then punches at a rate as soon as an enemy is within 34 units (its reach is 27), facing the nearest
    /// one standing and following it when it is pushed back. Won: each enemy floored once before the player ever is.
    /// Each interval varies by up to 10 %, from the seed.
    /// </summary>
    private static (bool Won, float Seconds, int Punches) Fight(LevelDefinition scene, string level, int seed, float rate, float impact)
    {
        Pack.Definitions.StyleOf = impact == 1f ? null : a => a.IsPlayer ? new CombatStyle("probe", new Dictionary<string, float> { [CombatStyle.Impact] = impact }) : null;
        GameWorld world;
        try
        {
            world = DifficultySelection.CreateWorld(scene, Pack.Definitions, seed, null, Pack.Difficulty!.Level(level));
        }
        finally
        {
            Pack.Definitions.StyleOf = null;
        }

        var random = new Random(seed * 31);
        var floored = new HashSet<Actor>();
        float next = 0f, start = float.NaN;
        int punches = 0;
        while (world.Time < 15f)
        {
            Actor? near = world.Actors.Skip(1).Where(a => !a.IsDown).MinBy(a => Vector2.Distance(a.Position, world.Player.Position));
            var commands = new PlayerCommands { AimTarget = near?.Position ?? world.Player.Position + Vector2.UnitX * 20f };
            if (near is not null)
            {
                Vector2 to = near.Position - world.Player.Position;
                float distance = to.Length();
                if (!float.IsNaN(start) && distance > 21f && distance < 40f) commands = commands with { Move = to / distance };
                if (distance <= 34f && world.Time >= next)
                {
                    if (float.IsNaN(start)) start = world.Time;
                    commands = commands with { AttackPressed = true };
                    next = world.Time + (1f + ((float)random.NextDouble() * 0.2f - 0.1f)) / rate;
                }
            }

            world.ClearEvents();
            world.Step(Dt, commands);
            punches += world.Events.OfType<ActorHit>().Count(h => h.Source == world.Player);
            foreach (ActorKnockedDown fall in world.Events.OfType<ActorKnockedDown>()) floored.Add(fall.Target);
            if (floored.Contains(world.Player) || !world.Player.IsAlive) return (false, world.Time - start, punches);
            if (floored.Count == world.Actors.Count - 1) return (true, world.Time - start, punches);
        }

        return (false, 15f, punches);
    }

    private static LevelDefinition Scene(string id, string enemy)
    {
        LevelDefinition scene = BodyWidthTests.Copy(Pack.Levels[id]);
        foreach (LevelActor actor in scene.Actors) actor.Definition = enemy;
        return scene;
    }

    [Fact]
    public void T26_bare_hands()
    {
        if (Out is null) return;
        var text = new StringBuilder("T26 after R1 and R2. Bare hands, 40 seeds. won %: each enemy floored once before the player is. time and punches landed: medians of the fights won, from the first press.\n");
        foreach ((string scene, string enemy, bool together) in new[] { ("a04_poing", "thug", false), ("a04_poing", "guard", false), ("a04_poing", "dog", false), ("a04_poings_deux", "thug", false), ("a04_poings_deux", "guard", false), ("a04_poings_deux", "thug", true) })
        {
            LevelDefinition level = Scene(scene, enemy);
            if (together) for (int i = 0; i < 2; i++) level.Actors[i].Position = new Vector2(13f, 3.5f + 3f * i);
            foreach ((string name, float impact) in Levels.Select(l => (l, 1f)).Append(("extreme", 2f)))
            {
                text.AppendLine(I($"\n{enemy} x{level.Actors.Count}{(together ? " arriving together" : level.Actors.Count == 2 ? " one after the other (a04_poings_deux)" : "")}, {name}, impact {impact}{(impact == 1f ? "" : " (test style: the future boxer)")}"));
                foreach (float rate in Rates)
                {
                    var fights = Enumerable.Range(1, Seeds).Select(seed => Fight(level, name, seed, rate, impact)).ToList();
                    var won = fights.Where(f => f.Won).ToList();
                    string detail = won.Count == 0 ? "-" : I($"{won.Select(f => f.Seconds).Order().ElementAt(won.Count / 2):0.00} s, {won.Select(f => f.Punches).Order().ElementAt(won.Count / 2)} punches");
                    text.AppendLine(I($"  {rate:0.0}/s  won {100f * won.Count / Seeds,5:0.0} %  {detail}"));
                }
            }
        }

        Save("r2_mains_nues", text); // the first delivery (e3b_1_mains_nues.txt) is kept for comparison
    }

    /// <summary>R1: the same fights in Extreme (standard player), without the brake, with the trial values, with a full stop, and with a longer recoil.</summary>
    [Fact]
    public void R1_cadences()
    {
        if (Out is null) return;
        PunchSettings punches = Pack.Definitions.Punches!;
        (Dictionary<string, float>? kept, float recoil) = (punches.SpeedKept, punches.Recoil);
        var stop = new Dictionary<string, float> { ["extreme"] = 0f };
        var text = new StringBuilder("R1. The fights of T26 in Extreme, 40 seeds: won %, then medians of the fights won (seconds, punches landed).\n");
        try
        {
            foreach ((string scene, bool together) in new[] { ("a04_poing", false), ("a04_poings_deux", false), ("a04_poings_deux", true) })
            {
                LevelDefinition level = Scene(scene, "thug");
                if (together) for (int i = 0; i < 2; i++) level.Actors[i].Position = new Vector2(13f, 3.5f + 3f * i);
                text.AppendLine(I($"\nthug x{level.Actors.Count}{(together ? " arriving together" : "")}"));
                foreach ((string name, Dictionary<string, float>? speed, float shove) in new[] { ("before R1", null, 0.5f), ("trial, 20 %", kept, 0.5f), ("full stop", stop, 0.5f), ("stop, recoil x2", stop, 1f) })
                {
                    (punches.SpeedKept, punches.Recoil) = (speed, shove);
                    foreach (float rate in new[] { 2f, 2.5f, 3f, 4f, 4.5f })
                    {
                        var fights = Enumerable.Range(1, Seeds).Select(seed => Fight(level, "extreme", seed, rate, 1f)).ToList();
                        var won = fights.Where(f => f.Won).ToList();
                        string detail = won.Count == 0 ? "-" : I($"{won.Select(f => f.Seconds).Order().ElementAt(won.Count / 2):0.00} s, {won.Select(f => f.Punches).Order().ElementAt(won.Count / 2)} punches");
                        text.AppendLine(I($"  {name,-16} {rate:0.0}/s  won {100f * won.Count / Seeds,5:0.0} %  {detail}"));
                    }
                }
            }
        }
        finally
        {
            (punches.SpeedKept, punches.Recoil) = (kept, recoil);
        }

        Save("r1_cadences", text);
    }

    [Fact]
    public void The_reply_after_a_pause()
    {
        if (Out is null) return;
        var text = new StringBuilder("One punch taken at contact (21 units), then nothing: seconds until the player is on the floor.\n");
        foreach (string enemy in new[] { "thug", "guard", "a03e1_rival" })
        {
            var times = new List<float>();
            for (int seed = 1; seed <= Seeds; seed++)
            {
                LevelDefinition scene = Scene("a04_poing", enemy);
                scene.Player.Position = scene.Actors[0].Position - new Vector2(0.65f, 0f);
                GameWorld world = DifficultySelection.CreateWorld(scene, Pack.Definitions, seed, null, Pack.Difficulty!.Level("extreme"));
                WeaponDefinition fists = Pack.Definitions.Weapon("unarmed");
                world.Combat.ApplyHit(world.Actors[1], new Hit(0f, "unarmed", true, 2.2f, Vector2.UnitX, fists.Knockback, world.Player, HitMethod.Melee, fists));
                while (!world.Player.IsDown && world.Time < 5f) world.Step(Dt, default);
                times.Add(world.Time);
            }

            text.AppendLine(I($"{enemy}: min {times.Min():0.000}, median {times.Order().ElementAt(Seeds / 2):0.000}, max {times.Max():0.000}"));
        }

        Save("e3b_2_riposte", text);
    }
}
