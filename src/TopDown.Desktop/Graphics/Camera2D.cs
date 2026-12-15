using Microsoft.Xna.Framework;
using TopDown.Content;
using TopDown.Core.Fairness;

namespace TopDown.Desktop.Graphics;

/// <summary>
/// Follows a target with exponential smoothing, leans toward the aim point and shakes on
/// impacts. The visible world height is constant, so every screen shows the same area.
/// </summary>
public sealed class Camera2D
{
    private readonly Random _random = new(3);
    private float _trauma;
    private Vector2 _punch;
    private float _swayTime;
    private Vector2 _joltDirection;
    private float _jolt, _joltTime;

    /// <summary>
    /// ACTION-03/E3: a short jolt of the drawn view only (world units). It moves the picture, never the camera the aim
    /// is read through (<see cref="Transform"/>, <see cref="ScreenToWorld"/>), so a jolt cannot move the aim.
    /// </summary>
    public Vector2 JoltOffset { get; private set; }

    public Vector2 Position { get; private set; }
    public Vector2 ShakeOffset { get; private set; }
    public Vector2 ViewportSize { get; private set; } = new(1280, 720);
    public float Zoom { get; private set; } = 1f;

    public Matrix Transform =>
        Matrix.CreateTranslation(new Vector3(-(Position + ShakeOffset), 0f))
        * Matrix.CreateScale(Zoom, Zoom, 1f)
        * Matrix.CreateTranslation(new Vector3(ViewportSize * 0.5f, 0f));

    /// <summary>Screen pixels per world unit in pixel-art mode (0: the world is drawn at screen resolution).</summary>
    public int PixelScale { get; private set; }

    /// <summary>
    /// How the pixel-art image is enlarged when the zoom is not a whole number (framing experiment). With
    /// <see cref="PixelZoomMode.Integer"/>, the only mode used otherwise, the zoom is rounded to a whole factor.
    /// </summary>
    public PixelZoomMode PixelZoom { get; private set; } = PixelZoomMode.Integer;

    /// <summary>True when the pixel-art image is enlarged by <see cref="Zoom"/> itself, whole or not.</summary>
    public bool ContinuousPixels => PixelScale != 0 && PixelZoom != PixelZoomMode.Integer;

    /// <summary>Screen pixels per pixel of the scene image.</summary>
    public float SceneScale => PixelScale == 0 ? 1f : ContinuousPixels ? Zoom : PixelScale;

    /// <summary>Size of the image the world is drawn into (the screen, or the small pixel-art image with a margin).</summary>
    public Point SceneSize => PixelScale == 0
        ? new Point((int)ViewportSize.X, (int)ViewportSize.Y)
        : new Point((int)MathF.Ceiling(ViewportSize.X / SceneScale) + 2, (int)MathF.Ceiling(ViewportSize.Y / SceneScale) + 2);

    /// <summary>Where the camera centre falls, snapped to whole world units in pixel-art mode.</summary>
    private Vector2 Snapped
    {
        get
        {
            Vector2 center = Position + ShakeOffset + JoltOffset;
            return PixelScale == 0 ? center : new Vector2(MathF.Floor(center.X), MathF.Floor(center.Y));
        }
    }

    /// <summary>World to scene image: the screen transform, or one unit per pixel around the snapped centre.</summary>
    public Matrix SceneTransform => PixelScale == 0
        ? Matrix.CreateTranslation(new Vector3(-JoltOffset, 0f)) * Transform
        : Matrix.CreateTranslation(new Vector3(-Snapped, 0f)) * Matrix.CreateTranslation(SceneSize.X / 2, SceneSize.Y / 2, 0f);

    /// <summary>
    /// Where the scene image goes on screen: enlarged by the pixel scale and shifted by what the snapping
    /// left out, so the view still scrolls smoothly while every pixel stays whole.
    /// </summary>
    public Rectangle SceneDestination
    {
        get
        {
            if (PixelScale == 0) return new Rectangle(0, 0, (int)ViewportSize.X, (int)ViewportSize.Y);
            Vector2 fraction = Position + ShakeOffset + JoltOffset - Snapped;
            Vector2 topLeft = ViewportSize * 0.5f - (fraction + new Vector2(SceneSize.X / 2, SceneSize.Y / 2)) * PixelScale;
            return new Rectangle((int)MathF.Round(topLeft.X), (int)MathF.Round(topLeft.Y), SceneSize.X * PixelScale, SceneSize.Y * PixelScale);
        }
    }

