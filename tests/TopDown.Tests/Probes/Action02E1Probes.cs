using System.Globalization;
using System.Numerics;
using System.Text;
using TopDown.Content;
using TopDown.Core.Definitions;
using TopDown.Core.Fairness;
using TopDown.Core.Geometry;
using TopDown.Core.World;

namespace TopDown.Tests.Probes;

/// <summary>
/// Measures of ACTION-02/E1 (mengpo1/pain#30, docs/review/action-02-e1): variant D against A, with a model of the
/// camera as drawn (view at rest of each screen, whole or exact zoom, follow, lean toward the cursor and its
/// bounds). Inert in a normal test run: set PAIN_PROBE_OUT to a directory to run them, for instance
/// <c>PAIN_PROBE_OUT=/tmp/probe dotnet test tests/TopDown.Tests -c Release --filter Action02E1Probes</c>.
/// Fixed seeds: two runs give the same files (the cost table aside).
/// </summary>
public class Action02E1Probes
{
    private const float Dt = Action02Support.Dt;
    private const float Body = 10f;

    private static string? Out => Environment.GetEnvironmentVariable("PAIN_PROBE_OUT") is { Length: > 0 } o ? o : null;

    private static void Save(string name, string text)
    {
        Directory.CreateDirectory(Out!);
        File.WriteAllText(Path.Combine(Out!, name + ".txt"), text);
    }

    private static string I(FormattableString s) => s.ToString(CultureInfo.InvariantCulture);

    private static ContentDatabase Content => Action02Support.LoadPrototype();

    private static FairnessSettings Settings(FairnessVariant variant, Action<FairnessSettings>? change = null)
    {
        FairnessSettings settings = Action02Support.Variant(Content.Fairness!.Settings, variant);
        change?.Invoke(settings);
        return settings;
    }

    /// <summary>Screens of the study: name, back buffer size.</summary>
    internal static readonly (string Name, int Width, int Height)[] Screens =
    [
        ("4:3 1024x768", 1024, 768), ("16:10 1440x900", 1440, 900), ("mac 1512x982", 1512, 982),
        ("16:9 1920x1080", 1920, 1080), ("21:9 2560x1080", 2560, 1080),
    ];

    /// <summary>
    /// The camera as PlayScreen and Camera2D draw it, on the simulation clock: the view at rest of A (whole factor
    /// round(height / 400)), widened by the scale of D, exact or rounded to a whole factor (down); the centre follows
    /// the player and leans toward the cursor, within the bounds of D when they apply. Shake left out (up to 12 + 14
    /// units at the strongest impacts).
    /// </summary>
    internal sealed class CameraModel
    {
        private readonly CameraSettings _camera;
        private readonly float _rest;

        public CameraModel((string Name, int Width, int Height) screen, bool integer)
        {
            _camera = Content.Game.Camera;
            _rest = MathF.Max(1f, MathF.Round(screen.Height / _camera.ViewHeight));
            RestHalf = new Vector2(screen.Width, screen.Height) * 0.5f / _rest;
            Integer = integer;
        }

        public Vector2 RestHalf { get; }
        public bool Integer { get; }
        public Vector2 Position { get; private set; }

        public float Effective(float scale)
        {
            if (scale <= 1.0001f) return 1f;
            if (!Integer) return scale;
            int factor = Math.Max(1, (int)MathF.Floor(_rest / scale + 0.0001f));
            return _rest / factor;
        }

        public Vector2 Half(float scale) => RestHalf * Effective(scale);

        public void Snap(Vector2 at) => Position = at;

        public void Update(Vector2 player, Vector2 aim, bool lookFar, (Vector2 Min, Vector2 Max)? bounds)
        {
            Vector2 lean = (aim - player) * (lookFar ? _camera.FarLook : _camera.LookAhead);
            float max = lookFar ? _camera.FarLookMax : _camera.LookAheadMax;
            if (lean.Length() > max) lean = Vector2.Normalize(lean) * max;
            if (!lookFar && bounds is { } b) lean = Vector2.Clamp(lean, b.Min, b.Max);
            Position = Vector2.Lerp(Position, player + lean, 1f - MathF.Exp(-_camera.FollowSharpness * Dt));
        }

