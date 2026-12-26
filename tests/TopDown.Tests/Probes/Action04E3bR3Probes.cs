using System.Globalization;
using System.Numerics;
using System.Text;
using TopDown.Content;
using TopDown.Core.Definitions;
using TopDown.Core.World;
using TopDown.Desktop;

namespace TopDown.Tests.Probes;

/// <summary>
/// ACTION-04/E3b R3 (docs/review/action-04-e3b, § 13): the sequence of punches (A2) and what the player can do after a punch (A6).
/// Inert in a normal test run (PAIN_PROBE_OUT, as Action04E3bProbes). The 40 seeds of T26. The "R2" settings are the values of
/// 2a8d286 put back in memory.
/// </summary>
public class Action04E3bR3Probes
{
    private const float Dt = 1f / 120f;
    private const int Seeds = 40;
    private static readonly string[] Levels = ["easy", "normal", "hard", "extreme"];
    private static string? Out => Environment.GetEnvironmentVariable("PAIN_PROBE_OUT") is { Length: > 0 } o ? o : null;
    private static string I(FormattableString s) => s.ToString(CultureInfo.InvariantCulture);

    private static void Save(string name, StringBuilder text)
    {
        Directory.CreateDirectory(Out!);
        File.WriteAllText(Path.Combine(Out!, name + ".txt"), text.ToString());
    }

    private static ContentDatabase Load() => Action04Support.Chain(withAction04: true);

    /// <summary>The punch settings of 2a8d286.</summary>
    internal static ContentDatabase AsR2(ContentDatabase pack)
    {
        PunchSettings punches = pack.Definitions.Punches!;
        punches.Actors.Remove("player");
        punches.Actors["default"].BalanceAt = null;
        punches.Actors["default"].StaggerAt = null;
        punches.Actors["default"].Respite = null;
        punches.SpeedKept = new() { ["easy"] = 0f, ["normal"] = 0f, ["hard"] = 0.1f, ["extreme"] = 0.2f };
        return pack;
    }

    private static GameWorld World(ContentDatabase pack, LevelDefinition scene, string level, int seed)
    {
        GameWorld world = DifficultySelection.CreateWorld(scene, pack.Definitions, seed, null, pack.Difficulty!.Level(level));
        // 2a8d286 did not brake the player.
        if (world.Player.Strike.Balance == 1f) world.Player.PunchSpeedKept = 1f;
        return world;
    }

    private static LevelDefinition Scene(ContentDatabase pack, string id, string enemy, bool together = false)
    {
        LevelDefinition scene = BodyWidthTests.Copy(pack.Levels[id]);
        foreach (LevelActor actor in scene.Actors) actor.Definition = enemy;
        if (together) for (int i = 0; i < 2; i++) scene.Actors[i].Position = new Vector2(13f, 3.5f + 3f * i);
        return scene;
    }

    private static T Median<T>(IEnumerable<T> values) => values.Order().ElementAt(values.Count() / 2);

    private readonly record struct Fight(bool Won, int Clicks, int Impacts, int Taken, float Seconds);

    /// <summary>
    /// The player of T26: it waits for the enemy, then clicks at a rate (±10 %). <paramref name="follow"/>: it closes in when the
    /// enemy is pushed back; otherwise it never moves. <paramref name="first"/>: distance of its first click (its reach is 27). Taken:
    /// blows received before the end.
    /// </summary>
    private static Fight Play(ContentDatabase pack, LevelDefinition scene, string level, int seed, float rate, float first, bool follow)
    {
        GameWorld world = World(pack, scene, level, seed);
        var random = new Random(seed * 31);
        var floored = new HashSet<Actor>();
        float next = 0f, start = float.NaN;
        int clicks = 0, impacts = 0, taken = 0;
        while (world.Time < 15f)
        {
            Actor? near = world.Actors.Skip(1).Where(a => !a.IsDown).MinBy(a => Vector2.Distance(a.Position, world.Player.Position));
            var commands = new PlayerCommands { AimTarget = near?.Position ?? world.Player.Position + Vector2.UnitX * 20f };
            if (near is not null)
            {
                Vector2 to = near.Position - world.Player.Position;
                float distance = to.Length();
                if (follow && !float.IsNaN(start) && distance > 21f && distance < 40f) commands = commands with { Move = to / distance };
                if (distance <= (float.IsNaN(start) ? first : 34f) && world.Time >= next)
                {
                    if (float.IsNaN(start)) start = world.Time;
                    clicks++;
                    commands = commands with { AttackPressed = true };
                    next = world.Time + (1f + ((float)random.NextDouble() * 0.2f - 0.1f)) / rate;
                }
            }

            world.ClearEvents();
            world.Step(Dt, commands);
            impacts += world.Events.OfType<ActorHit>().Count(h => h.Source == world.Player);
            taken += world.Events.OfType<ActorHit>().Count(h => h.Target == world.Player);
            foreach (ActorKnockedDown fall in world.Events.OfType<ActorKnockedDown>()) floored.Add(fall.Target);
            if (floored.Contains(world.Player) || !world.Player.IsAlive) return new(false, clicks, impacts, taken, world.Time - start);
            if (floored.Count == world.Actors.Count - 1) return new(true, clicks, impacts, taken, world.Time - start);
        }

        return new(false, clicks, impacts, taken, 15f);
    }

