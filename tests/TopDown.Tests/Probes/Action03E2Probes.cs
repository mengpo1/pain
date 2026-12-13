using System.Globalization;
using System.Numerics;
using System.Text;
using TopDown.Content;
using TopDown.Core.Definitions;
using TopDown.Core.Ground;
using TopDown.Core.Presentation;
using TopDown.Core.World;

namespace TopDown.Tests.Probes;

/// <summary>
/// ACTION-03/E2 measurement probes (mengpo1/pain#35, review folder docs/review/action-03-e2). Inert in a normal test run:
/// set PAIN_PROBE_OUT to a directory to run them, for instance
/// <c>PAIN_PROBE_OUT=/tmp/probe PAIN_PROBE_TAG=e2 dotnet test tests/TopDown.Tests -c Release --filter Action03E2Probes</c>.
/// They play the E2 pack (tools/Prototypes/action03e2 over action03e1 and action03) with its trial values and the pack's
/// AI (rate 2/s, reaction, irregularity), its preset "e1" as the comparator; fixed seeds, so two runs give the same files.
/// </summary>
public class Action03E2Probes
{
    private const float Dt = 1f / 120f;
    private const int Seeds = 40;

    private static string? Out => Environment.GetEnvironmentVariable("PAIN_PROBE_OUT") is { Length: > 0 } o ? o : null;
    private static string Tag => Environment.GetEnvironmentVariable("PAIN_PROBE_TAG") is { Length: > 0 } t ? t : "run";

    private static void Save(string name, string text)
    {
        Directory.CreateDirectory(Out!);
        File.WriteAllText(Path.Combine(Out!, $"{name}_{Tag}.txt"), text);
    }

    private static string I(FormattableString s) => s.ToString(CultureInfo.InvariantCulture);

    private static ContentDatabase Pack(string rules, Action<GroundSettings>? configure = null)
    {
        ContentDatabase pack = Action03E2PackTests.Pack();
        pack.Definitions.Ground = rules == "e2" ? pack.Ground!.Settings : pack.Ground!.Preset(rules) ?? throw new ArgumentException(rules);
        configure?.Invoke(pack.Definitions.Ground!);
        return pack;
    }

    /// <summary>
    /// A duel: the defender (the player, or the fast rival, an AI of another side) lies conscious, a thug engages in
    /// <paramref name="position"/>. The player presses at <paramref name="playerRate"/>; every AI follows the pack (the
    /// rival at <paramref name="rivalRate"/> when given). Runs until somebody dies or <paramref name="limit"/>.
    /// </summary>
    private static GameWorld Duel(ContentDatabase pack, float playerRate, int seed, bool playerDefends = true, string position = GroundSettings.Mounted,
        float limit = 30f, string weapon = "none", string enemy = "thug", LevelActor? extra = null, Func<GameWorld, bool>? stop = null, bool corner = false, bool phaseAtStruggle = false)
    {
        LevelDefinition level = BodyWidthTests.Copy(pack.Levels["a03e2_retournement"]);
        level.Weapons.Clear();
        level.Actors.Clear();
        level.Player.Position = playerDefends ? new Vector2(8f, 5f) : new Vector2(2f, 2f);
        if (corner)
        {
            // A corridor one tile high along the room's top wall: no room beside the body.
            level.Map = [.. level.Map.Select((row, y) => y is >= 2 and <= 8 && y != 5 ? new string('#', row.Length) : row)];
        }
        level.Player.WeaponId = LevelBuilder.NoWeapon;
        level.Actors.Add(new LevelActor { Id = "a0", Definition = enemy, Behavior = AiBehavior.Dormant, WeaponId = weapon, Position = corner ? new Vector2(8.7f, 5f) : new Vector2(8.7f, 4.7f) });
        if (!playerDefends)
            level.Actors.Add(new LevelActor { Id = "rival", Definition = "a03e2_rival", Position = new Vector2(8f, 5f), Behavior = AiBehavior.Dormant, WeaponId = LevelBuilder.NoWeapon });
        if (extra is not null) level.Actors.Add(extra);
        GameWorld world = GameWorld.Create(level, pack.Definitions, seed);
        world.Ground!.PreferOverride = position;
        Actor first = world.Actors[1], defender = playerDefends ? world.Player : world.Actors.First(a => a.Definition.Id == "a03e2_rival");
        world.Combat.ApplyHit(defender, new Hit(0f, "thrown", true, 2f, Vector2.UnitX, 0f, null, HitMethod.Thrown));
        defender.Velocity = Vector2.Zero;
        // In the corridor, the body lies along it (its sides against the walls).
        if (corner) defender.Facing = 0f;
        if (!world.Combat.TryExecute(first)) throw new InvalidOperationException("The attacker could not start.");
        float budget = 1f;
        bool phased = !phaseAtStruggle;
        while (world.Time < limit && first.IsAlive && defender.IsAlive && stop?.Invoke(world) != true)
        {
            // Same phase as an AI: the first press when the struggle begins.
            if (!phased && world.Ground.StruggleOf(defender) is not null)
            {
                phased = true;
                budget = 1f;
            }

            var commands = new PlayerCommands { AimTarget = world.Player.Position + Vector2.UnitX };
            if (playerRate > 0f && budget >= 1f - 1e-4f)
            {
                commands.StrugglePressed = true;
                budget -= 1f;
            }

            world.Step(Dt, commands);
            budget += playerRate * Dt;
        }

        return world;
    }