        public bool Shows(Vector2 point, float scale)
        {
            Vector2 half = Half(scale);
            return MathF.Abs(point.X - Position.X) + Body <= half.X && MathF.Abs(point.Y - Position.Y) + Body <= half.Y;
        }
    }

    /// <summary>One step of the camera after one step of the world (variant D or not).</summary>
    private static float Frame(GameWorld world, CameraModel camera, Vector2 aim, bool lookFar)
    {
        float scale = 1f;
        (Vector2, Vector2)? bounds = null;
        if (world.Fairness is { ThreatFramingActive: true } fairness)
        {
            scale = fairness.Threats.Scale;
            if (fairness.Settings.Threats.KeepThreatsInView) bounds = fairness.Threats.CentreBounds(camera.Half(scale));
        }

        camera.Update(world.Player.Position, aim, lookFar, bounds);
        return scale;
    }

    private static GameWorld World(LevelDefinition level, FairnessSettings settings, CameraModel camera, int seed = 1)
    {
        GameWorld world = GameWorld.Create(level, Action02Support.With(Content.Definitions, settings), seed);
        world.Fairness!.Threats.RestHalfSize = camera.RestHalf;
        camera.Snap(world.Player.Position);
        return world;
    }

    /// <summary>What is compared: A, D as in the pack, and D with another widest view.</summary>
    private static readonly (string Name, Func<FairnessSettings> Settings)[] Cases =
    [
        ("A", () => Settings(FairnessVariant.A)),
        ("D", () => Settings(FairnessVariant.D)),
        ("D650", () => Settings(FairnessVariant.D, s => s.Threats.MaxViewHeight = 650f)),
        ("D950", () => Settings(FairnessVariant.D, s => s.Threats.MaxViewHeight = 950f)),
    ];

    // ------------------------------------------------------------------ abrupt entry into the line of sight

    private sealed record Entry(float Seen, float Shown, float Shot, bool ShotOffScreen, bool Died, float MaxScale);

    private enum Aim
    {
        /// <summary>The cursor 60 units ahead of the player, toward the threat.</summary>
        Toward,
        /// <summary>The cursor 400 units away on the other side: the lean pulls the view away from the threat.</summary>
        Away,
        /// <summary>The same with Shift held (far look, left free).</summary>
        AwayFar,
    }

    /// <summary>
    /// The player stands in the middle of an empty hall; an armed guard at <paramref name="offset"/>, facing it (or
    /// turned away), stands behind an opaque screen that disappears at 0.5 s: the guard enters the line of sight at
    /// once. Seen: the step it becomes visible; Shown: the first step its whole body is on screen; Shot: its first
    /// shot. Times from the removal of the screen; NaN when it did not happen within 3 s.
    /// </summary>
    private static Entry RunEntry(FairnessSettings settings, CameraModel camera, string weapon, Vector2 offset, bool facing, Aim aim, int seed = 3)
    {
        LevelDefinition level = Action02Support.Hall(Content, 40);
        level.Player.Position = new Vector2(19.5f, 19.5f);
        level.Player.WeaponId = LevelBuilder.NoWeapon;
        float toward = Geo.RadToDeg(MathF.Atan2(-offset.Y, -offset.X));
        level.Actors.Add(Action02Support.Guard("shooter", new Vector2(19.5f, 19.5f) + offset / 32f, facing ? toward : toward + 180f, weapon));
        GameWorld world = World(level, settings, camera, seed);
        Actor guard = world.Actors.Single(a => !a.IsPlayer);
        Vector2 direction = Vector2.Normalize(offset);
        Vector2 across = new(-direction.Y, direction.X);
        Vector2 middle = guard.Position - direction * 30f;
        Vector2 corner = Vector2.Min(middle - across * 40f - direction * 5f, middle + across * 40f + direction * 5f);
        Vector2 size = Vector2.Abs(across * 80f + direction * 10f);
        var screen = new Prop(new LevelProp { BlocksVision = true, BlocksProjectiles = true, BlocksMovement = true }, new RectF(corner.X, corner.Y, MathF.Max(size.X, 10f), MathF.Max(size.Y, 10f)));
        world.AddProp(screen);
        Vector2 cursor = aim == Aim.Toward ? world.Player.Position + direction * 60f : world.Player.Position - direction * 400f;
        float seen = float.NaN, shown = float.NaN, shot = float.NaN, maxScale = 1f;
        bool offAtShot = false, died = false;
        for (int s = 1; s <= 420; s++)
        {
            float time = s * Dt;
            if (s == 60) world.RemoveProp(screen);
            world.Step(Dt, new PlayerCommands { AimTarget = cursor });
            float scale = Frame(world, camera, cursor, aim == Aim.AwayFar);
            maxScale = MathF.Max(maxScale, scale);
            float since = time - 0.5f;
            if (s >= 60)
            {
                if (float.IsNaN(seen) && world.Fairness!.Threats.PlayerSees(guard)) seen = since;
                if (float.IsNaN(shown) && camera.Shows(guard.Position, scale)) shown = since;
            }

            foreach (GameEvent e in world.Events)
            {
                if (e is ShotFired fired && !fired.Shooter.IsPlayer && float.IsNaN(shot))
                {
                    shot = since;
                    offAtShot = !camera.Shows(fired.Shooter.Position, scale);
                }

                if (e is PlayerDied) died = true;
            }

            world.ClearEvents();
            if (!float.IsNaN(shot) && !float.IsNaN(shown) && s > 120) break;
        }

        return new Entry(seen, shown, shot, offAtShot, died, maxScale);
    }