    /// <summary>
    /// Top-left corner of the scene image on screen when it is enlarged by <see cref="SceneScale"/>: the same
    /// place as <see cref="SceneDestination"/>, not rounded.
    /// </summary>
    public Vector2 SceneOrigin
    {
        get
        {
            if (PixelScale == 0) return Vector2.Zero;
            // INTEGRATION-01/E1, S2: the jolt is in Snapped, so it must be here too, as in SceneDestination. Without it
            // the image was put back exactly where the jolt had moved it from (no jolt seen) and left a band undrawn.
            Vector2 fraction = Position + ShakeOffset + JoltOffset - Snapped;
            return ViewportSize * 0.5f - (fraction + new Vector2(SceneSize.X / 2, SceneSize.Y / 2)) * SceneScale;
        }
    }

    /// <summary>World rectangle currently on screen (with a small margin).</summary>
    public Rectangle VisibleWorld
    {
        get
        {
            Vector2 half = ViewportSize * 0.5f / Zoom + new Vector2(64f);
            Vector2 center = Position + ShakeOffset;
            return new Rectangle((int)(center.X - half.X), (int)(center.Y - half.Y), (int)(half.X * 2f), (int)(half.Y * 2f));
        }
    }

    public void SetViewport(int width, int height, CameraSettings settings, float userZoom, bool pixelArt = false)
    {
        ViewportSize = new Vector2(width, height);
        Zoom = height / MathF.Max(1f, settings.ViewHeight) * settings.Zoom * userZoom;
        PixelScale = pixelArt ? Math.Max(1, (int)MathF.Round(Zoom)) : 0;
        PixelZoom = PixelZoomMode.Integer;
        if (pixelArt) Zoom = PixelScale;
    }

    /// <summary>
    /// The same with a visible height chosen by the framing instead of the one of the settings, and a way to
    /// enlarge pixel art when that gives a zoom that is not a whole number.
    /// </summary>
    public void SetViewport(int width, int height, CameraSettings settings, float userZoom, bool pixelArt, float viewHeight, PixelZoomMode pixelZoom)
    {
        ViewportSize = new Vector2(width, height);
        Zoom = height / MathF.Max(1f, viewHeight) * settings.Zoom * userZoom;
        if (pixelZoom == PixelZoomMode.Screen) pixelArt = false;
        PixelScale = pixelArt ? Math.Max(1, (int)MathF.Round(Zoom)) : 0;
        PixelZoom = pixelArt ? pixelZoom : PixelZoomMode.Integer;
        if (pixelArt && pixelZoom == PixelZoomMode.Integer) Zoom = PixelScale;
    }

    /// <summary>
    /// Zoom of the view at rest, as <see cref="SetViewport(int, int, CameraSettings, float, bool)"/> sets it: whole in
    /// pixel-art mode.
    /// </summary>
    public static float RestZoom(int height, CameraSettings settings, float userZoom, bool pixelArt)
    {
        float zoom = height / MathF.Max(1f, settings.ViewHeight) * settings.Zoom * userZoom;
        return pixelArt ? Math.Max(1, (int)MathF.Round(zoom)) : zoom;
    }

    /// <summary>
    /// Variant D of the framing experiment: the view at rest (exactly that of
    /// <see cref="SetViewport(int, int, CameraSettings, float, bool)"/>) widened <paramref name="scale"/> times. At
    /// scale 1 nothing differs from the view at rest. Wider, pixel art is enlarged as <paramref name="pixelZoom"/>
    /// says; with whole factors only, the factor is rounded down so the view is at least as wide as asked.
    /// </summary>
    public void SetViewportScaled(int width, int height, CameraSettings settings, float userZoom, bool pixelArt, float scale, PixelZoomMode pixelZoom)
    {
        if (scale <= 1.0001f)
        {
            SetViewport(width, height, settings, userZoom, pixelArt);
            return;
        }

        ViewportSize = new Vector2(width, height);
        Zoom = RestZoom(height, settings, userZoom, pixelArt) / scale;
        if (pixelZoom == PixelZoomMode.Screen) pixelArt = false;
        PixelZoom = pixelArt ? pixelZoom : PixelZoomMode.Integer;
        if (pixelArt && pixelZoom == PixelZoomMode.Integer)
        {
            PixelScale = Math.Max(1, (int)MathF.Floor(Zoom + 0.0001f));
            Zoom = PixelScale;
        }
        else PixelScale = pixelArt ? Math.Max(1, (int)MathF.Round(Zoom)) : 0;
    }

