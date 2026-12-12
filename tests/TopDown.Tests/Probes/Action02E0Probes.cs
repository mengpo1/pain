using System.Globalization;
using System.Numerics;
using System.Text;
using TopDown.Content;
using TopDown.Core.Ai;
using TopDown.Core.Definitions;
using TopDown.Core.Geometry;
using TopDown.Core.World;

namespace TopDown.Tests.Probes;

/// <summary>
/// ACTION-02/E0 measurement probes (mengpo1/pain#26, review folder docs/review/action-02). They only use what the
/// reference (main) already has, so the same file runs on main and on the branch. Inert in a normal test run: set
/// PAIN_PROBE_OUT to a directory (and PAIN_PROBE_TAG to a label) to run them, for instance
/// <c>PAIN_PROBE_OUT=/tmp/probe PAIN_PROBE_TAG=main dotnet test tests/TopDown.Tests -c Release --filter Action02E0Probes</c>.
/// Fixed seeds: two runs give the same files.
/// </summary>
public class Action02E0Probes
{
    private const float Dt = 1f / 120f;

    private static string? Out => Environment.GetEnvironmentVariable("PAIN_PROBE_OUT") is { Length: > 0 } o ? o : null;
    private static string Tag => Environment.GetEnvironmentVariable("PAIN_PROBE_TAG") is { Length: > 0 } t ? t : "run";

    private static void Save(string name, string text)
    {
        Directory.CreateDirectory(Out!);
        File.WriteAllText(Path.Combine(Out!, $"{name}_{Tag}.txt"), text);
    }

    private static string I(FormattableString s) => s.ToString(CultureInfo.InvariantCulture);

    /// <summary>Screens of the study: name, width, height (pixels of the back buffer).</summary>
    internal static readonly (string Name, int Width, int Height)[] Screens =
    [
        ("4:3 1024x768", 1024, 768), ("4:3 1600x1200", 1600, 1200),
        ("16:9 1280x720", 1280, 720), ("16:9 1920x1080", 1920, 1080), ("16:9 2560x1440", 2560, 1440), ("16:9 3840x2160", 3840, 2160),
        ("16:10 1280x800", 1280, 800), ("16:10 1440x900", 1440, 900), ("16:10 1680x1050", 1680, 1050), ("16:10 1920x1200", 1920, 1200),
        ("mac 1512x982", 1512, 982), ("mac 1728x1117", 1728, 1117),
        ("21:9 2560x1080", 2560, 1080), ("21:9 3440x1440", 3440, 1440), ("32:9 3840x1080", 3840, 1080),
    ];

    /// <summary>
    /// What Camera2D.SetViewport does on main: zoom = height / viewHeight × zoom × user zoom, rounded to a whole
    /// factor in pixel-art mode. Returns the factor and the world size on screen (not the culling margin).
    /// </summary>
    internal static (float Scale, float VisibleWidth, float VisibleHeight) Projection(int width, int height, CameraSettings camera, float userZoom, bool pixelArt)
    {
        float zoom = height / MathF.Max(1f, camera.ViewHeight) * camera.Zoom * userZoom;
        if (pixelArt) zoom = Math.Max(1, (int)MathF.Round(zoom));
        return (zoom, width / zoom, height / zoom);
    }

    [Fact]
    public void E0_projection_on_screen()
    {
        if (Out is null) return;
        var text = new StringBuilder();
        foreach (string profile in new[] { "action", "noct", "signal" })
        {
            ContentDatabase content = BodyWidthTests.Load(profile);
            CameraSettings camera = content.Game.Camera;
            bool pixelArt = content.Theme.Post.PixelArt;
            text.AppendLine(I($"# {profile}: viewHeight {camera.ViewHeight}, zoom {camera.Zoom}, pixelArt {pixelArt}, follow {camera.FollowSharpness}, lookAhead {camera.LookAhead} max {camera.LookAheadMax}, farLook {camera.FarLook} max {camera.FarLookMax}, maxShake {camera.MaxShake}, sway {camera.Sway}"));
            text.AppendLine("screen\tuserZoom\tfactor\tvisibleWidth\tvisibleHeight\thalfWidth\thalfHeight");
            foreach ((string name, int width, int height) in Screens)
            {
                foreach (float user in new[] { 0.6f, 1f, 1.6f })
                {
                    (float scale, float w, float h) = Projection(width, height, camera, user, pixelArt);
                    text.AppendLine(I($"{name}\t{user:0.0}\t{scale:0.###}\t{w:0.#}\t{h:0.#}\t{w / 2:0.#}\t{h / 2:0.#}"));
                }
            }
        }

        // Every window height from 600 to 2200: the range of the visible height in the action pack's pixel art.
        ContentDatabase action = BodyWidthTests.Load("action");
        float min = float.MaxValue, max = 0f;
        int minAt = 0, maxAt = 0;
        for (int height = 600; height <= 2200; height++)
        {
            float visible = Projection(1280, height, action.Game.Camera, 1f, true).VisibleHeight;
            if (visible < min) (min, minAt) = (visible, height);
            if (visible > max) (max, maxAt) = (visible, height);
        }

        text.AppendLine(I($"# action, window heights 600..2200, user zoom 1: visible height from {min:0.#} (at {minAt}) to {max:0.#} (at {maxAt}) for a nominal {action.Game.Camera.ViewHeight}"));
        Save("e0_projection", text.ToString());
    }

