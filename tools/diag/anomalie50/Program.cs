using System.Numerics;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using TopDown.Content;
using TopDown.Core.Definitions;
using TopDown.Core.Geometry;
using TopDown.Core.World;

// Diagnostic of anomaly #50. "table": how this machine rounds each function. "runs OUT variant...": the 408 chain runs of
// Action04IdentityTraceTests (same script), their fingerprints and a bit-exact one (position, facing, health of every actor at every step). "first A B": first divergent step of each run
// between two variants, on this machine.
const float Dt = 1f / 60f;
string root = Directory.GetCurrentDirectory();
string[] chain = ["action02", "action03", "action03e1", "action03e2", "action03e3", "action03e4", "integration01"];
FieldInfo? struggle = typeof(PlayerCommands).GetField("StrugglePressed");
PropertyInfo[] fields = typeof(Actor).GetProperties().Where(p => p.PropertyType == typeof(float) || p.PropertyType == typeof(Vector2) || p.PropertyType == typeof(int) || p.PropertyType.IsEnum || p.PropertyType == typeof(bool)).Where(p => p.GetIndexParameters().Length == 0).ToArray();
ContentDatabase Load() => ContentLoader.Load(new ContentLoadOptions { ContentRoot = Path.Combine(root, "Content"), ModsRoot = Path.Combine(root, "tools", "Prototypes"), EnabledMods = chain });
Console.WriteLine($"# {RuntimeInformation.OSDescription} {RuntimeInformation.ProcessArchitecture} {RuntimeInformation.FrameworkDescription}");

if (args[0] == "table")
{
    var random = new Random(7);
    int n = 5_000_000;
    float F(float half) => (float)((random.NextDouble() - 0.5) * 2 * half);
    void Row(string name, Func<(float Narrow, float Wide)> draw)
    {
        long differ = 0; ulong narrow = 14695981039346656037, wide = narrow;
        for (int i = 0; i < n; i++)
        {
            (float a, float b) = draw();
            uint ua = BitConverter.SingleToUInt32Bits(a), ub = BitConverter.SingleToUInt32Bits(b);
            if (ua != ub) differ++;
            narrow = (narrow ^ ua) * 1099511628211; wide = (wide ^ ub) * 1099511628211;
        }
        Console.WriteLine($"{name}: {differ} of {n} differ from the double result rounded; MathF {narrow:X16}, Math rounded {wide:X16}");
    }
    Row("Atan2", () => { float y = F(500), x = F(500); return (MathF.Atan2(y, x), (float)Math.Atan2(y, x)); });
    Row("Sin", () => { float x = F(30); return (MathF.Sin(x), (float)Math.Sin(x)); });
    Row("Cos", () => { float x = F(30); return (MathF.Cos(x), (float)Math.Cos(x)); });
    Row("Asin", () => { float x = F(1); return (MathF.Asin(x), (float)Math.Asin(x)); });
    Row("Exp", () => { float x = F(4); return (MathF.Exp(x), (float)Math.Exp(x)); });
    Row("Sqrt", () => { float x = MathF.Abs(F(500)); return (MathF.Sqrt(x), (float)Math.Sqrt(x)); });
    Row("Vector2.Length", () => { float y = F(500), x = F(500); return (new Vector2(x, y).Length(), MathF.Sqrt(x * x + y * y)); });
    Row("Vector2.Dot", () => { float y = F(500), x = F(500), z = F(5), w = F(5); return (Vector2.Dot(new(x, y), new(z, w)), x * z + y * w); });
    Row("Vector2.Normalize", () => { float y = F(500), x = F(500); float l = MathF.Sqrt(x * x + y * y); return (Vector2.Normalize(new(x, y)).X, x / l); });
    Row("Vector2.Lerp", () => { float y = F(500), x = F(500), t = (F(1) + 1) / 2; return (Vector2.Lerp(new(x, x), new(y, y), t).X, x * (1f - t) + y * t); });
    return;
}

