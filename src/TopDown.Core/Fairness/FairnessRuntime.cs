using System.Numerics;
using TopDown.Core.World;

namespace TopDown.Core.Fairness;

/// <summary>
/// What a world keeps of the experiment: the variant in use, the framing asked by its tiles and where the
/// view stands. It is simulation state. The camera reads <see cref="Director"/> to draw; the enemies read
/// <see cref="MayEngage"/>; nothing here reads the camera back.
/// </summary>
public sealed class FairnessRuntime
{
    private readonly GameWorld _world;

    internal FairnessRuntime(GameWorld world, FairnessSettings settings)
    {
        _world = world;
        Settings = settings;
        Variant = settings.Variant;
        Map = BuildMap(world, settings);
        Director = new FramingDirector(settings.Framing, StartHeight(world, settings, Map));
    }

    public FairnessSettings Settings { get; private set; }

    /// <summary>The variant in use; it may be changed while playing to compare.</summary>
    public FairnessVariant Variant { get; set; }

    public FramingMap Map { get; private set; }
    public FramingDirector Director { get; private set; }

    public bool FramingActive => Variant != FairnessVariant.A;
    public bool EngagementActive => Variant == FairnessVariant.C;

    /// <summary>Replaces the settings while playing (another preset); the variant in use is kept.</summary>
    public void Apply(FairnessSettings settings)
    {
        Settings = settings;
        Map = BuildMap(_world, settings);
        Director = new FramingDirector(settings.Framing, StartHeight(_world, settings, Map));
    }

    internal void Update(float dt) => Director.Update(dt, _world.Player is { } player ? Map.At(player.Position) : 0f);

    /// <summary>
    /// Half the width and height of the view guaranteed around the player at rest, margin taken off: the view
    /// height of the moment, at the reference ratio.
    /// </summary>
    public Vector2 EnvelopeHalfSize
    {
        get
        {
            float height = Director.ViewHeight;
            float margin = Settings.Engagement.Margin;
            return new Vector2(
                MathF.Max(0f, height * MathF.Max(0.5f, Settings.Framing.ReferenceAspect) * 0.5f - margin),
                MathF.Max(0f, height * 0.5f - margin));
        }
    }

    /// <summary>True if someone at <paramref name="shooter"/> stands inside the view guaranteed around <paramref name="target"/>.</summary>
    public bool MayEngage(Vector2 shooter, Vector2 target)
    {
        if (!Settings.Engagement.Envelope) return true;
        Vector2 half = EnvelopeHalfSize;
        return MathF.Abs(shooter.X - target.X) <= half.X && MathF.Abs(shooter.Y - target.Y) <= half.Y;
    }

    /// <summary>Seconds of aim before a first shot from <paramref name="distance"/>.</summary>
    public float PrepareTime(float distance)
    {
        EngagementSettings engagement = Settings.Engagement;
        return engagement.CloseRange > 0f && distance <= engagement.CloseRange ? engagement.ClosePrepareTime : engagement.PrepareTime;
    }

    private static FramingMap BuildMap(GameWorld world, FairnessSettings settings) =>
        FramingMap.Build(world.Map, settings.Framing, settings.Zones.GetValueOrDefault(world.Level.Id));

    private static float StartHeight(GameWorld world, FairnessSettings settings, FramingMap map)
    {
        float asked = world.Player is { } player ? map.At(player.Position) : 0f;
        return asked > 0f ? asked : settings.Framing.Levels.Where(l => l > 0f).DefaultIfEmpty(400f).Min();
    }
}