    /// <summary>An empty hall of the action pack's tiles, <paramref name="tiles"/> wide and high (walls around).</summary>
    internal static LevelDefinition Hall(ContentDatabase content, int tiles)
    {
        LevelDefinition arena = content.Levels["arena"];
        var level = BodyWidthTests.Copy(arena);
        level.Id = "e0_hall";
        level.Map = Enumerable.Range(0, tiles).Select(y => y == 0 || y == tiles - 1 ? new string('#', tiles) : "#" + new string('.', tiles - 2) + "#").ToList();
        level.Actors.Clear();
        level.Weapons.Clear();
        level.Props.Clear();
        level.Decor.Clear();
        level.Doors.Clear();
        level.Items.Clear();
        level.Interactables.Clear();
        level.Zones.Clear();
        level.Triggers.Clear();
        level.Objectives.Clear();
        level.Roofs.Clear();
        level.Lights.Clear();
        return level;
    }

    internal sealed record Duel(float See, float Shot, float Hit, float Death, int Shots, float ShooterDistanceAtShot, Vector2 ShooterAtShot, Vector2 PlayerAtShot);

    /// <summary>
    /// One armed guard and the player in an empty hall. The player stands still, or walks straight when
    /// <paramref name="walk"/> is set. Times are in seconds from the start; NaN when it did not happen.
    /// </summary>
    internal static Duel RunDuel(ContentDatabase content, string weapon, Vector2 playerAt, Vector2 guardAt, float guardFacingDegrees, Vector2 walk, float seconds, int seed, Action<GameWorld>? prepare = null)
    {
        LevelDefinition level = Hall(content, 40);
        level.Player.Position = playerAt / 32f - new Vector2(0.5f);
        level.Player.WeaponId = LevelBuilder.NoWeapon;
        level.Actors.Add(new LevelActor
        {
            Id = "shooter", Definition = "guard", Position = guardAt / 32f - new Vector2(0.5f), FacingDegrees = guardFacingDegrees,
            Behavior = AiBehavior.Guard, WeaponId = weapon,
        });
        GameWorld world = GameWorld.Create(level, content.Definitions, seed);
        prepare?.Invoke(world);
        Actor guard = world.Actors.First(a => a != world.Player);
        float see = float.NaN, shot = float.NaN, hit = float.NaN, death = float.NaN, distance = float.NaN;
        Vector2 shooterAt = default, playerAtShot = default;
        int shots = 0;
        for (int s = 1; s <= (int)(seconds / Dt); s++)
        {
            world.Step(Dt, new PlayerCommands { Move = walk, AimTarget = world.Player.Position + new Vector2(0f, 60f) });
            float t = s * Dt;
            if (float.IsNaN(see) && guard.Brain!.CanSeeTarget) see = t;
            foreach (GameEvent e in world.Events)
            {
                switch (e)
                {
                    case ShotFired fired when fired.Shooter == guard:
                        shots++;
                        if (float.IsNaN(shot))
                        {
                            shot = t;
                            shooterAt = guard.Position;
                            playerAtShot = world.Player.Position;
                            distance = Vector2.Distance(guard.Position, world.Player.Position);
                        }

                        break;
                    case ActorHit h when h.Target.IsPlayer && float.IsNaN(hit): hit = t; break;
                    case PlayerDied when float.IsNaN(death): death = t; break;
                }
            }

            world.ClearEvents();
            if (!float.IsNaN(death)) break;
        }

        return new Duel(see, shot, hit, death, shots, distance, shooterAt, playerAtShot);
    }

    /// <summary>True when <paramref name="point"/> is inside the view at rest (centred on the player), body included.</summary>
    internal static bool OnScreen(Vector2 point, Vector2 player, float visibleWidth, float visibleHeight, float body = 0f) =>
        MathF.Abs(point.X - player.X) <= visibleWidth / 2f - body && MathF.Abs(point.Y - player.Y) <= visibleHeight / 2f - body;