    // --- e2_1: configurations ---

    [Fact]
    public void Pairs_E1_and_E2()
    {
        if (Out is null) return;
        var text = new StringBuilder();
        text.AppendLine("ACTION-03/E2 - configuration a pair takes, E1 (preset e1) and E2, two unarmed thugs on the player.");
        text.AppendLine("Ordered as the pack lists them for the first attacker's position; 'prefer' = what the settings, V or --ground-duo ask for.");
        text.AppendLine();
        foreach ((string label, string position, string? prefer) in new[]
                 {
                     ("lateral first, no preference", GroundSettings.Lateral, (string?)null),
                     ("astride first, no preference", GroundSettings.Mounted, null),
                     ("lateral first, prefer doubleHold", GroundSettings.Lateral, DuoSettings.DoubleHold),
                     ("astride first, prefer doubleHold", GroundSettings.Mounted, DuoSettings.DoubleHold),
                     ("lateral first, prefer holdAndStrike", GroundSettings.Lateral, DuoSettings.HoldAndStrike),
                 })
        {
            string Config(string rules)
            {
                ContentDatabase pack = Pack(rules);
                LevelDefinition level = BodyWidthTests.Copy(pack.Levels["a03e2_duo"]);
                level.Weapons.Clear();
                GameWorld world = GameWorld.Create(level, pack.Definitions, 1);
                world.Ground!.PreferOverride = position;
                world.Ground.PreferDuoOverride = prefer;
                world.Combat.ApplyHit(world.Player, new Hit(0f, "thrown", true, 2f, -Vector2.UnitX, 0f, null, HitMethod.Thrown));
                for (int i = 0; i < 120 * 8 && world.Ground.DuoOf(world.Player) is null && world.Player.IsAlive; i++)
                    world.Step(Dt, new PlayerCommands { AimTarget = world.Player.Position + Vector2.UnitX });
                return world.Ground.DuoOf(world.Player)?.Configuration ?? "(no pair)";
            }

            text.AppendLine(I($"  {label,-38} E1: {Config("e1"),-14} E2: {Config("e2")}"));
        }

        GroundSettings e2 = Pack("e2").Definitions.Ground!;
        text.AppendLine();
        text.AppendLine(I($"Key V in E2 cycles: free -> {string.Join(" -> ", DuoSettings.Known.Where(e2.Duo.IsAllowed))} -> free (E1: also doubleHold)."));
        Save("e2_1_duos", text.ToString());
    }

    // --- e2_2: the low blow's feedback ---