    private static readonly (string Name, Vector2 Direction)[] Directions =
        [("up", -Vector2.UnitY), ("right", Vector2.UnitX), ("diagonal", Vector2.Normalize(new Vector2(1f, -1f)))];

    private static readonly float[] Distances = [200f, 260f, 320f, 380f, 430f];

    [Fact]
    public void Abrupt_entry_into_sight()
    {
        if (Out is null) return;
        var text = new StringBuilder();
        text.AppendLine("# A guard facing the idle player steps into sight at once (an opaque screen vanishes). Times in s from that moment.");
        text.AppendLine("# shown-seen: until its whole body is on screen; shot-seen: until its first shot (A and D: same simulation); notice = shot - shown (NaN: never shown before the shot).");
        text.AppendLine();
        text.AppendLine("## Detail, 16:9 1920x1080, exact zoom, cursor toward the threat");
        text.AppendLine("weapon\tdirection\tdistance\tvariant\tseen\tshown-seen\tshot-seen\toffAtShot\tnotice\tmaxScale\tdied");
        var detail = Screens.Single(s => s.Name.StartsWith("16:9", StringComparison.Ordinal));
        foreach (string weapon in new[] { "pistol", "rifle" })
        {
            foreach ((string name, Vector2 direction) in Directions)
            {
                foreach (float distance in Distances)
                {
                    foreach (FairnessVariant variant in new[] { FairnessVariant.A, FairnessVariant.D })
                    {
                        Entry e = RunEntry(Settings(variant), new CameraModel(detail, integer: false), weapon, direction * distance, facing: true, Aim.Toward);
                        text.AppendLine(I($"{weapon}\t{name}\t{distance:0}\t{variant}\t{e.Seen:0.000}\t{e.Shown:0.000}\t{e.Shot:0.000}\t{(e.ShotOffScreen ? "OFF" : "on")}\t{e.Shot - e.Shown:0.000}\t{e.MaxScale:0.00}\t{(e.Died ? "yes" : "no")}"));
                    }
                }
            }
        }

        text.AppendLine();
        text.AppendLine("## Summary per screen, zoom and cursor: pistol and rifle, 3 directions, 5 distances (30 entries)");
        text.AppendLine("screen\tzoom\tcursor\tvariant\tfirstShotsOff\tnotice median\tnotice min\tshown-seen median\tshown-seen max\tmaxScale");
        foreach (var screen in Screens)
        {
            foreach (bool integer in new[] { false, true })
            {
                foreach (Aim aim in Enum.GetValues<Aim>())
                {
                    foreach ((string variant, Func<FairnessSettings> settings) in Cases)
                    {
                        if (variant == "D950" || (variant == "D650" && aim == Aim.AwayFar)) continue;
                        var notices = new List<float>();
                        var delays = new List<float>();
                        int off = 0, shots = 0;
                        float widest = 1f;
                        foreach (string weapon in new[] { "pistol", "rifle" })
                        {
                            foreach ((_, Vector2 direction) in Directions)
                            {
                                foreach (float distance in Distances)
                                {
                                    Entry e = RunEntry(settings(), new CameraModel(screen, integer), weapon, direction * distance, facing: true, aim);
                                    widest = MathF.Max(widest, e.MaxScale);
                                    if (float.IsNaN(e.Shot)) continue;
                                    shots++;
                                    if (e.ShotOffScreen) off++;
                                    notices.Add(float.IsNaN(e.Shown) || e.Shown > e.Shot ? float.NegativeInfinity : e.Shot - e.Shown);
                                    delays.Add(float.IsNaN(e.Shown) ? float.PositiveInfinity : e.Shown - e.Seen);
                                }
                            }
                        }

                        notices.Sort();
                        delays.Sort();
                        text.AppendLine(I($"{screen.Name}\t{(integer ? "whole" : "exact")}\t{aim}\t{variant}\t{off}/{shots}\t{Show(notices[notices.Count / 2])}\t{Show(notices[0])}\t{Show(delays[delays.Count / 2])}\t{Show(delays[^1])}\t{widest:0.00}"));
                    }
                }
            }
        }

        text.AppendLine();
        text.AppendLine("## Guard turned away (it does not shoot): the view still shows it. 16:9 exact, cursor toward.");
        text.AppendLine("direction\tdistance\tvariant\tshown-seen\tmaxScale");
        foreach ((string name, Vector2 direction) in Directions)
        {
            foreach (float distance in Distances)
            {
                foreach (FairnessVariant variant in new[] { FairnessVariant.A, FairnessVariant.D })
                {
                    Entry e = RunEntry(Settings(variant), new CameraModel(detail, integer: false), "pistol", direction * distance, facing: false, Aim.Toward);
                    text.AppendLine(I($"{name}\t{distance:0}\t{variant}\t{Show(e.Shown - e.Seen)}\t{e.MaxScale:0.00}"));
                }
            }
        }

        Save("e1_entry", text.ToString());
    }