    [Fact]
    public void A2_the_sequence()
    {
        if (Out is null) return;
        var text = new StringBuilder("""
            A2. Real clicks at a steady rate (+-10 %), 40 seeds. won: every enemy floored before the player.
            clean: won without a single blow received. after a blow: won, but at least one blow received.
            clicks / impacts / s: medians of the fights won, from the first click to the fall.

            """);
        ContentDatabase before = AsR2(Load()), after = Load();
        ContentDatabase Try(float stagger)
        {
            ContentDatabase pack = Load();
            pack.Definitions.Punches!.Actors["default"].StaggerAt = new() { ["hard"] = stagger, ["extreme"] = stagger };
            return pack;
        }

        var variants = new List<(string, ContentDatabase)> { ("R2 (2a8d286)", before), ("R3 (pack)", after) };
        foreach (float s in new[] { 0.35f, 0.4f, 0.45f, 0.5f, 0.55f }) variants.Add((I($"R3, {s:0.00} s"), Try(s)));
        foreach ((string id, string enemy, bool together, string level) in new[]
        {
            ("a04_poing", "thug", false, "normal"), ("a04_poing", "thug", false, "hard"), ("a04_poing", "thug", false, "extreme"),
            ("a04_poing", "guard", false, "hard"), ("a04_poing", "guard", false, "extreme"),
            ("a04_poing", "dog", false, "hard"), ("a04_poing", "dog", false, "extreme"),
            ("a04_poings_deux", "thug", false, "hard"), ("a04_poings_deux", "thug", false, "extreme"),
            ("a04_poings_deux", "thug", true, "normal"), ("a04_poings_deux", "thug", true, "hard"), ("a04_poings_deux", "thug", true, "extreme"),
        })
            foreach ((float first, bool follow) in new[] { (34f, false), (28f, false), (34f, true) })
            {
                text.AppendLine(I($"\n{enemy} x{(id == "a04_poing" ? 1 : 2)}{(together ? " together" : "")}, {level}, first click at {first} units, player {(follow ? "follows its target" : "never moves")}"));
                foreach ((string name, ContentDatabase pack) in variants.Take(level == "normal" || enemy != "thug" ? 2 : variants.Count))
                    foreach (float rate in new[] { 1.5f, 2f, 2.5f, 3.5f, 4.5f })
                    {
                        LevelDefinition scene = Scene(pack, id, enemy, together);
                        var fights = Enumerable.Range(1, Seeds).Select(seed => Play(pack, scene, level, seed, rate, first, follow)).ToList();
                        var won = fights.Where(f => f.Won).ToList();
                        int clean = won.Count(f => f.Taken == 0);
                        string detail = won.Count == 0 ? "-" : I($"{Median(won.Select(f => f.Clicks))} clicks, {Median(won.Select(f => f.Impacts))} impacts, {Median(won.Select(f => f.Seconds)):0.00} s");
                        text.AppendLine(I($"  {name,-13} {rate:0.0}/s  won {100f * won.Count / Seeds,5:0.0} %  clean {100f * clean / Seeds,5:0.0} %  after a blow {100f * (won.Count - clean) / Seeds,5:0.0} %  {detail}"));
                    }
            }

        Save("r3_a2_enchainement", text);
    }

    private enum Answer { Nothing, Retreat, Punch }

    private readonly record struct Reply(bool Standing, float Stagger, float NextBlow, bool Saved, float Floored, int Taken);

    /// <summary>
    /// The enemy comes and hits the player, who does nothing until then. From the moment it can act again, plus
    /// <paramref name="delay"/>, it answers. NextBlow: from the first impact to the second. Saved: retreat, no second blow within
    /// 1 s; punch, it lands before any second blow.
    /// </summary>
    private static Reply Receive(ContentDatabase pack, LevelDefinition scene, string level, int seed, Answer answer, float delay)
    {
        GameWorld world = World(pack, scene, level, seed);
        Actor player = world.Player;
        float first = float.NaN, free = float.NaN, second = float.NaN, landed = float.NaN, floored = float.NaN;
        bool standing = false;
        int taken = 0;
        while (world.Time < 10f && !(world.Time - first > 3f))
        {
            Actor enemy = world.Actors.Skip(1).MinBy(a => Vector2.Distance(a.Position, player.Position))!;
            var commands = new PlayerCommands { AimTarget = enemy.Position };
            if (!float.IsNaN(first) && float.IsNaN(free) && player.CanAct) free = world.Time;
            if (world.Time >= free + delay - 1e-4f && float.IsNaN(second))
            {
                if (answer == Answer.Retreat) commands = commands with { Move = Vector2.Normalize(player.Position - enemy.Position) };
                if (answer == Answer.Punch && float.IsNaN(landed)) commands = commands with { AttackPressed = true };
            }

            world.ClearEvents();
            world.Step(Dt, commands);
            foreach (ActorHit hit in world.Events.OfType<ActorHit>())
            {
                if (hit.Source == player && float.IsNaN(landed)) landed = world.Time;
                if (hit.Target != player) continue;
                taken++;
                if (float.IsNaN(first)) { first = world.Time; standing = !player.IsDown; }
                else if (float.IsNaN(second)) second = world.Time;
            }

            if (player.IsDown && float.IsNaN(floored)) { floored = world.Time; break; }
        }

        bool saved = standing && answer switch
        {
            Answer.Retreat => float.IsNaN(second) || second - first > 1f,
            Answer.Punch => !float.IsNaN(landed) && !(second <= landed),
            _ => float.IsNaN(second),
        };
        return new(standing, free - first, second - first, saved, floored - first, taken);
    }