    [Fact]
    public void Low_blow_feedback()
    {
        if (Out is null) return;
        var text = new StringBuilder();
        text.AppendLine("ACTION-03/E2 - the low blow (kneel): what the simulation announces and when, the noises the AI can hear,");
        text.AppendLine("and the variants the presentation plays. Player defends from the side at 6/s against one unarmed thug");
        text.AppendLine("(leg injury chance set to 0 for this measure).");
        text.AppendLine();
        foreach (string rules in new[] { "e1", "e2" })
        {
            // The rare lasting leg injury (10 %) is left out here: this is about the kneeling counter.
            ContentDatabase pack = Pack(rules, s => s.Counters.Leg.Chance = 0f);
            var times = new List<(float, string)>();
            int noises = 0;
            GameWorld? seen = null;
            GameWorld world = Duel(pack, 6f, 1, position: GroundSettings.Lateral, limit: 12f, stop: w =>
            {
                seen = w;
                foreach (GameEvent e in w.Events)
                {
                    switch (e)
                    {
                        case NoiseMade: noises++; break;
                        case CounterAttack c: times.Add((w.Time, $"counter {c.Kind}")); break;
                        case CounterRecovered r: times.Add((w.Time, $"recovered {r.Kind}")); break;
                        case StruggleEnded s: times.Add((w.Time, $"struggle {s.Outcome}")); break;
                    }
                }

                w.ClearEvents();
                return false;
            });
            text.AppendLine(I($"[{rules}] noises heard by the AI in 12 s: {noises}"));
            float? kneel = times.FirstOrDefault(t => t.Item2 == "counter kneel").Item1;
            foreach ((float t, string what) in times)
            {
                string after = kneel is > 0f && t > kneel ? I($"  (+{t - kneel.Value:0.000} s)") : "";
                text.AppendLine(I($"    {t,6:0.000} s  {what}{after}"));
            }
            GroundSettings s = pack.Definitions.Ground!;
            text.AppendLine(I($"    recovery phase (pose) from +{s.Counters.Kneel.Seconds - s.Counters.Kneel.RecoverSeconds:0.00} s to +{s.Counters.Kneel.Seconds:0.00} s; recoverSeconds = {s.Counters.Kneel.RecoverSeconds}"));
            text.AppendLine();
        }

        FeedbackCueSettings cue = Pack("e2").Definitions.Ground!.Feedback["counter.kneel"];
        var picker = new CuePicker();
        text.AppendLine("Variants over 12 low blows 1 s apart (impact + voice), then 3 within 0.5 s (only the first sounds):");
        for (int i = 0; i < 12; i++) text.AppendLine(I($"    {i,2}: {string.Join(" + ", picker.Pick("counter.kneel", cue, false, i))}"));
        foreach (float t in new[] { 20f, 20.2f, 20.45f })
        {
            string ids = string.Join(" + ", picker.Pick("counter.kneel", cue, false, t));
            text.AppendLine(I($"    t={t,5:0.00}: {(ids.Length > 0 ? ids : "(nothing: too soon)")}"));
        }
        Save("e2_2_coup_bas", text.ToString());
    }

    // --- e2_3: the player's reversal, by cadence ---

    [Fact]
    public void Player_reversal_by_cadence()
    {
        if (Out is null) return;
        var text = new StringBuilder();
        text.AppendLine("ACTION-03/E2 - the player on the floor, one unarmed thug astride (AI 2/s, reaction and irregularity of the pack),");
        text.AppendLine(I($"{Seeds} seeds, the player presses evenly at the given rate all along, 30 s at most."));
        text.AppendLine("E1 (preset e1): projection when the player wins. E2 contextual: reversal, then the new struggle at the same rate.");
        text.AppendLine();
        foreach (float rate in new[] { 2f, 3f, 4f, 5f, 6f, 8f, 10f })
        {
            foreach (string rules in new[] { "e1", "e2" })
            {
                int reversed = 0, thugDied = 0, playerDied = 0, freed = 0, chainMax = 0;
                var toWin = new List<float>();
                var toEnd = new List<float>();
                for (int seed = 1; seed <= Seeds; seed++)
                {
                    GameWorld world = Duel(Pack(rules), rate, seed, limit: 30f, stop: w => w.Events.OfType<StruggleEnded>().Any(e => e.Outcome == StruggleOutcome.DefenderBrokeFree));
                    var events = world.Events;
                    if (events.OfType<Reversed>().Any()) reversed++;
                    chainMax = Math.Max(chainMax, events.OfType<Reversed>().Select(r => r.Chain).DefaultIfEmpty(0).Max());
                    if (!world.Actors[1].IsAlive) thugDied++;
                    if (!world.Player.IsAlive) playerDied++;
                    if (events.OfType<StruggleEnded>().Any(e => e.Outcome == StruggleOutcome.DefenderBrokeFree)) freed++;
                    toEnd.Add(world.Time);
                }

                text.AppendLine(I($"  {rate,4}/s {rules}: reversed {reversed,2}/{Seeds}  thug dead {thugDied,2}  player dead {playerDied,2}  someone broke free {freed,2}  longest chain {chainMax}  mean end {toEnd.Average(),5:0.00} s"));
            }
        }

        Save("e2_3_retournement_joueur", text.ToString());
    }