    private static string Show(float value) =>
        float.IsNaN(value) ? "-" : float.IsNegativeInfinity(value) ? "before" : float.IsPositiveInfinity(value) ? "never" : I($"{value:0.000}");

    // ------------------------------------------------------------------ walks through the levels

    private sealed class Tally
    {
        public int Runs, Deaths, Shots, ShotsOff, FirstShots, FirstOff, Reversals, Widenings;
        public readonly List<float> Notice = new(), Heights = new(), Asked = new();
        public float Wide, Duration, AtMax;
    }

    private static readonly string[] WalkLevels = ["a02_hall", "a02_hall_crowd", "a02_corridors", "a02_sight", "a02_opposed", "demo", "warehouse", "offices"];

    private static Vector2[] Route(string id) => id switch
    {
        "a02_sight" => [new(9, 10), new(14, 8), new(16, 4), new(14, 18), new(9, 22)],
        "a02_opposed" => [new(21, 12), new(14, 15), new(28, 15), new(21, 22)],
        _ => Action02PrototypeProbes.Routes[id],
    };

    /// <summary>
    /// The player walks a fixed route through each level without fighting back (30 seeds, 30 s at most), cursor
    /// ahead. Counted per variant and screen: enemy shots fired from outside the view as drawn, first shots, how long
    /// the shooter had been on screen before its first shot, widenings and reversals of the view (pumping), time
    /// widened and at the widest, and the heights asked by the threats (before the cap).
    /// </summary>
    [Fact]
    public void Walks_through_the_levels()
    {
        if (Out is null) return;
        var text = new StringBuilder();
        text.AppendLine("# Fixed route (250 u/s), no fighting back, 30 seeds, 30 s at most. Camera model: view at rest of the screen, exact zoom, cursor ahead, follow 9/s.");
        text.AppendLine("# notice: s the shooter had been wholly on screen before its first shot (0: shot from off screen). reversals: the view changing direction (widening/narrowing) more than 0.02 in scale.");
        text.AppendLine("level\tscreen\tvariant\tdeaths\tshots\tshotsOff\tfirstShots\tfirstOff\tnotice median\tnotice<0.3s\twidenings/run\treversals/run\ttime widened\ttime at max\tasked p50/p90/max (units)");
        var asked = new List<float>();
        foreach (string id in WalkLevels)
        {
            foreach (var screen in new[] { Screens[0], Screens[3] })
            {
                foreach ((string variant, Func<FairnessSettings> settings) in Cases)
                {
                    var tally = new Tally();
                    for (int seed = 1; seed <= 30; seed++) Walk(id, screen, settings(), seed, tally);
                    tally.Notice.Sort();
                    tally.Asked.Sort();
                    if (variant == "D" && screen == Screens[3]) asked.AddRange(tally.Asked);
                    string Median(List<float> values) => values.Count == 0 ? "-" : I($"{values[values.Count / 2]:0.00}");
                    string Share(int part, int whole) => whole == 0 ? "-" : I($"{part} ({100f * part / whole:0} %)");
                    string Percentile(List<float> values, float p) => values.Count == 0 ? "-" : I($"{values[Math.Min(values.Count - 1, (int)(p * values.Count))]:0}");
                    text.AppendLine(I($"{id}\t{screen.Name}\t{variant}\t{tally.Deaths}/{tally.Runs}\t{tally.Shots}\t{Share(tally.ShotsOff, tally.Shots)}\t{tally.FirstShots}\t{Share(tally.FirstOff, tally.FirstShots)}\t{Median(tally.Notice)}\t{Share(tally.Notice.Count(n => n < 0.3f), tally.Notice.Count)}\t{(float)tally.Widenings / tally.Runs:0.0}\t{(float)tally.Reversals / tally.Runs:0.0}\t{100f * tally.Wide / MathF.Max(0.001f, tally.Duration):0.0} %\t{100f * tally.AtMax / MathF.Max(0.001f, tally.Duration):0.0} %\t{(variant != "A" ? $"{Percentile(tally.Asked, 0.5f)}/{Percentile(tally.Asked, 0.9f)}/{Percentile(tally.Asked, 1f)}" : "-")}"));
                }
            }
        }

        asked.Sort();
        if (asked.Count == 0) asked.Add(float.NaN);
        text.AppendLine();
        text.AppendLine("# Heights asked by the threats in sight (16:9, all levels, steps with a far threat), before the cap of maxViewHeight:");
        foreach (float p in new[] { 0.5f, 0.75f, 0.9f, 0.95f, 0.99f, 1f })
            text.AppendLine(I($"p{p * 100:0}\t{asked[Math.Min(asked.Count - 1, (int)(p * asked.Count))]:0}"));
        foreach (float cap in new[] { 650f, 700f, 800f, 900f, 950f })
            text.AppendLine(I($"share above {cap:0}\t{100f * asked.Count(a => a > cap) / asked.Count:0.0} %"));
        Save("e1_walks", text.ToString());
    }