    [Fact]
    public void A6_after_a_blow()
    {
        if (Out is null) return;
        var text = new StringBuilder("""
            A6. The enemy (a04_poing) comes and hits a player who does nothing. 40 seeds, medians, seconds from that first impact.
            standing: still on its feet. free: commands back. next: next impact on a passive player. floored: a passive player falls.
            retreat: no second blow within 1 s. punch: its own punch lands before any second blow. By delay between "free" and the answer.

            """);
        string Row(ContentDatabase pack, string enemy, string level, bool two = false)
        {
            LevelDefinition scene = Scene(pack, two ? "a04_poings_deux" : "a04_poing", enemy, two);
            // Room behind the player: a retreat must not end against the wall.
            scene.Player.Position += new Vector2(4f, 0f);
            foreach (LevelActor actor in scene.Actors) actor.Position += new Vector2(4f, 0f);
            List<Reply> Run(Answer a, float delay) => Enumerable.Range(1, Seeds).Select(s => Receive(pack, scene, level, s, a, delay)).ToList();
            string Saved(Answer a) => string.Join(" ", new[] { 0f, 0.05f, 0.1f, 0.15f, 0.2f, 0.25f, 0.3f, 0.35f, 0.4f }.Select(d => I($"{100f * Run(a, d).Count(r => r.Saved) / Seeds,4:0}")));
            var passive = Run(Answer.Nothing, 0f);
            return I($"standing {100f * passive.Count(r => r.Standing) / Seeds,3:0} %  free {Median(passive.Select(r => r.Stagger)):0.000}  next {Median(passive.Select(r => r.NextBlow)):0.000}  floored {Median(passive.Select(r => r.Floored)):0.000}  | retreat {Saved(Answer.Retreat)} | punch {Saved(Answer.Punch)}");
        }

        text.AppendLine("delays of the answers, columns: 0  0.05  0.10  0.15  0.20  0.25  0.30  0.35  0.40 s (% of 40)\n");
        ContentDatabase before = AsR2(Load()), after = Load(), without = Load();
        without.Definitions.Punches!.Actors["player"].Respite = null;
        foreach (string enemy in new[] { "thug", "guard" })
            foreach (string level in Levels)
            {
                text.AppendLine();
                text.AppendLine(I($"{enemy}, {level,-8} R2  {Row(before, enemy, level)}"));
                text.AppendLine(I($"{enemy}, {level,-8} R3 without the respite  {Row(without, enemy, level)}"));
                text.AppendLine(I($"{enemy}, {level,-8} R3  {Row(after, enemy, level)}"));
            }

        text.AppendLine("\nTwo thugs together, R3");
        foreach (string level in Levels) text.AppendLine(I($"{level,-8} {Row(after, "thug", level, two: true)}"));

        text.AppendLine("\nThug, Extreme, other staggers of the player, without the respite");
        foreach (float stagger in new[] { 0.05f, 0.1f, 0.15f, 0.2f, 0.25f, 0.3f })
        {
            ContentDatabase pack = Load();
            pack.Definitions.Punches!.Actors["player"].StaggerAt = new() { ["extreme"] = stagger };
            pack.Definitions.Punches.Actors["player"].Respite = null;
            text.AppendLine(I($"{stagger:0.00} s  {Row(pack, "thug", "extreme")}"));
        }

        text.AppendLine("\nThug, Extreme, stagger 0.25 s, other respites (the pace of the fists is 0.222 s)");
        foreach (float respite in new[] { 0.3f, 0.4f, 0.5f, 0.6f, 0.7f, 0.8f })
        {
            ContentDatabase pack = Load();
            pack.Definitions.Punches!.Actors["player"].Respite = respite;
            text.AppendLine(I($"{respite:0.00} s  {Row(pack, "thug", "extreme")}"));
        }

        Save("r3_a6_reaction", text);
    }
}
