using System.Globalization;
using System.Numerics;
using System.Text;
using TopDown.Content;
using TopDown.Core.Definitions;
using TopDown.Core.World;
using static TopDown.Tests.OfficesDoorTableTests;

namespace TopDown.Tests.Probes;

/// <summary>
/// LEVEL-04 measurements, inert unless PAIN_PROBE_OUT is set (PAIN_PROBE_TAG names the files): every T5 trial, every
/// door replay, the offices bench (navigation and real modes) and the E0 move of offices, one line each, with the
/// outcome (reached, held between a leaf and a table, other). Run on main bdfffd0 and on the branch for the report.
/// </summary>
public class OfficesDoorTableProbes
{
    private static string? Out => Environment.GetEnvironmentVariable("PAIN_PROBE_OUT") is { Length: > 0 } o ? o : null;
    private static string Tag => Environment.GetEnvironmentVariable("PAIN_PROBE_TAG") is { Length: > 0 } t ? t : "run";

    private static string I(FormattableString s) => s.ToString(CultureInfo.InvariantCulture);

    private static Vector2 Tile(Vector2 world) => world / 32f - new Vector2(0.5f);

    private static string Line(Run run) => I($"{run.Outcome}\t{run.Time:0.000}\t{run.End.X:0.00},{run.End.Y:0.00}\t{run.Detail}");

    private static string Count(IEnumerable<Run> runs) =>
        I($"reached {runs.Count(r => r.Outcome == Outcome.Reached)}, held {runs.Count(r => r.Outcome == Outcome.Trapped)}, other {runs.Count(r => r.Outcome == Outcome.Other)}");

    [Fact]
    public void OfficesDoorTable()
    {
        if (Out is null) return;
        var summary = new StringBuilder();
        var detail = new StringBuilder();
        detail.AppendLine("series\tradius\tcase\tfrom\tto\toutcome\ttime\tend\tdetail");

        foreach (float r in Radii)
        {
            string enemy = BodyWidthTests.EnemyFor("action", r);
            ContentDatabase content = Load();
            LevelDefinition level = content.Levels["offices"];

            var t5 = new List<Run>();
            foreach (var (t, k) in Trials(r).Select((t, k) => (t, k)))
            {
                Run run = Hunt(content, level, enemy, t.From, t.To, 20f);
                t5.Add(run);
                detail.AppendLine(I($"T5\t{r}\t{k}\t{t.From.X},{t.From.Y}\t{t.To.X},{t.To.Y}\t{Line(run)}"));
            }
            summary.AppendLine(I($"T5, one alert then the AI alone, r={r} ({enemy}), 40 trials: {Count(t5)}"));

            var doors = new List<Run>();
            foreach (int x in DoorX)
                foreach (string way in new[] { "north", "south" })
                    foreach (string state in new[] { "closed", "open north", "open south" })
                    {
                        (Vector2 from, Vector2 to, float? degrees) = Replay(x, way, state);
                        Run run = Hunt(content, level, enemy, from, to, 20f, leaf: degrees is { } d ? (x, d) : null);
                        doors.Add(run);
                        detail.AppendLine(I($"door\t{r}\t({x},13) {way}, {state}\t{from.X},{from.Y}\t{to.X},{to.Y}\t{Line(run)}"));
                    }
            summary.AppendLine(I($"Doors (14,13), (24,13), (28,13), both ways, 3 states, r={r}: 18 replays: {Count(doors)}"));

            var navigation = new List<Run>();
            var real = new List<Run>();
            GameWorld quiet = GameWorld.Create(level, content.Definitions, seed: 1);
            foreach (var (p, k) in BenchPairs(r).Select((p, k) => (p, k)))
            {
                Run nav = Hunt(content, level, enemy, Tile(p.A), Tile(p.B), 15f, alertEveryStep: true);
                navigation.Add(nav);
                detail.AppendLine(I($"bench navigation\t{r}\t{k}\t{Tile(p.A).X},{Tile(p.A).Y}\t{Tile(p.B).X},{Tile(p.B).Y}\t{Line(nav)}"));
                if (!quiet.Physics.HasLineOfSight(p.A, p.B, Blocking.Vision) || Vector2.Distance(p.A, p.B) > 300f) continue;
                Run seen = Hunt(content, level, enemy, Tile(p.A), Tile(p.B), 15f, alertOnce: false);
                real.Add(seen);
                detail.AppendLine(I($"bench real\t{r}\t{k}\t{Tile(p.A).X},{Tile(p.A).Y}\t{Tile(p.B).X},{Tile(p.B).Y}\t{Line(seen)}"));
            }
            summary.AppendLine(I($"Offices bench, navigation, r={r}, 60 chases: {Count(navigation)}"));
            summary.AppendLine(I($"Offices bench, real (pairs in view within 300 units), r={r}, {real.Count} chases: {Count(real)}"));
        }

        // The E0 move of offices (tests/TopDown.Tests/Data/ia02a_e0_blocked_moves.txt), as IA-02A replays it: navigation
        // mode, and real mode (nothing forced; there the wall hides the player and the enemy does not start).
        foreach (var m in BodyWidthTests.E0Moves().Where(m => m.Level == "offices"))
        {
            ContentDatabase content = Load();
            string enemy = BodyWidthTests.EnemyFor(m.Profile, m.Radius);
            foreach (bool navigation in new[] { true, false })
            {
                Run run = Hunt(content, content.Levels["offices"], enemy, m.From, m.To, 10f, alertEveryStep: navigation, alertOnce: navigation);
                string mode = navigation ? "navigation" : "real";
                summary.AppendLine(I($"E0 move of offices, {mode}, r={m.Radius} ({enemy}) ({m.From.X},{m.From.Y}) -> ({m.To.X},{m.To.Y}): {run.Outcome} {run.Time:0.00} s {run.Detail}"));
                detail.AppendLine(I($"E0 {mode}\t{m.Radius}\t{m.Prop}\t{m.From.X},{m.From.Y}\t{m.To.X},{m.To.Y}\t{Line(run)}"));
            }
        }

        Directory.CreateDirectory(Out);
        File.WriteAllText(Path.Combine(Out, $"offices_summary_{Tag}.txt"), summary.ToString());
        File.WriteAllText(Path.Combine(Out, $"offices_detail_{Tag}.tsv"), detail.ToString());
    }
}