    private static void Walk(string id, (string Name, int Width, int Height) screen, FairnessSettings settings, int seed, Tally tally)
    {
        var camera = new CameraModel(screen, integer: false);
        GameWorld world = World(Content.Levels[id], settings, camera, seed);
        var walker = new Action02PrototypeProbes.Walker(world, Route(id));
        var shownFor = new Dictionary<Actor, float>();
        var fired = new HashSet<Actor>();
        float last = 1f, direction = 0f;
        bool widening = false;
        tally.Runs++;
        for (int s = 1; s <= 30 * 120; s++)
        {
            PlayerCommands commands = walker.Next();
            world.Step(Dt, commands);
            float scale = Frame(world, camera, commands.AimTarget, lookFar: false);
            Actor player = world.Player;
            foreach (Actor actor in world.Actors)
            {
                if (actor.IsPlayer || !actor.IsAlive) continue;
                shownFor[actor] = camera.Shows(actor.Position, scale) ? shownFor.GetValueOrDefault(actor) + Dt : 0f;
            }

            foreach (GameEvent e in world.Events)
            {
                switch (e)
                {
                    case ShotFired shot when !shot.Shooter.IsPlayer:
                        bool off = !camera.Shows(shot.Shooter.Position, scale);
                        tally.Shots++;
                        if (off) tally.ShotsOff++;
                        if (fired.Add(shot.Shooter))
                        {
                            tally.FirstShots++;
                            if (off) tally.FirstOff++;
                            tally.Notice.Add(off ? 0f : MathF.Max(0f, shownFor.GetValueOrDefault(shot.Shooter) - Dt));
                        }

                        break;
                    case PlayerDied:
                        tally.Deaths++;
                        break;
                }
            }

            world.ClearEvents();
            if (world.Fairness is { ThreatFramingActive: true } fairness)
            {
                ThreatFraming threats = fairness.Threats;
                float delta = scale - last;
                if (MathF.Abs(delta) > 0.0005f)
                {
                    if (direction != 0f && MathF.Sign(delta) != MathF.Sign(direction) && MathF.Abs(scale - 1f) > 0.02f) tally.Reversals++;
                    if (delta > 0f && !widening) tally.Widenings++;
                    widening = delta > 0f;
                    direction = delta;
                }

                last = scale;
                if (scale > 1.001f) tally.Wide += Dt;
                if (scale >= threats.MaxScale - 0.001f && threats.MaxScale > 1f) tally.AtMax += Dt;
                float wanted = threats.Threats.Where(t => t.Visible).Select(t => t.Scale).DefaultIfEmpty(1f).Max();
                if (wanted > 1.001f) tally.Asked.Add(wanted * camera.RestHalf.Y * 2f);
            }

            tally.Duration += Dt;
            if (!player.IsAlive) break;
        }
    }