    [Fact]
    public void E0_shots_started_off_screen_in_an_empty_hall()
    {
        if (Out is null) return;
        var text = new StringBuilder();
        text.AppendLine("# A guard faces the idle player in an empty hall (40 x 40 tiles). Distance centre to centre, along one axis.");
        text.AppendLine("# view at rest 640 x 360 (16:9 1280x720 and 1920x1080, factor 2 and 3), 512 x 384 (4:3 1024x768)");
        text.AppendLine("weapon\taxis\tdistance\tsees\tfirstShot\tfirstHit\tdeath\tshotsFired\tshooterOnScreen16:9\tshooterOnScreen4:3");
        ContentDatabase content = BodyWidthTests.Load("action");
        var center = new Vector2(20.5f * 32f, 20.5f * 32f);
        foreach (string weapon in new[] { "pistol", "smg", "shotgun", "rifle", "revolver" })
        {
            foreach ((string axis, Vector2 direction) in new[] { ("vertical", -Vector2.UnitY), ("horizontal", Vector2.UnitX), ("diagonal", Vector2.Normalize(new Vector2(1f, -1f))) })
            {
                foreach (float distance in new[] { 120f, 160f, 180f, 200f, 240f, 280f, 320f, 360f, 400f, 430f, 440f, 460f })
                {
                    Vector2 guardAt = center + direction * distance;
                    float facing = Geo.RadToDeg(Geo.ToAngle(-direction));
                    Duel duel = RunDuel(content, weapon, center, guardAt, facing, Vector2.Zero, 6f, seed: 11);
                    bool wide = OnScreen(guardAt, center, 640f, 360f, 10f), narrow = OnScreen(guardAt, center, 512f, 384f, 10f);
                    text.AppendLine(I($"{weapon}\t{axis}\t{distance:0}\t{duel.See:0.000}\t{duel.Shot:0.000}\t{duel.Hit:0.000}\t{duel.Death:0.000}\t{duel.Shots}\t{(wide ? "yes" : "NO")}\t{(narrow ? "yes" : "NO")}"));
                }
            }
        }

        // 200 seeds at a few distances: how often the first shots kill, and how fast.
        text.AppendLine();
        text.AppendLine("# pistol guard above the idle player, 200 seeds per distance: death within 3 s, time of death (median, fastest)");
        text.AppendLine("distance\tdeaths/200\tmedianDeath\tfastestDeath\tmedianFirstShot");
        foreach (float distance in new[] { 200f, 280f, 360f, 430f })
        {
            var deaths = new List<float>();
            var shots = new List<float>();
            for (int seed = 1; seed <= 200; seed++)
            {
                Duel duel = RunDuel(content, "pistol", center, center - Vector2.UnitY * distance, 90f, Vector2.Zero, 3f, seed);
                if (!float.IsNaN(duel.Death)) deaths.Add(duel.Death);
                if (!float.IsNaN(duel.Shot)) shots.Add(duel.Shot);
            }

            deaths.Sort();
            shots.Sort();
            text.AppendLine(I($"{distance:0}\t{deaths.Count}\t{(deaths.Count > 0 ? deaths[deaths.Count / 2] : float.NaN):0.000}\t{(deaths.Count > 0 ? deaths[0] : float.NaN):0.000}\t{(shots.Count > 0 ? shots[shots.Count / 2] : float.NaN):0.000}"));
        }

        // The guard has its back to the player, who walks towards it: perception is not reciprocal.
        text.AppendLine();
        text.AppendLine("# guard with its back to the player (facing away), player idle at the given distance below it: 6 s");
        text.AppendLine("distance\tsees\tfirstShot");
        foreach (float distance in new[] { 30f, 40f, 46f, 47f, 60f, 120f, 300f })
        {
            Duel duel = RunDuel(content, "pistol", center, center - Vector2.UnitY * distance, 270f, Vector2.Zero, 6f, seed: 11);
            text.AppendLine(I($"{distance:0}\t{duel.See:0.000}\t{duel.Shot:0.000}"));
        }

        Save("e0_offscreen_hall", text.ToString());
    }

