using System.Diagnostics;
using System.Globalization;
using System.Numerics;
using System.Text;
using TopDown.Core.Ground;
using TopDown.Core.Presentation.Impacts;
using TopDown.Core.World;
using static TopDown.Tests.Action03E1Support;
using static TopDown.Tests.Action03E2Support;
using static TopDown.Tests.Action03E3Support;

namespace TopDown.Tests.Probes;

/// <summary>
/// ACTION-03/E3 measurement probes (mengpo1/pain#41, review folder docs/review/action-03-e3). Inert in a normal test run:
/// set PAIN_PROBE_OUT to a directory to run them, for instance
/// <c>PAIN_PROBE_OUT=/tmp/probe PAIN_PROBE_TAG=e3 dotnet test tests/TopDown.Tests -c Release --filter Action03E3Probes</c>.
/// They watch duels of the E2 rules with the charter of the E3 pack (tools/Prototypes/action03e3/impacts.json), the way
/// the screen does (every event, then one update per step of 1/120 s); fixed seeds, so two runs give the same files,
/// except the costs of e3_3 (machine time).
/// </summary>
public class Action03E3Probes
{
    private const float Step = 1f / 120f;

    private static string? Out => Environment.GetEnvironmentVariable("PAIN_PROBE_OUT") is { Length: > 0 } o ? o : null;
    private static string Tag => Environment.GetEnvironmentVariable("PAIN_PROBE_TAG") is { Length: > 0 } t ? t : "run";

    private static void Save(string name, string text)
    {
        Directory.CreateDirectory(Out!);
        File.WriteAllText(Path.Combine(Out!, $"{name}_{Tag}.txt"), text);
    }

    private static string I(FormattableString s) => s.ToString(CultureInfo.InvariantCulture);

    private static (Pair Pair, Show Show, float At, List<GameEvent> Events) Release(Pair pair, Func<List<GameEvent>, bool> decided)
    {
        pair.Begin();
        var show = new Show(pair.World);
        float at = float.NaN;
        List<GameEvent> events = [];
        Fight(pair, show, 0f, 0f, 8f, until: () => !float.IsNaN(at), each: () =>
        {
            if (!decided(show.Last)) return;
            at = pair.World.Time;
            events = show.Last;
        });
        return (pair, show, at, events);
    }