    // --- e2_4: see-saw, AI against AI ---

    [Fact]
    public void See_saw_between_two_AI()
    {
        if (Out is null) return;
        var text = new StringBuilder();
        text.AppendLine("ACTION-03/E2 - see-saw: the rival (an AI of another side) on the floor, a thug astride, both AI of the pack");
        text.AppendLine(I($"(reaction, irregularity +/-15 %), at the given rates; {Seeds} seeds, 120 s at most. Reversals per duel, and how it ends."));
        text.AppendLine("maxChain 2 = the pack (a 3rd reversal within 10 s gives the projection); 0 = no limit (preset retournement-sans-limite).");
        text.AppendLine();
        foreach ((float rival, float thug) in new[] { (2f, 2f), (3f, 3f), (4f, 4f), (2.5f, 2f), (3f, 2f), (4f, 2f) })
        {
            foreach (int chain in new[] { 2, 0 })
            {
                var counts = new List<int>();
                int ended = 0, projected = 0;
                var ends = new List<float>();
                for (int seed = 1; seed <= Seeds; seed++)
                {
                    ContentDatabase pack = Pack("e2", s =>
                    {
                        s.Counters.Reversal.MaxChain = chain;
                        s.Actors["a03e2_rival"] = new ActorGroundSettings { PressRate = rival };
                        s.Actors["thug"] = new ActorGroundSettings { PressRate = thug };
                    });
                    GameWorld world = Duel(pack, 0f, seed, playerDefends: false, limit: 120f,
                        stop: w => w.Events.OfType<StruggleEnded>().Any(e => e.Outcome == StruggleOutcome.DefenderBrokeFree));
                    counts.Add(world.Events.OfType<Reversed>().Count());
                    if (world.Time < 120f - 1e-3f) { ended++; ends.Add(world.Time); }
                    if (world.Events.OfType<CounterAttack>().Any(c => c.Kind == CounterSettings.ProjectionName)) projected++;
                }

                string end = ends.Count == 0 ? "  -  " : I($"{ends.Average(),6:0.0}");
                text.AppendLine(I($"  rival {rival}/s vs thug {thug}/s, maxChain {chain}: reversals mean {counts.Average(),4:0.0} max {counts.Max(),2}; decided {ended,2}/{Seeds} (mean {end} s), by projection {projected,2}"));
            }
        }

        // The worst case: each side presses fast (8/s) only while it defends, never while it attacks. Scripted presses for
        // both (the AI's own rate set to 0), the player against a thug, 60 s.
        text.AppendLine();
        text.AppendLine("Worst case, scripted: each one presses 8/s only while it is the defender (the player and a thug), 60 s:");
        foreach (int chain in new[] { 2, 0 })
        {
            ContentDatabase pack = Pack("e2", s =>
            {
                s.Counters.Reversal.MaxChain = chain;
                s.Actors["thug"] = new ActorGroundSettings { PressRate = 0f };
            });
            float a = 1f, p = 1f;
            Actor? thug = null;
            GameWorld world = Duel(pack, 0f, 1, limit: 60f, stop: w =>
            {
                thug ??= w.Actors[1];
                GroundSystem g = w.Ground!;
                if (g.StruggleOf(thug) is { } st && st.Defender == thug && a >= 1f - 1e-4f) { g.Press(thug); a -= 1f; }
                a = MathF.Min(1f, a + 8f * Dt);
                p = MathF.Min(1f, p + 8f * Dt);
                if (g.StruggleOf(w.Player) is { } own && own.Defender == w.Player && p >= 1f - 1e-4f) { g.Press(w.Player); p -= 1f; }
                return w.Events.OfType<StruggleEnded>().Any(e => e.Outcome == StruggleOutcome.DefenderBrokeFree);
            });
            int reversals = world.Events.OfType<Reversed>().Count();
            string end = world.Events.OfType<CounterAttack>().LastOrDefault() is { Kind: not CounterSettings.ReversalName } last ? $"ended by {last.Kind} at {world.Time:0.00} s" : "still going at 60 s";
            text.AppendLine(I($"  maxChain {chain}: {reversals} reversals, {end}"));
        }

        Save("e2_4_boucles", text.ToString());
    }