    /// <summary>
    /// The shipped levels: for every armed guard at its post and every tile the player can stand on, whether the
    /// guard could see the player there (range and line of sight, facing left aside: a guard turns) and whether the
    /// guard would then be inside the player's view at rest.
    /// </summary>
    [Fact]
    public void E0_sight_lines_of_the_shipped_levels()
    {
        if (Out is null) return;
        var text = new StringBuilder();
        text.AppendLine("# For each armed guard at its post: tiles where it has range and line of sight on the player, and those where it is then outside the view at rest.");
        text.AppendLine("# view at rest: 640 x 360 (16:9, factor 2 or 3) and 512 x 384 (4:3 1024x768); body 10 units inside the frame");
        text.AppendLine("level\tguard\tweapon\tat\tvisionRange\tweaponRange\ttilesInSight\toffScreen16:9\toffScreen4:3\tfarthest");
        ContentDatabase content = BodyWidthTests.Load("action");
        int total = 0, totalWide = 0, totalNarrow = 0;
        foreach (string id in new[] { "first_night", "warehouse", "offices", "demo" })
        {
            GameWorld world = GameWorld.Create(content.Levels[id], content.Definitions, seed: 1);
            foreach (Actor guard in world.Actors.Where(a => !a.IsPlayer && a.Weapon is { Definition.IsFirearm: true }))
            {
                int inSight = 0, offWide = 0, offNarrow = 0;
                float farthest = 0f;
                for (int y = 0; y < world.Map.Height; y++)
                {
                    for (int x = 0; x < world.Map.Width; x++)
                    {
                        if (!world.Pathfinder.IsWalkable(x, y)) continue;
                        Vector2 at = world.Map.TileCenter(x, y);
                        float distance = Vector2.Distance(at, guard.Position);
                        if (distance > guard.Brain!.VisionRange + world.Player.Radius || distance < 1f) continue;
                        if (!world.Physics.HasLineOfSight(guard.Position, at, Blocking.Vision)) continue;
                        inSight++;
                        farthest = MathF.Max(farthest, distance);
                        if (!OnScreen(guard.Position, at, 640f, 360f, 10f)) offWide++;
                        if (!OnScreen(guard.Position, at, 512f, 384f, 10f)) offNarrow++;
                    }
                }

                total += inSight;
                totalWide += offWide;
                totalNarrow += offNarrow;
                Vector2 tile = guard.Position / 32f - new Vector2(0.5f);
                text.AppendLine(I($"{id}\t{guard.LevelId ?? "?"}\t{guard.Weapon!.Definition.Id}\t({tile.X:0.#}, {tile.Y:0.#})\t{guard.Brain!.VisionRange:0}\t{guard.Weapon.Definition.Range:0}\t{inSight}\t{offWide}\t{offNarrow}\t{farthest:0}"));
            }
        }

        text.AppendLine(I($"# total: {total} guard-tile sight lines, {totalWide} off screen in 16:9 ({100f * totalWide / total:0.#} %), {totalNarrow} in 4:3 ({100f * totalNarrow / total:0.#} %)"));
        Save("e0_sight_lines", text.ToString());
    }

    /// <summary>The line of sight is the same segment both ways: checked on every pair of walkable tiles within 480 units.</summary>
    [Fact]
    public void E0_line_of_sight_is_reciprocal_geometry()
    {
        if (Out is null) return;
        var text = new StringBuilder();
        text.AppendLine("level\tpairs\tseenBothWays\tblockedBothWays\tasymmetric");
        ContentDatabase content = BodyWidthTests.Load("action");
        foreach (string id in new[] { "first_night", "warehouse", "offices", "demo", "arena" })
        {
            GameWorld world = GameWorld.Create(content.Levels[id], content.Definitions, seed: 1);
            var tiles = new List<Vector2>();
            for (int y = 0; y < world.Map.Height; y++)
                for (int x = 0; x < world.Map.Width; x++)
                    if (world.Pathfinder.IsWalkable(x, y)) tiles.Add(world.Map.TileCenter(x, y));
            int pairs = 0, both = 0, none = 0, asymmetric = 0;
            for (int i = 0; i < tiles.Count; i++)
            {
                for (int j = i + 1; j < tiles.Count; j++)
                {
                    if (Vector2.DistanceSquared(tiles[i], tiles[j]) > 480f * 480f) continue;
                    pairs++;
                    bool ab = world.Physics.HasLineOfSight(tiles[i], tiles[j], Blocking.Vision);
                    bool ba = world.Physics.HasLineOfSight(tiles[j], tiles[i], Blocking.Vision);
                    if (ab && ba) both++;
                    else if (!ab && !ba) none++;
                    else asymmetric++;
                }
            }

            text.AppendLine(I($"{id}\t{pairs}\t{both}\t{none}\t{asymmetric}"));
        }

        Save("e0_reciprocity", text.ToString());
    }
}
