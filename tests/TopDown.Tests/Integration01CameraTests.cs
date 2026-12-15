using TopDown.Content;
using TopDown.Core.Fairness;
using TopDown.Desktop.Graphics;
using XVector2 = Microsoft.Xna.Framework.Vector2;

namespace TopDown.Tests;

/// <summary>
/// INTEGRATION-01/E1 (mengpo1/pain#48), T6: the jolt of the floor fights (ACTION-03/E3) and the zoom at any scale of
/// variant D (ACTION-02/E1) together. The jolt must move the picture the same way in every mode, on both axes and both
/// signs, at every widening, resolution and aspect; the picture must keep covering the screen; and the aim, read
/// through <see cref="Camera2D.WorldToScreen"/>, must never move with it.
/// </summary>
public class Integration01CameraTests
{
    private static readonly CameraSettings Settings = new();

    public static IEnumerable<object[]> Cases()
    {
        foreach (PixelZoomMode mode in Enum.GetValues<PixelZoomMode>())
            foreach (float scale in new[] { 1f, 1.25f, 1.5f, 1.844f, 2.2f })
                foreach ((int w, int h) in new[] { (1280, 720), (1920, 1080), (1024, 768), (2560, 1080), (1366, 768) })
                    yield return [mode, scale, w, h];
    }

    private static readonly XVector2[] Directions =
        [new(1, 0), new(-1, 0), new(0, 1), new(0, -1), new(0.6f, -0.8f), new(-0.8f, 0.6f)];

    /// <summary>A camera on a fractional position, widened <paramref name="scale"/> times, jolted along <paramref name="direction"/> (6 units at rest: the maximum).</summary>
    private static Camera2D Jolted(PixelZoomMode mode, float scale, int width, int height, XVector2? direction)
    {
        var camera = new Camera2D();
        camera.SetViewportScaled(width, height, Settings, 1f, pixelArt: true, scale, mode);
        var at = new XVector2(500.3f, 400.7f);
        camera.SnapTo(at);
        if (direction is { } d) camera.Jolt(d, 6f);
        camera.Update(0.0001f, at, at, false, Settings, 1f);
        return camera;
    }

    /// <summary>Where the picture puts a world point, through the path the renderer takes in this mode.</summary>
    private static XVector2 Drawn(Camera2D camera, XVector2 world)
    {
        // Screen mode (no pixel-art image): the world is drawn straight on the screen through SceneTransform.
        if (camera.PixelScale == 0) return XVector2.Transform(world, camera.SceneTransform);
        XVector2 center = camera.Position + camera.ShakeOffset + camera.JoltOffset;
        var snapped = new XVector2(MathF.Floor(center.X), MathF.Floor(center.Y));
        var half = new XVector2(camera.SceneSize.X / 2, camera.SceneSize.Y / 2);
        return Corner(camera) + (world - snapped + half) * camera.SceneScale;
    }

    private static XVector2 Corner(Camera2D camera) =>
        camera.ContinuousPixels ? camera.SceneOrigin : new XVector2(camera.SceneDestination.X, camera.SceneDestination.Y);

    [Theory]
    [MemberData(nameof(Cases))]
    public void The_jolt_moves_the_picture_and_never_the_aim(PixelZoomMode mode, float scale, int width, int height)
    {
        var world = new XVector2(530f, 380f);
        Camera2D still = Jolted(mode, scale, width, height, null);
        foreach (XVector2 direction in Directions)
        {
            Camera2D camera = Jolted(mode, scale, width, height, direction);
            XVector2 jolt = camera.JoltOffset;
            Assert.True(jolt.Length() > 5.5f, $"jolt {jolt}");
            Assert.True(Math.Abs(XVector2.Dot(XVector2.Normalize(jolt), direction) - 1f) < 1e-3f);

            // The aim does not move.
            Assert.Equal(still.WorldToScreen(world), camera.WorldToScreen(world));
            Assert.Equal(still.ScreenToWorld(new XVector2(100f, 200f)), camera.ScreenToWorld(new XVector2(100f, 200f)));

            // The picture moves by the jolt, against it: exactly with any zoom; within the rounding to whole pixels otherwise.
            XVector2 moved = Drawn(camera, world) - camera.WorldToScreen(world);
            XVector2 expected = -jolt * (camera.PixelScale == 0 ? camera.Zoom : camera.SceneScale);
            float tolerance = camera.ContinuousPixels || camera.PixelScale == 0 ? 0.01f : camera.SceneScale + 0.51f;
            Assert.True(XVector2.Distance(moved, expected) <= tolerance,
                $"{mode} x{scale} {width}x{height} {direction}: moved {moved}, expected {expected} (continuous {camera.ContinuousPixels})");

            // And it still covers the whole screen (in screen mode the image is the screen).
            if (camera.PixelScale == 0) continue;
            XVector2 corner = Corner(camera);
            XVector2 end = corner + new XVector2(camera.SceneSize.X, camera.SceneSize.Y) * camera.SceneScale;
            Assert.True(corner.X <= 0.5f && corner.Y <= 0.5f && end.X >= width - 0.5f && end.Y >= height - 0.5f,
                $"{mode} x{scale} {width}x{height} {direction}: picture {corner} to {end}");
        }
    }

    /// <summary>
    /// The camera's own punch (shots, hits: in <see cref="Camera2D.ShakeOffset"/>, unlike the jolt) still moves the
    /// picture with the aim in the zoom at any scale: the picture stays where the transform puts the world.
    /// </summary>
    [Theory]
    [MemberData(nameof(Cases))]
    public void The_punch_of_the_camera_still_moves_the_picture_with_the_world(PixelZoomMode mode, float scale, int width, int height)
    {
        var world = new XVector2(530f, 380f);
        foreach (XVector2 direction in Directions)
        {
            var camera = new Camera2D();
            camera.SetViewportScaled(width, height, Settings, 1f, pixelArt: true, scale, mode);
            var at = new XVector2(500.3f, 400.7f);
            camera.SnapTo(at);
            camera.Punch(direction, 10f);
            camera.Update(0.0001f, at, at, false, Settings, 1f);
            Assert.True(camera.ShakeOffset.Length() > 5f, $"punch {camera.ShakeOffset}");
            float tolerance = camera.ContinuousPixels || camera.PixelScale == 0 ? 0.01f : camera.SceneScale + 0.51f;
            Assert.True(XVector2.Distance(Drawn(camera, world), camera.WorldToScreen(world)) <= tolerance,
                $"{mode} x{scale} {width}x{height} {direction}: drawn {Drawn(camera, world)}, aim {camera.WorldToScreen(world)}");
        }
    }

    /// <summary>The cases do exercise the zoom at any scale (the path of S2), not only whole factors.</summary>
    [Fact]
    public void The_cases_include_the_continuous_zoom()
    {
        int continuous = Cases().Count(c => Jolted((PixelZoomMode)c[0], (float)c[1], (int)c[2], (int)c[3], null).ContinuousPixels);
        Assert.True(continuous >= 40, $"{continuous}");
    }
}
