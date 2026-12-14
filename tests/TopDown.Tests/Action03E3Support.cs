using System.Text.Json;
using TopDown.Content;
using TopDown.Content.Json;
using TopDown.Core.Presentation.Impacts;
using TopDown.Core.World;
using static TopDown.Tests.TestContent;

namespace TopDown.Tests;

/// <summary>
/// Helpers of the ACTION-03/E3 tests (docs/review/action-03-e3): the charter of the E3 pack, and a world watched by an
/// <see cref="ImpactDirector"/> the way the screen watches it (every event of every step, then one update).
/// </summary>
internal static class Action03E3Support
{
    private static readonly Lazy<ContentDatabase> E3Pack = new(() => Load("action03", "action03e1", "action03e2", "action03e3"));

    internal static ContentDatabase Pack3() => E3Pack.Value;

    internal static string RepositoryRoot
    {
        get
        {
            string? directory = AppContext.BaseDirectory;
            while (directory is not null && !File.Exists(Path.Combine(directory, "TopDown.slnx")))
                directory = Path.GetDirectoryName(directory);
            return directory ?? throw new InvalidOperationException("Repository root not found.");
        }
    }

    internal static ContentDatabase Load(params string[] mods) => ContentLoader.Load(new ContentLoadOptions
    {
        ContentRoot = Path.Combine(RepositoryRoot, "Content"),
        ModsRoot = Path.Combine(RepositoryRoot, "tools", "Prototypes"),
        EnabledMods = [.. mods],
    });

    /// <summary>A fresh copy of the pack's charter, changed by <paramref name="tweak"/>.</summary>
    public static ImpactCharter Charter(Action<ImpactCharter>? tweak = null)
    {
        ImpactCharter copy = JsonSerializer.Deserialize<ImpactCharter>(JsonSerializer.Serialize(Pack3().Impacts!, ContentJson.Options), ContentJson.Options)!;
        tweak?.Invoke(copy);
        return copy;
    }

    /// <summary>A world and the director that watches it; every cue it gives, with the world's time.</summary>
    internal sealed class Show
    {
        public Show(GameWorld world, ImpactCharter? charter = null, int seed = 41)
        {
            World = world;
            Director = new ImpactDirector(charter ?? Charter(), seed);
        }

        public GameWorld World { get; }
        public ImpactDirector Director { get; }
        public List<(float Time, FxCue Cue)> Cues { get; } = new();

        /// <summary>Most cues waiting at the end of any step so far.</summary>
        public int MostPending { get; private set; }

        /// <summary>The events of the last step only (the world keeps them all in the tests).</summary>
        public List<GameEvent> Last { get; private set; } = new();

        private int _seen;

        public void Step(PlayerCommands commands = default)
        {
            World.Step(Dt, commands);
            if (World.Events.Count < _seen) _seen = 0;
            Last = World.Events.Skip(_seen).ToList();
            _seen = World.Events.Count;
            foreach (GameEvent gameEvent in Last) Director.Observe(World, gameEvent);
            Director.Update(World);
            foreach (FxCue cue in Director.Drain()) Cues.Add((World.Time, cue));
            MostPending = Math.Max(MostPending, Director.PendingCount);
        }

        public void Steps(int count)
        {
            for (int i = 0; i < count; i++) Step();
        }

        public IEnumerable<(float Time, FxCue Cue)> Sounds(string prefix) =>
            Cues.Where(c => c.Cue.Kind == FxKind.Sound && c.Cue.Sound!.StartsWith(prefix, StringComparison.Ordinal));

        public IEnumerable<(float Time, FxCue Cue)> Of(FxKind kind, Actor actor) => Cues.Where(c => c.Cue.Kind == kind && c.Cue.Actor == actor);

        /// <summary>The sequences that started at this very step.</summary>
        public List<(Actor Actor, FxMotion Kind)> Started() =>
            Director.Motions.Where(m => m.Start == World.Time).Select(m => (m.Actor, m.Kind)).ToList();
    }

    /// <summary>
    /// <see cref="Action03E1Support.Pair.Fight"/> watched step by step: everybody presses at its rate until the struggle
    /// ends (or <paramref name="until"/>). <paramref name="each"/> runs after every step.
    /// </summary>
    public static void Fight(Action03E1Support.Pair pair, Show show, float first, float second, float defender, float seconds = 30f,
        Func<bool>? until = null, Action? each = null, bool everyStep = false)
    {
        bool contested = pair.Struggle is not null;
        float a = 1f, b = 1f, d = 1f;
        for (int i = 0; i < (int)MathF.Round(seconds / Dt); i++)
        {
            if ((contested && pair.Struggle is null) || until?.Invoke() == true) return;
            var commands = new PlayerCommands();
            if (Tick(ref a, first)) pair.Ground.Press(pair.First);
            if (Tick(ref b, second)) pair.Ground.Press(pair.Second);
            if (everyStep || Tick(ref d, defender))
            {
                if (pair.Defender.IsPlayer) commands.StrugglePressed = true;
                else pair.Ground.Press(pair.Defender);
            }

            show.Step(commands);
            each?.Invoke();
        }
    }

    private static bool Tick(ref float accumulator, float rate)
    {
        bool press = rate > 0f && accumulator >= 1f - 1e-4f;
        if (press) accumulator -= 1f;
        accumulator += rate * Dt;
        return press;
    }

    /// <summary>Everything the game holds that the presentation could change by mistake, for one step.</summary>
    public static string State(GameWorld world, int from = 0)
    {
        var lines = new List<string> { $"t {world.Time:R}" };
        foreach (Actor actor in world.Actors)
        {
            lines.Add($"{actor.Id} {actor.State} {actor.Position.X:R},{actor.Position.Y:R} f{actor.Facing:R} v{actor.Velocity.X:R},{actor.Velocity.Y:R} h{actor.Health:R}"
                      + (actor.Ground is { } g ? $" g{g.Counted}/{g.Lost} e{g.Endurance:R} c{g.Counter}@{g.CounterAt:R}" : ""));
        }

        if (world.Ground is { } ground)
            foreach (var struggle in ground.Struggles) lines.Add($"s {struggle.Attacker.Id}>{struggle.Defender.Id} {struggle.Gauge:R}");
        lines.AddRange(world.Events.Skip(from).Select(e => e.ToString()));
        return string.Join("\n", lines);
    }
}