    // --- e2_5: same rules for the player and the AI ---

    [Fact]
    public void Player_and_AI_reverse_alike()
    {
        if (Out is null) return;
        var text = new StringBuilder();
        text.AppendLine("ACTION-03/E2 - the same duel astride, defended by the player or by an AI (the rival), pressing at the same even");
        text.AppendLine("rate, the thug at 2/s without irregularity: time from the fall to the reversal, and the new struggle's start.");
        text.AppendLine();
        foreach (float rate in new[] { 4f, 6f, 10f })
        {
            float? Reversal(bool player)
            {
                ContentDatabase pack = Pack("e2", s =>
                {
                    s.Ai.Jitter = 0f;
                    s.Actors["a03e2_rival"] = new ActorGroundSettings { PressRate = rate, Reaction = 0f };
                });
                float at = float.NaN;
                Duel(pack, player ? rate : 0f, 1, playerDefends: player, limit: 20f, phaseAtStruggle: true, stop: w =>
                {
                    if (w.Events.OfType<Reversed>().Any()) at = w.Time;
                    return !float.IsNaN(at);
                });
                return float.IsNaN(at) ? null : at;
            }

            text.AppendLine(I($"  {rate,4}/s: player reverses at {Reversal(true):0.000} s, AI at {Reversal(false):0.000} s"));
        }

        text.AppendLine();
        text.AppendLine("Both start pressing when the struggle begins (the AI's reaction is set to 0, the player's rhythm is phased on it).");
        text.AppendLine("A difference of one step (8 ms) at most comes from the scheduling of the AI's presses, as in E1.");
        Save("e2_5_symetrie", text.ToString());
    }

    // --- e2_6: fallbacks ---

    [Fact]
    public void Fallbacks()
    {
        if (Out is null) return;
        var text = new StringBuilder();
        text.AppendLine("ACTION-03/E2 - when the reversal cannot be done: what happens instead. The player defends at 8/s, contextual mode.");
        text.AppendLine();
        void Row(string label, GameWorld world)
        {
            string declined = string.Join(",", world.Events.OfType<ReversalDeclined>().Select(d => d.Reason));
            string counters = string.Join("+", world.Events.OfType<CounterAttack>().Select(c => c.Kind));
            text.AppendLine(I($"  {label,-44} reversed {world.Events.OfType<Reversed>().Count()}  declined [{declined}]  counters [{counters}]"));
        }

        Func<GameWorld, bool> once = w => w.Events.OfType<StruggleEnded>().Any(e => e.Outcome is StruggleOutcome.DefenderBrokeFree or StruggleOutcome.DefenderReversed);
        Row("duel astride (reference)", Duel(Pack("e2"), 8f, 1, stop: once));
        Row("from the side (kick): not astride", Duel(Pack("e2"), 8f, 1, position: GroundSettings.Lateral, stop: once));
        Row("knife astride (the thug drops it)", Duel(Pack("e2"), 8f, 1, weapon: "knife", stop: once));
        Row("brute (its blows are from the side only)", Duel(Pack("e2"), 10f, 1, enemy: "brute", stop: once));
        Row("a free thug 1.2 tiles away (third party)", Duel(Pack("e2"), 8f, 1, stop: once,
            extra: new LevelActor { Id = "near", Definition = "thug", Behavior = AiBehavior.Dormant, WeaponId = LevelBuilder.NoWeapon, Position = new Vector2(8f, 6.2f) }));
        // The shipped walls are thinner than a tile (their body width): a corridor one tile high still leaves 24 units.
        Row("corridor one tile high, body along it", Duel(Pack("e2"), 8f, 1, stop: once, corner: true));
        Row("same corridor, room set to 40 units", Duel(Pack("e2", s => s.Counters.Reversal.Room = 40f), 8f, 1, stop: once, corner: true));
        Row("preset e1", Duel(Pack("e1"), 8f, 1, stop: once));
        Row("explicit mode, not asked", Duel(Pack("e2", s => s.Counters.Reversal.ModeByLevel["a03e2_retournement"] = ReversalSettings.Explicit), 8f, 1, stop: once));
        Save("e2_6_replis", text.ToString());
    }
}