    /// <summary>
    /// e3_1: every release, from the event that decides it: the first drawn step, the end of the hold (accent), the end
    /// of the drawn sequence of each character, and each sound, flash, jolt and puff of dust (ms after the event).
    /// </summary>
    [Fact]
    public void E3_1_latency_and_durations()
    {
        if (Out is null) return;
        var cases = new (string Name, Func<Pair> Make, Func<List<GameEvent>, bool> Decided)[]
        {
            ("coup bas (kneel)", () => new Pair(join: false, configure: E2(ReversalSettings.Off)), e => e.OfType<CounterAttack>().Any()),
            ("coup bas sans repère E2", () => new Pair(join: false, configure: E2(ReversalSettings.Off, s => s.Feedback.Clear())), e => e.OfType<CounterAttack>().Any()),
            ("projection", () => Astride(reversal: ReversalSettings.Off), e => e.OfType<CounterAttack>().Any()),
            ("jambe (leg)", () => new Pair(join: false, configure: E2(ReversalSettings.Off, s => s.Counters.Leg.Chance = 1f)), e => e.OfType<CounterAttack>().Any()),
            ("retournement, joueur dessous", () => Astride(), e => e.OfType<Reversed>().Any()),
            ("retournement, IA dessous", () => Astride(playerDefends: false), e => e.OfType<Reversed>().Any()),
            ("duo latéraux", () => new Pair(configuration: DuoSettings.LateralPair, configure: E2(ReversalSettings.Off)), e => e.OfType<CounterAttack>().Count() == 2),
            ("duo maintien et frappeur", () => new Pair(configuration: DuoSettings.HoldAndStrike, configure: E2(ReversalSettings.Off)), e => e.OfType<CounterAttack>().Count() >= 1),
        };
        var sb = new StringBuilder("# e3_1 latence et durées (ms après l'événement de la simulation, pas de 1/120 s)\n");
        foreach ((string name, Func<Pair> make, Func<List<GameEvent>, bool> decidedBy) in cases)
        {
            (Pair pair, Show show, float at, List<GameEvent> events) = Release(make(), decidedBy);
            sb.AppendLine(I($"\n## {name}  (événements : {string.Join(", ", events.Where(e => e is CounterAttack or Reversed).Select(Describe))})"));
            var firstDrawn = new Dictionary<Actor, float>();
            var lastDrawn = new Dictionary<Actor, float>();
            var kinds = show.Director.Motions.Where(m => m.Start == at).ToList();
            foreach ((Actor actor, FxMotion kind, _) in kinds) sb.AppendLine(I($"séquence : {Who(pair, actor)} {kind}"));
            for (int i = 0; i <= 120; i++)
            {
                float t = pair.World.Time;
                foreach ((Actor actor, _, _) in kinds)
                {
                    if (show.Director.Of(actor, t).IsNone) continue;
                    firstDrawn.TryAdd(actor, t);
                    lastDrawn[actor] = t;
                }

                if (i < 120) show.Step();
            }

            foreach (Actor actor in kinds.Select(k => k.Actor).Distinct())
            {
                string first = firstDrawn.TryGetValue(actor, out float f) ? I($"{(f - at) * 1000f:0}") : "—";
                string last = lastDrawn.TryGetValue(actor, out float l) ? I($"{(l - at) * 1000f + Step * 1000f:0}") : "—";
                sb.AppendLine(I($"{Who(pair, actor)} : dessiné dès {first} ms (latence {(firstDrawn.ContainsKey(actor) ? "0 pas" : "—")}), fin à {last} ms"));
            }

            foreach ((float time, FxCue cue) in show.Cues.Where(c => c.Time >= at && c.Time <= at + 1f))
                sb.AppendLine(I($"  +{(time - at) * 1000f,4:0} ms {cue.Kind,-5} {cue.Sound ?? ""} {Who(pair, cue.Actor)}{(cue.Kind == FxKind.Shake ? I($" {cue.Amount:0.#} u{(cue.Player ? "" : " (sans joueur : ignorée)")}") : "")}"));
        }

        Save("e3_1_latence_durees", sb.ToString());
    }

    private static string Describe(GameEvent e) => e switch
    {
        CounterAttack c => $"contre-attaque {c.Kind}",
        Reversed r => $"retournement #{r.Chain}",
        _ => e.GetType().Name,
    };

    private static string Who(Pair pair, Actor actor) =>
        actor == pair.Defender ? (actor.IsPlayer ? "défenseur (joueur)" : "défenseur (IA)") : actor == pair.First ? "attaquant 1" : actor == pair.Second ? "attaquant 2" : $"#{actor.Id}";

    /// <summary>
    /// e3_2: the rhythm of a struggle by cadence (the defender presses, the attacker at 3/s): presses counted and lost,
    /// sequences shown, reach of the tries, sounds asked for, played and dropped, most in a window, most cues waiting.
    /// </summary>
    [Fact]
    public void E3_2_rhythm_and_sound_ceiling()
    {
        if (Out is null) return;
        var sb = new StringBuilder("# e3_2 rythme et plafond sonore (5 s ou fin de la lutte)\n");
        sb.AppendLine("cas | cadence/s | appuis comptés déf. | perdus déf. | oppositions | tentatives att. | portée max u | sons demandés | joués | abandonnés | max/fenêtre | max en attente");
        foreach ((string name, string? configuration) in new[] { ("duel latéral", (string?)null), ("duo latéraux", DuoSettings.LateralPair), ("duo maintien+frappeur", DuoSettings.HoldAndStrike) })
        {
            foreach (float rate in new[] { 2f, 4f, 6f, 8f, 10f, 30f, 120f })
            {
                var pair = configuration is null
                    ? new Pair(join: false, configure: E2(ReversalSettings.Off))
                    : new Pair(configuration: configuration, configure: E2(ReversalSettings.Off));
                pair.Begin();
                var show = new Show(pair.World, Charter(c => c.Rhythm.Tremble = 0f));
                int opposes = 0, tries = 0;
                float reach = 0f;
                int before = pair.Defender.Ground!.Counted, lostBefore = pair.Defender.Ground.Lost;
                Fight(pair, show, 3f, configuration is null ? 0f : 3f, rate, seconds: 5f, everyStep: rate >= 120f, each: () =>
                {
                    foreach ((Actor actor, FxMotion kind) in show.Started())
                    {
                        if (kind == FxMotion.Oppose) opposes++;
                        if (kind is FxMotion.Jab or FxMotion.Hold) tries++;
                        if (kind is FxMotion.Jab or FxMotion.Hold or FxMotion.Oppose)
                            reach = MathF.Max(reach, show.Director.Of(actor, pair.World.Time + show.Director.Charter.Rhythm.Rise).Offset.Length());
                    }
                });
                show.Steps(120);
                FxStats stats = show.Director.Stats;
                sb.AppendLine(I($"{name} | {(rate >= 120f ? "chaque pas" : rate.ToString(CultureInfo.InvariantCulture))} | {pair.Defender.Ground.Counted - before} | {pair.Defender.Ground.Lost - lostBefore} | {opposes} | {tries} | {reach:0.00} | {stats.Requested} | {stats.Played} | {stats.Dropped} | {stats.MostInWindow} | {show.MostPending}"));
            }
        }

        Save("e3_2_rythme", sb.ToString());
    }

    /// <summary>
    /// e3_3: the cost of the presentation per step (Observe + Update) and per drawn frame (Of for every character), in a
    /// pair struggle at the cadence ceiling: mean and worst over the run, in microseconds, on this machine.
    /// </summary>
    [Fact]
    public void E3_3_cost_per_frame()
    {
        if (Out is null) return;
        var stepTimes = new List<double>();
        var drawTimes = new List<double>();
        var clock = new Stopwatch();
        for (int run = 0; run < 20; run++)
        {
            var pair = new Pair(configuration: DuoSettings.LateralPair, configure: E2(ReversalSettings.Off));
            pair.Begin();
            var director = new ImpactDirector(Charter());
            int seen = 0;
            float a = 1f, b = 1f, d = 1f;
            for (int i = 0; i < 120 * 4; i++)
            {
                var commands = new PlayerCommands();
                if ((a += 10f * Step) >= 1f) { a -= 1f; pair.Ground.Press(pair.First); }
                if ((b += 10f * Step) >= 1f) { b -= 1f; pair.Ground.Press(pair.Second); }
                if ((d += 10f * Step) >= 1f) { d -= 1f; commands.StrugglePressed = true; }
                pair.World.Step(Step, commands);
                clock.Restart();
                for (int e = seen; e < pair.World.Events.Count; e++) director.Observe(pair.World, pair.World.Events[e]);
                seen = pair.World.Events.Count;
                director.Update(pair.World);
                director.Drain();
                clock.Stop();
                if (run > 0) stepTimes.Add(clock.Elapsed.TotalMicroseconds);
                clock.Restart();
                foreach (Actor actor in pair.World.Actors) director.Of(actor, pair.World.Time);
                clock.Stop();
                if (run > 0) drawTimes.Add(clock.Elapsed.TotalMicroseconds);
            }
        }

        string Line(string what, List<double> times)
        {
            times.Sort();
            return I($"{what} : moyenne {times.Average():0.0} µs, médiane {times[times.Count / 2]:0.0} µs, 99e centile {times[(int)(times.Count * 0.99)]:0.0} µs, pire {times[^1]:0.0} µs ({times.Count} mesures)");
        }

        Save("e3_3_cout", "# e3_3 coût de la présentation (duo latéraux, 10 appuis/s chacun, 19 × 4 s mesurées, après une passe de chauffe)\n"
                           + "# temps machine : varie d'une machine et d'une exécution à l'autre ; budget d'une image à 60 i/s : 16 667 µs\n"
                           + Line("par pas de simulation (Observe + Update + Drain)", stepTimes) + "\n"
                           + Line("par image dessinée (Of pour chaque personnage)", drawTimes) + "\n");
    }

    /// <summary>e3_4: what cuts a sequence, and how fast: what is still drawn and still to sound one step later.</summary>
    [Fact]
    public void E3_4_interruptions()
    {
        if (Out is null) return;
        var sb = new StringBuilder("# e3_4 interruptions (un pas après la cause ; « dessin » = le personnage est-il encore déplacé)\n");
        sb.AppendLine("# « mort » et « relevé » : les repères restants appartiennent à la cible du coup (l'attaquant à genoux), pas au mort ; ils jouent normalement.\n" + "cause | sur | séquences restantes | dessin | repères en attente avant → après | annulées");

        void Case(string cause, string on, Func<Pair> make, Func<List<GameEvent>, bool> decided, Action<Pair> act, Func<Pair, Actor> target)
        {
            (Pair pair, Show show, _, _) = Release(make(), decided);
            int pending = show.Director.PendingCount;
            act(pair);
            bool rise = cause.StartsWith("relevé", StringComparison.Ordinal);
            ActorState before = target(pair).State;
            show.Step(new PlayerCommands { StrugglePressed = rise });
            // Getting up: the player keeps pressing until its state really changes (at most 20 steps).
            for (int i = 0; i < 20 && rise && target(pair).State == before; i++)
                show.Step(new PlayerCommands { StrugglePressed = true });
            Actor actor = target(pair);
            sb.AppendLine(I($"{cause} | {on} | {show.Director.Motions.Count(m => m.Actor == actor)} | {(show.Director.Of(actor, pair.World.Time).IsNone ? "non" : "OUI")} | {pending} → {show.Director.PendingCount} | {show.Director.Stats.Cancelled}"));
        }

        Func<Pair> lowBlow = () => new Pair(join: false, configure: E2(ReversalSettings.Off));
        Func<List<GameEvent>, bool> counter = e => e.OfType<CounterAttack>().Any();
        Case("tir d'un tiers (5 pv)", "attaquant à genoux", lowBlow, counter,
            p => p.World.Combat.ApplyHit(p.First, new Hit(5f, "bullet", false, 0f, Vector2.UnitY, 0f, p.Second, HitMethod.Firearm)), p => p.First);
        Case("mort (tir)", "défenseur qui frappe", lowBlow, counter,
            p => p.World.Combat.ApplyHit(p.Defender, new Hit(1000f, "bullet", false, 0f, Vector2.UnitY, 0f, p.Second, HitMethod.Firearm)), p => p.Defender);
        Case("relevé (changement d'état)", "défenseur qui frappe", lowBlow, counter, _ => { }, p => p.Defender);
        Case("tir d'un tiers", "corps projeté en vol", () => Astride(reversal: ReversalSettings.Off), counter,
            p => p.World.Combat.ApplyHit(p.First, new Hit(5f, "bullet", false, 0f, Vector2.UnitY, 0f, p.Second, HitMethod.Firearm)), p => p.First);
        Case("tir d'un tiers", "roulé du retournement", () => Astride(), e => e.OfType<Reversed>().Any(),
            p => p.World.Combat.ApplyHit(p.First, new Hit(5f, "bullet", false, 0f, Vector2.UnitY, 0f, p.Second, HitMethod.Firearm)), p => p.First);

        // Release: the attacker is shot dead in the middle of the struggle; the defender's push back stops with it.
        {
            var pair = new Pair(join: false, configure: E2(ReversalSettings.Off));
            pair.Begin();
            var show = new Show(pair.World);
            Fight(pair, show, 0f, 0f, 6f, seconds: 1f, until: () => show.Director.Motions.Any(m => m.Kind == FxMotion.Oppose));
            pair.World.Combat.ApplyHit(pair.First, new Hit(1000f, "bullet", false, 0f, Vector2.UnitY, 0f, null, HitMethod.Firearm));
            show.Step();
            sb.AppendLine(I($"libération (attaquant tué) | défenseur qui s'oppose | {show.Director.Motions.Count(m => m.Actor == pair.Defender)} | {(show.Director.Of(pair.Defender, pair.World.Time).IsNone ? "non" : "OUI")} | — | {show.Director.Stats.Cancelled}"));
        }

        Save("e3_4_interruptions", sb.ToString());
    }

    /// <summary>e3_5: the E2 game and the E3 game (watched) on the same inputs, scene by scene: steps compared, differences, cues.</summary>
    [Fact]
    public void E3_5_same_game()
    {
        if (Out is null) return;
        var sb = new StringBuilder("# e3_5 même partie E2 / E3 (20 s, mêmes entrées, graine 7919 ; le joueur presse sous un attaquant)\n");
        sb.AppendLine("scène | cadence/s | pas comparés | différences | contre-attaques | retournements | repères E3 (sons, secousses, poussières, éclairs)");
        ContentDatabaseHolder e2 = new(Load("action03", "action03e1", "action03e2"));
        foreach ((string scene, float rate) in new[] { ("a03e2_coup_bas", 2f), ("a03e2_coup_bas", 6f), ("a03e2_coup_bas", 30f), ("a03e2_retournement", 2f),
                     ("a03e2_retournement", 6f), ("a03e2_retournement", 30f), ("a03e2_duo", 6f), ("a03e2_duo", 30f), ("a03e2_retournement_ia", 0f),
                     ("a03e2_coin", 6f), ("a03e2_armes", 6f), ("a03e2_tiers", 6f) })
        {
            string before = Action03E3PackTests.Play(e2.Content, scene, rate, watched: false, seconds: 20f);
            List<(float, FxCue)> cues = [];
            string after = Action03E3PackTests.Play(Pack3(), scene, rate, watched: true, each: s => cues = s.Cues, seconds: 20f);
            string[] a = before.Split('\n'), b = after.Split('\n');
            int differences = a.Zip(b).Count(p => p.First != p.Second) + Math.Abs(a.Length - b.Length);
            int steps = a.Count(l => l.StartsWith("t ", StringComparison.Ordinal));
            sb.AppendLine(I($"{scene} | {rate} | {steps} | {differences} | {a.Count(l => l.StartsWith("CounterAttack", StringComparison.Ordinal))} | {a.Count(l => l.StartsWith("Reversed", StringComparison.Ordinal))} | {cues.Count(c => c.Item2.Kind == FxKind.Sound)}, {cues.Count(c => c.Item2.Kind == FxKind.Shake)}, {cues.Count(c => c.Item2.Kind == FxKind.Dust)}, {cues.Count(c => c.Item2.Kind == FxKind.Flash)}"));
        }

        Save("e3_5_meme_partie", sb.ToString());
    }

    private sealed record ContentDatabaseHolder(TopDown.Content.ContentDatabase Content);
}