    // ------------------------------------------------------------------ no indirect reveal

    /// <summary>
    /// The scene a02_sight with and without the guards that stay hidden (door, crates, wall), the player carried along
    /// the same path: the largest difference of the view while no threat counts in the first.
    /// </summary>
    [Fact]
    public void Hidden_guards_and_the_view()
    {
        if (Out is null) return;
        var text = new StringBuilder();
        text.AppendLine("# a02_sight, guards behind a door, crates and a wall, against the same scene without them; player carried on a fixed path, 16:9.");
        text.AppendLine("seed\tsteps compared\tlargest scale difference\tfirst threat at (s)");
        foreach (int seed in new[] { 1, 2, 3, 4, 5 })
        {
            LevelDefinition full = Action02Support.Copy(Content.Levels["a02_sight"]);
            full.Actors.RemoveAll(a => a.Id is "glass_back" or "table_back" or "pillar_patrol" or "far_bat");
            LevelDefinition empty = Action02Support.Copy(full);
            empty.Actors.Clear();
            var camera = new CameraModel(Screens[3], integer: false);
            GameWorld hidden = World(full, Settings(FairnessVariant.D), camera, seed), none = World(empty, Settings(FairnessVariant.D), camera, seed);
            int compared = 0;
            float largest = 0f, first = float.NaN;
            for (int s = 1; s <= 2400; s++)
            {
                float time = s * Dt;
                Vector2 at = Action02Support.At(9f + 6f * MathF.Sin(time * 0.8f + seed), 12f + 9f * MathF.Sin(time * 0.5f));
                hidden.Player.Position = none.Player.Position = at;
                var commands = new PlayerCommands { AimTarget = new Vector2(600f, 400f) };
                Action02Support.Step(hidden, commands);
                Action02Support.Step(none, commands);
                if (hidden.Fairness!.Threats.Threats.Count > 0)
                {
                    first = time;
                    break;
                }

                largest = MathF.Max(largest, MathF.Abs(hidden.Fairness.Threats.Scale - none.Fairness!.Threats.Scale));
                compared++;
            }

            text.AppendLine(I($"{seed}\t{compared}\t{largest:0.000000}\t{Show(first)}"));
        }

        Save("e1_hidden", text.ToString());
    }

    // ------------------------------------------------------------------ R1: hidden during the widening