(string Fingerprint, string Exact, List<string>? Steps) Run(ContentDatabase content, string level, ModifierDefinition? modifier, bool sturdy, bool wideScript, bool keep)
{
    float Cos(float x) => wideScript ? (float)Math.Cos(x) : MathF.Cos(x);
    float Sin(float x) => wideScript ? (float)Math.Sin(x) : MathF.Sin(x);
    GameWorld world = GameWorld.Create(content.Levels[level], content.Definitions, seed: 7, modifier: modifier);
    var text = new StringBuilder();
    var state = new List<int>();
    List<string>? steps = keep ? [] : null;
    if (sturdy) typeof(Actor).GetProperty("Health")!.SetValue(world.Player, 100000f);
    for (int i = 0; i < 60 * 30; i++)
    {
        float t = i * Dt;
        object boxed = new PlayerCommands
        {
            Move = new Vector2(Cos(t * 0.7f), Sin(t * 0.5f)), AimTarget = world.Player.Position + new Vector2(Cos(t), Sin(t)) * 100f,
            AttackPressed = i % 24 == 0, AttackHeld = (i / 60) % 2 == 0,
            InteractPressed = i % 180 == 5, PickupOrThrowPressed = i % 300 == 11, ReloadPressed = i % 400 == 13,
        };
        struggle?.SetValue(boxed, i % 12 == 3);
        world.Step(Dt, (PlayerCommands)boxed);
        var line = keep ? new StringBuilder("events=") : null;
        foreach (GameEvent e in world.Events) { text.Append(e.GetType().Name).Append(';'); line?.Append(e.GetType().Name).Append(','); }
        world.ClearEvents();
        foreach (Actor a in world.Actors)
        {
            if (!keep) { state.Add(BitConverter.SingleToInt32Bits(a.Position.X)); state.Add(BitConverter.SingleToInt32Bits(a.Position.Y)); state.Add(BitConverter.SingleToInt32Bits(a.Facing)); state.Add(BitConverter.SingleToInt32Bits(a.Health)); continue; }
            foreach (PropertyInfo p in fields)
            {
                object? v = p.GetValue(a);
                line!.Append(FormattableString.Invariant($"\t{a.Definition.Id}#{a.Id}.{p.Name}="));
                line.Append(v switch { float f => Bits(f), Vector2 w => Bits(w.X) + "," + Bits(w.Y), _ => v!.ToString() });
            }
        }
        if (keep) steps!.Add(line!.ToString());
        if (i % 30 == 29)
        {
            foreach (Actor a in world.Actors)
                text.Append(FormattableString.Invariant($"|{a.Definition.Id}:{a.Position.X:F2},{a.Position.Y:F2}:{a.Health:F1}:{a.State}:{a.Weapon?.Definition.Id}"));
            text.Append('#').Append(world.Outcome).Append('\n');
        }
        if (world.Outcome != WorldOutcome.Playing) break;
    }
    return (Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text.ToString())))[..16] + FormattableString.Invariant($" {world.Time:F2}s {world.Outcome}"), Convert.ToHexString(SHA256.HashData(MemoryMarshal.AsBytes(CollectionsMarshal.AsSpan(state))))[..16], steps);
}

static string Bits(float f) => FormattableString.Invariant($"{f:R}/{BitConverter.SingleToUInt32Bits(f):X8}");

IEnumerable<(string Key, string Level, ModifierDefinition? Modifier, bool Sturdy)> Cases(ContentDatabase content)
{
    foreach (string m in content.Definitions.Modifiers.Keys.Order(StringComparer.Ordinal).Prepend("none"))
        foreach (string level in content.Levels.Keys.Order(StringComparer.Ordinal).Where(l => !content.InvalidLevels.Contains(l)))
            foreach (bool sturdy in new[] { false, true })
                yield return ($"chain/{m}/{level}{(sturdy ? "/sturdy" : "")}", level, m == "none" ? null : content.Definitions.Modifiers[m], sturdy);
}

if (args[0] == "runs")
{
    using var output = new StreamWriter(args[1]);
    foreach (string variant in args[2..])
    {
        ProbeMath.Set(variant);
        ContentDatabase content = Load();
        int count = 0;
        foreach (var c in Cases(content))
        {
            var r = Run(content, c.Level, c.Modifier, c.Sturdy, variant.StartsWith("all") || variant.Contains("script"), false);
            output.WriteLine($"{variant}\t{c.Key}\t{r.Fingerprint}\t{r.Exact}");
            count++;
        }
        Console.WriteLine($"{variant}: {count} runs");
    }
}
else if (args[0] == "first")
{
    ContentDatabase content = Load();
    foreach (var c in Cases(content))
    {
        ProbeMath.Set(args[1]);
        ProbeMath.Calls = ProbeMath.Differ = 0; ProbeMath.First = null;
        var a = Run(content, c.Level, c.Modifier, c.Sturdy, args[1].Contains("script"), true);
        string? first = ProbeMath.First; long calls = ProbeMath.Calls, differ = ProbeMath.Differ;
        ProbeMath.Set(args[2]);
        var b = Run(content, c.Level, c.Modifier, c.Sturdy, args[2].Contains("script"), true);
        int step = 0;
        while (step < Math.Min(a.Steps!.Count, b.Steps!.Count) && a.Steps[step] == b.Steps[step]) step++;
        bool diverged = step < Math.Min(a.Steps.Count, b.Steps.Count) || a.Steps.Count != b.Steps.Count;
        int events = 0;
        while (events < Math.Min(a.Steps.Count, b.Steps.Count) && a.Steps[events].Split('\t')[0] == b.Steps[events].Split('\t')[0]) events++;
        bool eventsDiffer = events < Math.Min(a.Steps.Count, b.Steps.Count) || a.Steps.Count != b.Steps.Count;
        Console.WriteLine($"{c.Key}\t{(a.Fingerprint == b.Fingerprint ? "same" : "DIFFERENT")}\tatan2 {differ}/{calls}\tfirst state step {(diverged ? step.ToString() : "-")}\tfirst event step {(eventsDiffer ? events.ToString() : "-")}");
        if (a.Fingerprint != b.Fingerprint)
        {
            Console.WriteLine("    " + first);
            foreach ((string x, string y) in a.Steps[step].Split('\t').Zip(b.Steps[step].Split('\t')).Where(p => p.First != p.Second).Take(6)) Console.WriteLine($"    {x}  |  {y[(y.IndexOf('=') + 1)..]}");
        }
    }
}

