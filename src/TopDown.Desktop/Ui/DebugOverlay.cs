using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using TopDown.Core.Ai;
using TopDown.Core.Definitions;
using TopDown.Core.Geometry;
using TopDown.Core.World;
using TopDown.Desktop.Graphics;
using TopDown.Desktop.Input;

namespace TopDown.Desktop.Ui;

/// <summary>
/// Developer view, off by default. F1 shows the panel; F2–F8 toggle each layer while playing.
/// </summary>
public sealed class DebugOverlay
{
    private readonly List<(Vector2 Position, float Radius, float Age)> _noises = new();
    private readonly List<(Vector2 From, Vector2 To, float Age)> _shots = new();
    private int _frames;
    private float _fpsTimer;

    public bool Panel { get; private set; }
    public bool Hitboxes { get; private set; }
    public bool Attacks { get; private set; }
    public bool Ai { get; private set; }
    public bool Noises { get; private set; }
    public bool Collisions { get; private set; }
    public bool Aim { get; private set; }

    /// <summary>Framing experiment (ACTION-02): heights asked by the tiles, guaranteed view and engagement envelope.</summary>
    public bool Framing { get; private set; }
    public bool AnyWorldLayer => Hitboxes || Attacks || Ai || Noises || Collisions || Aim || Framing;
    public float Fps { get; private set; }

    public void HandleInput(InputState input)
    {
        if (input.KeyPressed(Keys.F1)) Panel = !Panel;
        if (input.KeyPressed(Keys.F2)) Hitboxes = !Hitboxes;
        if (input.KeyPressed(Keys.F3)) Attacks = !Attacks;
        if (input.KeyPressed(Keys.F4)) Ai = !Ai;
        if (input.KeyPressed(Keys.F5)) Noises = !Noises;
        if (input.KeyPressed(Keys.F6)) Collisions = !Collisions;
        if (input.KeyPressed(Keys.F7)) Aim = !Aim;
        if (input.KeyPressed(Keys.F8)) Framing = !Framing;
    }

    /// <summary>Turns layers on by name (launch option --debug): panel, hitboxes, attacks, ai, noises, collisions, aim, framing.</summary>
    public void Enable(IEnumerable<string> layers, Action<string> warn)
    {
        foreach (string layer in layers)
        {
            switch (layer.Trim().ToLowerInvariant())
            {
                case "panel": Panel = true; break;
                case "hitboxes": Hitboxes = true; break;
                case "attacks": Attacks = true; break;
                case "ai": Ai = true; break;
                case "noises": Noises = true; break;
                case "collisions": Collisions = true; break;
                case "aim": Aim = true; break;
                case "framing": Framing = true; break;
                case "": break;
                default: warn($"Unknown debug layer '{layer}'."); break;
            }
        }
    }

    public void Record(GameEvent gameEvent)
    {
        switch (gameEvent)
        {
            case NoiseMade noise:
                _noises.Add((WorldRenderer.ToXna(noise.Position), noise.Radius, 0f));
                break;
            case ShotFired shot:
                Vector2 origin = WorldRenderer.ToXna(shot.Shooter.Position);
                _shots.Add((origin, origin + new Vector2(MathF.Cos(shot.Angle), MathF.Sin(shot.Angle)) * shot.Weapon.MuzzleDistance, 0f));
                break;
        }
    }

    public void Update(float dt)
    {
        _frames++;
        _fpsTimer += dt;
        if (_fpsTimer >= 0.5f)
        {
            Fps = _frames / _fpsTimer;
            _frames = 0;
            _fpsTimer = 0f;
        }

        Age(_noises, dt, 1.2f, (n, a) => n with { Age = a }, n => n.Age);
        Age(_shots, dt, 1f, (s, a) => s with { Age = a }, s => s.Age);
    }

    public void DrawWorld(SpriteBatch batch, Texture2D pixel, GameWorld world, Camera2D camera, Vector2 aimTarget)
    {
        if (!AnyWorldLayer) return;
        batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp, null, RasterizerState.CullNone, null, camera.Transform);
        if (Framing) DrawFraming(batch, pixel, world, camera);
        if (Collisions) DrawCollisions(batch, pixel, world, camera);
        if (Hitboxes) DrawHitboxes(batch, pixel, world);
        if (Attacks) DrawAttacks(batch, pixel, world);
        if (Ai) DrawAi(batch, pixel, world);
        if (Noises)
        {
            foreach ((Vector2 position, float radius, float age) in _noises)
                Primitives.Circle(batch, pixel, position, radius, Color.Yellow * (1f - age / 1.2f), 1.5f);
        }