    public void SnapTo(Vector2 position)
    {
        Position = position;
        _trauma = 0f;
        _punch = Vector2.Zero;
        ShakeOffset = Vector2.Zero;
        _jolt = 0f;
        JoltOffset = Vector2.Zero;
    }

    /// <summary>
    /// Moves toward <paramref name="target"/>, leaning toward <paramref name="aim"/>. Without the far look, the lean
    /// stays within <paramref name="leanBounds"/> when given (variant D of the framing experiment: what keeps the
    /// threats in view).
    /// </summary>
    public void Update(float dt, Vector2 target, Vector2 aim, bool lookFar, CameraSettings settings, float shakeScale,
        (Vector2 Min, Vector2 Max)? leanBounds = null)
    {
        Vector2 offset = aim - target;
        float factor = lookFar ? settings.FarLook : settings.LookAhead;
        float max = lookFar ? settings.FarLookMax : settings.LookAheadMax;
        Vector2 lean = offset * factor;
        if (lean.Length() > max) lean = Vector2.Normalize(lean) * max;
        if (!lookFar && leanBounds is { } bounds) lean = Vector2.Clamp(lean, bounds.Min, bounds.Max);

        Vector2 desired = target + lean;
        float blend = 1f - MathF.Exp(-settings.FollowSharpness * dt);
        Position = Vector2.Lerp(Position, desired, blend);

        _swayTime += dt;
        _trauma = MathF.Max(0f, _trauma - settings.ShakeDecay * dt);
        float shake = _trauma * _trauma * settings.MaxShake * shakeScale;
        ShakeOffset = shake > 0.01f
            ? new Vector2((float)_random.NextDouble() * 2f - 1f, (float)_random.NextDouble() * 2f - 1f) * shake
            : Vector2.Zero;
        _punch *= MathF.Exp(-PunchRecovery * dt);
        // The jolt: a few fast swings along the blow, gone in about a tenth of a second.
        _joltTime += dt;
        _jolt *= MathF.Exp(-JoltRecovery * dt);
        JoltOffset = _jolt > 0.05f ? _joltDirection * (_jolt * MathF.Cos(_joltTime * JoltRate) * shakeScale) : Vector2.Zero;
        ShakeOffset += _punch * shakeScale;

        // Hovering drift: two slow sines at unrelated rates, so the path never visibly repeats.
        if (settings.Sway > 0f)
        {
            float w = MathF.Tau / MathF.Max(0.5f, settings.SwayPeriod);
            ShakeOffset += new Vector2(MathF.Sin(_swayTime * w), MathF.Sin(_swayTime * w * 0.73f + 1.3f)) * settings.Sway;
        }
    }

    /// <summary>How fast a camera jolt settles back (1/s).</summary>
    private const float PunchRecovery = 18f;

    /// <summary>Jolts the view in the direction of a blow, by <paramref name="amount"/> world units.</summary>
    public void Punch(Vector2 direction, float amount)
    {
        if (direction.LengthSquared() < 0.0001f || amount <= 0f) return;
        _punch += Vector2.Normalize(direction) * amount;
        if (_punch.Length() > MaxPunch) _punch = Vector2.Normalize(_punch) * MaxPunch;
    }

    private const float MaxPunch = 14f;
    private const float JoltRecovery = 28f;
    private const float JoltRate = 70f;
    private const float MaxJolt = 6f;

    /// <summary>ACTION-03/E3: jolts the drawn view along <paramref name="direction"/> by <paramref name="amount"/> world units.</summary>
    public void Jolt(Vector2 direction, float amount)
    {
        if (direction.LengthSquared() < 0.0001f || amount <= 0f) return;
        _joltDirection = Vector2.Normalize(direction);
        _jolt = MathF.Min(MaxJolt, MathF.Max(_jolt, amount));
        _joltTime = 0f;
    }

    /// <summary>Adds screen shake; <paramref name="amount"/> around 0.1–1.</summary>
    public void Shake(float amount) => _trauma = Math.Clamp(_trauma + amount, 0f, 1f);

    public Vector2 ScreenToWorld(Vector2 screen) => Vector2.Transform(screen, Matrix.Invert(Transform));

    public Vector2 WorldToScreen(Vector2 world) => Vector2.Transform(world, Transform);
}