else if (args[0] == "grow")
{
    // How the difference grows in some runs: largest gap of position and facing, step by step, and the first differing events.
    ContentDatabase content = Load();
    foreach (var c in Cases(content).Where(c => args[3..].Contains(c.Key)))
    {
        ProbeMath.Set(args[1]); var a = Run(content, c.Level, c.Modifier, c.Sturdy, false, true).Steps!;
        ProbeMath.Set(args[2]); var b = Run(content, c.Level, c.Modifier, c.Sturdy, false, true).Steps!;
        Console.WriteLine($"== {c.Key}: {a.Count} / {b.Count} steps");
        double shown = 0;
        for (int i = 0; i < Math.Min(a.Count, b.Count); i++)
        {
            string[] x = a[i].Split('\t'), y = b[i].Split('\t');
            double gap = 0; string where = "";
            for (int k = 1; k < Math.Min(x.Length, y.Length); k++)
            {
                if (x[k] == y[k] || !(x[k].Contains(".Position=") || x[k].Contains(".Facing="))) continue;
                double[] V(string s) => s[(s.IndexOf('=') + 1)..].Split(',').Select(q => double.Parse(q.Split('/')[0], System.Globalization.CultureInfo.InvariantCulture)).ToArray();
                double g = V(x[k]).Zip(V(y[k])).Max(q => Math.Abs(q.First - q.Second));
                if (g > gap) { gap = g; where = x[k] + " | " + y[k]; }
            }
            bool events = x[0] != y[0];
            if (gap > 0.05 && shown < 0.05) { foreach (int j in new[] { i - 1, i }) { string[] x2 = a[j].Split((char)9), y2 = b[j].Split((char)9); Console.WriteLine($"   JUMP step {j} {x2[0]}"); foreach ((string q, string r) in x2.Zip(y2).Skip(1).Where(z => z.First != z.Second)) Console.WriteLine($"      {q} | {r[(r.IndexOf((char)61) + 1)..]}"); } Console.WriteLine("      STATE " + string.Join(" ", x.Where(q => q.Contains(".State=") || q.Contains(".Position=") || q.Contains("Execution")))); }
            if (gap > shown * 10 || events) { Console.WriteLine($"step {i}: gap {gap:E1} {where}{(events ? "  EVENTS " + x[0] + " | " + y[0] : "")}"); shown = Math.Max(gap, shown); }
            if (events)
            {
                foreach ((string q, string r) in x.Zip(y).Skip(1).Where(z => z.First != z.Second).Take(14)) Console.WriteLine($"      {q} | {r[(r.IndexOf('=') + 1)..]}");
                break;
            }
        }
    }
}

else if (args[0] == "sides")
{
    // Offset of every killer from the axis of the body when its side is chosen, and, for each run that ends differently,
    // the first discrete state (state, side, side effect) that differs between two variants.
    ContentDatabase content = Load();
    foreach (var c in Cases(content))
    {
        ProbeMath.Set(args[1]); ProbeMath.Offsets.Clear(); var a = Run(content, c.Level, c.Modifier, c.Sturdy, false, true); float[] p = [.. ProbeMath.Offsets];
        ProbeMath.Set(args[2]); ProbeMath.Offsets.Clear(); var b = Run(content, c.Level, c.Modifier, c.Sturdy, false, true); float[] q = [.. ProbeMath.Offsets];
        foreach (float o in p) Console.WriteLine(FormattableString.Invariant($"OFFSET {o:R}"));
        string found = "-";
        for (int i = 0; i < Math.Min(a.Steps!.Count, b.Steps!.Count) && found == "-"; i++)
            foreach ((string x, string y) in a.Steps[i].Split('\t').Zip(b.Steps[i].Split('\t')))
                if (x != y && !x.Contains('/')) { found = $"step {i} {x} | {y[(y.IndexOf('=') + 1)..]}"; break; }
        int k = 0; while (k < Math.Min(p.Length, q.Length) && (p[k] < 0) == (q[k] < 0)) k++;
        if (a.Fingerprint != b.Fingerprint || found != "-")
            Console.WriteLine(FormattableString.Invariant($"RUN {c.Key} {(a.Fingerprint == b.Fingerprint ? "same" : "DIFFERENT")} first discrete: {found}; first side flip: {(k < Math.Min(p.Length, q.Length) ? $"{p[k]:R} | {q[k]:R}" : "-")}"));
    }
}