    /// <summary>
    /// R1 (review of #32): gunmen hidden at each step of the widening (0 to 0.4 s), on a 16:9 view at rest of
    /// 640 x 360. "one": one gunman 300 above; "two": a second one 300 below, both hidden at once; "mixed": the one
    /// above is hidden, one 290 below stays in sight. Allowed: the scale of the last step they were seen (and, in
    /// "mixed", what the one in sight asks). Excess: the widest scale after the loss minus the allowed one.
    /// </summary>
    [Fact]
    public void Hidden_during_the_widening()
    {
        if (Out is null) return;
        var text = new StringBuilder();
        text.AppendLine("# Threats hidden during the widening (R1), view at rest 640 x 360, hysteresis 24 (band 0.133), widening 0.25 s.");
        text.AppendLine("case\thidden at (s)\tscale when lost\tgoal when lost\tallowed\twidest after\texcess\texcess (units of height)");
        foreach (string name in new[] { "one", "two", "mixed" })
        {
            int over = 0;
            float worst = 0f;
            for (int k = 1; k <= 48; k++)
            {
                LevelDefinition level = Action02Support.Hall(Content, 40);
                level.Player.Position = new Vector2(19.5f, 19.5f);
                level.Player.WeaponId = LevelBuilder.NoWeapon;
                level.Actors.Add(Action02Support.Guard("g0", new Vector2(19.5f, 19.5f - 300f / 32f), -90f, "pistol"));
                if (name != "one") level.Actors.Add(Action02Support.Guard("g1", new Vector2(19.5f, 19.5f + (name == "two" ? 300f : 290f) / 32f), 90f, "pistol"));
                GameWorld world = GameWorld.Create(level, Action02Support.With(Content.Definitions, Settings(FairnessVariant.D)), 1);
                ThreatFraming threats = world.Fairness!.Threats;
                threats.RestHalfSize = new Vector2(320f, 180f);
                var commands = new PlayerCommands { AimTarget = world.Player.Position + new Vector2(0f, 60f) };
                for (int s = 0; s < k; s++) Action02Support.Step(world, commands);
                foreach (Actor guard in world.Actors.Where(a => !a.IsPlayer && (name != "mixed" || a.LevelId == "g0")))
                {
                    float y = guard.Position.Y < world.Player.Position.Y ? guard.Position.Y + 30f : guard.Position.Y - 40f;
                    world.AddProp(new Prop(new LevelProp { BlocksVision = true }, new RectF(guard.Position.X - 40f, y, 80f, 10f)));
                }

                float lost = threats.Scale, goal = threats.Goal;
                float allowed = name == "mixed" ? MathF.Max(lost, threats.ScaleFor(new Vector2(0f, 290f))) : lost;
                float widest = lost;
                for (int s = 0; s < 240; s++)
                {
                    Action02Support.Step(world, commands);
                    widest = MathF.Max(widest, threats.Scale);
                }

                float excess = MathF.Max(0f, widest - allowed);
                if (excess > 0.0001f) over++;
                worst = MathF.Max(worst, excess);
                if (k % 3 == 0) text.AppendLine(I($"{name}\t{k * Dt:0.000}\t{lost:0.0000}\t{goal:0.0000}\t{allowed:0.0000}\t{widest:0.0000}\t{excess:0.0000}\t{excess * 360f:0.0}"));
            }

            text.AppendLine(I($"# {name}: {over} of 48 instants widen past the allowed scale; worst excess {worst:0.0000} ({worst * 360f:0.0} units of height)"));
        }

        Save("e1_r1", text.ToString());
    }

    // ------------------------------------------------------------------ cost

    [Fact]
    public void Cost_of_the_threat_framing()
    {
        if (Out is null) return;
        var text = new StringBuilder();
        text.AppendLine("# Best of 5, 20 s of each level with the fixed walk, microseconds per step (a step at 120 Hz has 8333).");
        text.AppendLine("level\tstep A (us)\tstep D (us)");
        foreach (string id in new[] { "a02_hall_crowd", "warehouse", "offices", "demo" })
        {
            double Steps(FairnessVariant variant)
            {
                double best = double.MaxValue;
                for (int i = 0; i < 5; i++)
                {
                    var camera = new CameraModel(Screens[3], integer: false);
                    GameWorld world = World(Content.Levels[id], Settings(variant), camera, seed: 2);
                    var walker = new Action02PrototypeProbes.Walker(world, Route(id));
                    var watch = System.Diagnostics.Stopwatch.StartNew();
                    for (int s = 0; s < 2400; s++)
                    {
                        world.Step(Dt, walker.Next());
                        world.ClearEvents();
                    }

                    best = Math.Min(best, watch.Elapsed.TotalMilliseconds * 1000.0 / 2400.0);
                }

                return best;
            }

            text.AppendLine(I($"{id}\t{Steps(FairnessVariant.A):0.0}\t{Steps(FairnessVariant.D):0.0}"));
        }

        Save("e1_cost", text.ToString());
    }
}