        if (Aim)
        {
            Vector2 player = WorldRenderer.ToXna(world.Player.Position);
            Primitives.Line(batch, pixel, player, aimTarget, Color.White * 0.5f);
            Vector2 facing = player + new Vector2(MathF.Cos(world.Player.Facing), MathF.Sin(world.Player.Facing)) * 40f;
            Primitives.Line(batch, pixel, player, facing, Color.Lime, 2f);
        }

        batch.End();
    }

    /// <summary>
    /// Tiles tinted by the height they ask for (the wider, the warmer), the view guaranteed around the player
    /// at the reference ratio (white) and the envelope inside which enemies may start to aim (yellow).
    /// </summary>
    private static void DrawFraming(SpriteBatch batch, Texture2D pixel, GameWorld world, Camera2D camera)
    {
        if (world.Fairness is not { } fairness) return;
        if (fairness.ThreatFramingActive)
        {
            DrawThreats(batch, pixel, world, fairness.Threats);
            return;
        }

        TopDown.Core.Fairness.FramingMap map = fairness.Map;
        List<float> levels = fairness.Settings.Framing.Levels;
        float low = levels.Count > 0 ? levels.Min() : 400f, high = levels.Count > 0 ? levels.Max() : 400f;
        Rectangle view = camera.VisibleWorld;
        int minX = Math.Max(0, (int)(view.Left / map.TileSize)), minY = Math.Max(0, (int)(view.Top / map.TileSize));
        int maxX = Math.Min(map.Width - 1, (int)(view.Right / map.TileSize)), maxY = Math.Min(map.Height - 1, (int)(view.Bottom / map.TileSize));
        for (int y = minY; y <= maxY; y++)
        {
            for (int x = minX; x <= maxX; x++)
            {
                float asked = map.At(x, y);
                if (asked <= 0f) continue;
                float t = high > low ? Math.Clamp((asked - low) / (high - low), 0f, 1f) : 0f;
                Color tint = Color.Lerp(Color.DeepSkyBlue, Color.OrangeRed, t) * 0.16f;
                Primitives.FillRect(batch, pixel, new Vector2(x * map.TileSize + 1f, y * map.TileSize + 1f), new Vector2(map.TileSize - 2f), tint);
            }
        }

        foreach (TopDown.Core.Fairness.FramingZone zone in fairness.Settings.Zones.GetValueOrDefault(world.Level.Id) ?? [])
            Primitives.Rect(batch, pixel, new Vector2(zone.X, zone.Y) * map.TileSize, new Vector2(zone.Width, zone.Height) * map.TileSize, Color.Cyan * 0.8f, 2f);

        Vector2 player = WorldRenderer.ToXna(world.Player.Position);
        float height = fairness.Director.ViewHeight;
        var rest = new Vector2(height * fairness.Settings.Framing.ReferenceAspect, height);
        Primitives.Rect(batch, pixel, player - rest * 0.5f, rest, Color.White * 0.7f);
        Vector2 half = WorldRenderer.ToXna(fairness.EnvelopeHalfSize);
        Primitives.Rect(batch, pixel, player - half, half * 2f, Color.Yellow * (fairness.EngagementActive ? 0.9f : 0.35f), 2f);
        foreach (Actor actor in world.Actors)
        {
            if (actor.Brain is not { IsAiming: true } brain) continue;
            Primitives.Circle(batch, pixel, WorldRenderer.ToXna(actor.Position), actor.Radius + 4f + 8f * (1f - brain.AimProgress), brain.IsAimSteady ? Color.Red : Color.Yellow, 2f);
        }
    }

    /// <summary>
    /// Variant D: the view at rest (white) and the view asked by the threats (yellow), around the player; a line to
    /// each threat that counts, solid when seen, dotted when held after a loss of sight.
    /// </summary>
    private static void DrawThreats(SpriteBatch batch, Texture2D pixel, GameWorld world, TopDown.Core.Fairness.ThreatFraming threats)
    {
        Vector2 player = WorldRenderer.ToXna(world.Player.Position);
        Vector2 rest = WorldRenderer.ToXna(threats.RestHalfSize);
        Primitives.Rect(batch, pixel, player - rest, rest * 2f, Color.White * 0.6f);
        Vector2 asked = rest * threats.Demand;
        Primitives.Rect(batch, pixel, player - asked, asked * 2f, Color.Yellow * 0.8f, 2f);
        foreach (TopDown.Core.Fairness.ThreatFraming.Threat threat in threats.Threats)
        {
            Vector2 at = WorldRenderer.ToXna(threat.Position);
            if (threat.Visible) Primitives.Line(batch, pixel, player, at, Color.OrangeRed * 0.8f, 1f);
            else
            {
                for (float t = 0f; t < 1f; t += 0.1f)
                    Primitives.Line(batch, pixel, Vector2.Lerp(player, at, t), Vector2.Lerp(player, at, t + 0.05f), Color.OrangeRed * 0.6f, 1f);
            }

            Primitives.Circle(batch, pixel, at, threat.Actor.Radius + 4f, threat.Visible ? Color.OrangeRed : Color.Gray, 2f);
        }
    }

    private static void DrawCollisions(SpriteBatch batch, Texture2D pixel, GameWorld world, Camera2D camera)
    {
        TileMap map = world.Map;
        Rectangle view = camera.VisibleWorld;
        int minX = Math.Max(0, (int)(view.Left / map.TileSize));
        int minY = Math.Max(0, (int)(view.Top / map.TileSize));
        int maxX = Math.Min(map.Width - 1, (int)(view.Right / map.TileSize));
        int maxY = Math.Min(map.Height - 1, (int)(view.Bottom / map.TileSize));
        for (int y = minY; y <= maxY; y++)
        {
            for (int x = minX; x <= maxX; x++)
            {
                Blocking blocking = map.Get(x, y).Blocking;
                if (blocking == Blocking.None) continue;
                Color color = blocking.HasFlag(Blocking.Vision) ? Color.Red : Color.Cyan;
                foreach (RectF rect in map.Solids(x, y))
                    Primitives.Rect(batch, pixel, new Vector2(rect.X, rect.Y), new Vector2(rect.Width, rect.Height), color * 0.6f);
            }
        }

        foreach (Prop prop in world.Props)
            Primitives.Rect(batch, pixel, new Vector2(prop.Bounds.X, prop.Bounds.Y), new Vector2(prop.Bounds.Width, prop.Bounds.Height), Color.Orange);
        foreach (Door door in world.Doors)
            Primitives.Line(batch, pixel, WorldRenderer.ToXna(door.Hinge), WorldRenderer.ToXna(door.Tip), door.Locked ? Color.Red : Color.Orange, door.Definition.Thickness);
    }

    private static void DrawHitboxes(SpriteBatch batch, Texture2D pixel, GameWorld world)
    {
        foreach (Actor actor in world.Actors)
        {
            Color color = !actor.IsAlive ? Color.Gray : actor.IsPlayer ? Color.Lime : actor.IsDown ? Color.Yellow : Color.Red;
            Primitives.Circle(batch, pixel, WorldRenderer.ToXna(actor.Position), actor.Radius, color, 1.5f);
        }

        foreach (WorldWeapon weapon in world.Weapons)
            Primitives.Circle(batch, pixel, WorldRenderer.ToXna(weapon.Position), WorldWeapon.CollisionRadius, weapon.IsFlying ? Color.OrangeRed : Color.White, 1f);
        foreach (Projectile projectile in world.Projectiles)
            Primitives.Circle(batch, pixel, WorldRenderer.ToXna(projectile.Position), 2f, Color.Yellow);
        foreach (ItemPickup item in world.Items)
            if (!item.Collected) Primitives.Circle(batch, pixel, WorldRenderer.ToXna(item.Position), 10f, Color.Gold);
    }

    private void DrawAttacks(SpriteBatch batch, Texture2D pixel, GameWorld world)
    {
        foreach (Actor actor in world.Actors)
        {
            if (!actor.CanAct) continue;
            WeaponDefinition weapon = world.Combat.CurrentWeapon(actor);
            if (weapon.IsFirearm) continue;
            Color color = actor.State == ActorState.Attacking ? Color.Red : Color.White * 0.25f;
            Primitives.Arc(batch, pixel, WorldRenderer.ToXna(actor.Position), weapon.Range + actor.Radius, actor.Facing, Geo.DegToRad(weapon.ArcDegrees) * 0.5f, color);
        }

        foreach ((Vector2 from, Vector2 to, float age) in _shots)
        {
            Primitives.Line(batch, pixel, from, to, Color.Magenta * (1f - age), 2f);
            Primitives.Circle(batch, pixel, from, 3f, Color.Magenta * (1f - age));
        }
    }

    private static void DrawAi(SpriteBatch batch, Texture2D pixel, GameWorld world)
    {
        foreach (Actor actor in world.Actors)
        {
            if (actor.Brain is not { } brain || !actor.IsAlive) continue;
            Vector2 position = WorldRenderer.ToXna(actor.Position);
            Color color = brain.State switch
            {
                AiState.Chase => Color.Red,
                AiState.Suspicious or AiState.Investigate or AiState.Search => Color.Orange,
                AiState.Dormant => Color.DarkGray,
                _ => Color.LightGreen,
            };
            Primitives.Arc(batch, pixel, position, brain.VisionRange, actor.Facing, brain.VisionAngle * 0.5f, color * 0.35f);
            Primitives.Circle(batch, pixel, position, brain.CloseDetectionRadius, color * 0.3f);

            IReadOnlyList<System.Numerics.Vector2> path = brain.Path;
            Vector2 previous = position;
            for (int i = brain.PathIndex; i < path.Count; i++)
            {
                Vector2 next = WorldRenderer.ToXna(path[i]);
                Primitives.Line(batch, pixel, previous, next, Color.Cyan * 0.8f, 1.5f);
                previous = next;
            }

            if (brain.Target is not null)
            {
                Vector2 known = WorldRenderer.ToXna(brain.LastKnownTargetPosition);
                Primitives.Circle(batch, pixel, known, 5f, Color.Red);
                if (brain.CanSeeTarget) Primitives.Line(batch, pixel, position, WorldRenderer.ToXna(brain.Target.Position), Color.Red * 0.5f);
            }
        }
    }

    public void DrawPanel(SpriteBatch batch, UiContext ui, GameWorld? world, Camera2D? camera)
    {
        if (!Panel) return;
        var lines = new List<string> { $"FPS {Fps:0}" };
        if (world is not null)
        {
            Actor player = world.Player;
            lines.Add($"Player {player.Position.X:0},{player.Position.Y:0}  {player.State}  facing {Geo.RadToDeg(player.Facing):0}°");
            lines.Add($"Actors {world.Actors.Count(a => a.IsAlive)}/{world.Actors.Count}  bullets {world.Projectiles.Count}  weapons {world.Weapons.Count}");
            lines.Add($"Objective {world.Objectives.CurrentIndex + 1}/{world.Objectives.Count}  time {world.Time:0.0}s");
            if (camera is not null) lines.Add($"Camera zoom {camera.Zoom:0.00}");
        }

        lines.Add($"F2 hitboxes {Flag(Hitboxes)}  F3 attacks {Flag(Attacks)}  F4 AI {Flag(Ai)}");
        lines.Add($"F5 noises {Flag(Noises)}  F6 collisions {Flag(Collisions)}  F7 aim {Flag(Aim)}  F9 reload content");
        if (world?.Fairness is { } fairness)
        {
            System.Numerics.Vector2 half = fairness.EnvelopeHalfSize;
            if (fairness.ThreatFramingActive)
            {
                TopDown.Core.Fairness.ThreatFraming threats = fairness.Threats;
                lines.Add($"ACTION-02 variant D  scale {threats.Scale:0.00} -> {threats.Goal:0.00} (asked {threats.Demand:0.00}, max {threats.MaxScale:0.00})  view {threats.HalfSize.Y * 2f:0}  threats {threats.Threats.Count}");
            }
            else lines.Add($"ACTION-02 variant {fairness.Variant}  view {fairness.Director.ViewHeight:0} -> {fairness.Director.Goal:0}  envelope {half.X * 2f:0}x{half.Y * 2f:0}");
            lines.Add($"1/2/3/4 variant A/B/C/D  5 preset  6 pixel zoom  0 label  F8 framing {Flag(Framing)}");
        }

        float y = 120f * ui.Scale;
        foreach (string line in lines)
        {
            ui.Text(batch, line, new Vector2(16f, y), 16f, Color.LightGreen, shadow: 1f);
            y += 20f * ui.Scale;
        }
    }

    private static string Flag(bool on) => on ? "ON" : "off";

    private static void Age<T>(List<T> items, float dt, float max, Func<T, float, T> withAge, Func<T, float> age)
    {
        for (int i = items.Count - 1; i >= 0; i--)
        {
            float next = age(items[i]) + dt;
            if (next >= max) items.RemoveAt(i);
            else items[i] = withAge(items[i], next);
        }
    }
}
