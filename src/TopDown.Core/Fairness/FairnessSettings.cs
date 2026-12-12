namespace TopDown.Core.Fairness;

/// <summary>Which parts of the experiment apply: the reference, the framing alone, or everything.</summary>
public enum FairnessVariant
{
    /// <summary>Reference: nothing below applies, the game behaves as without these settings.</summary>
    A,
    /// <summary>Framing by zones only.</summary>
    B,
    /// <summary>Framing, engagement envelope, aim preparation and its cues.</summary>
    C,
}

/// <summary>
/// Experimental settings of ACTION-02 (framing and fair engagement), read from the optional
/// <c>fairness.json</c> of the loaded packs. A session without that file has no such settings and none of
/// this code runs. Every value is a trial value.
/// </summary>
public sealed class FairnessSettings
{
    public FairnessVariant Variant { get; set; } = FairnessVariant.A;

    /// <summary>Shows which variant, preset and zoom are in use, for comparisons.</summary>
    public bool ShowLabel { get; set; } = true;

    public FramingSettings Framing { get; set; } = new();
    public EngagementSettings Engagement { get; set; } = new();
    public AimCueSettings Cues { get; set; } = new();

    /// <summary>Explicit framing zones, by level id.</summary>
    public Dictionary<string, List<FramingZone>> Zones { get; set; } = new();

    public bool FramingActive => Variant != FairnessVariant.A;
    public bool EngagementActive => Variant == FairnessVariant.C;
}

/// <summary>How the image of a pixel-art scene is enlarged when the zoom is not a whole number.</summary>
public enum PixelZoomMode
{
    /// <summary>Whole factors only, as today: the zoom is quantised and changes by cuts.</summary>
    Integer,
    /// <summary>Any factor, nearest neighbour: continuous zoom, pixels of uneven width.</summary>
    Nearest,
    /// <summary>Whole enlargement then smooth reduction: continuous zoom, even pixels with soft edges.</summary>
    Sharp,
    /// <summary>Any factor, bilinear: continuous zoom, blurred.</summary>
    Bilinear,
    /// <summary>The world is drawn at screen resolution: continuous zoom, sprite pixels off the screen grid.</summary>
    Screen,
}

/// <summary>The rule that chooses a visible height where no explicit zone does.</summary>
public enum GenericFraming
{
    /// <summary>No rule: the first level everywhere.</summary>
    None,
    /// <summary>By room: the smallest level that holds the room the tile belongs to. The same all over a room.</summary>
    Room,
    /// <summary>By sight: the smallest level that holds everything the walls let one see from the tile. Varies from tile to tile.</summary>
    Sight,
}

/// <summary>
/// The framing: how much of the world is shown, from the geometry around the player only. The visible
/// height is one of <see cref="Levels"/>, chosen per tile from explicit zones or, elsewhere, from how far the
/// walls let one see.
/// </summary>
public sealed class FramingSettings
{
    /// <summary>Visible world heights the camera may use, in units.</summary>
    public List<float> Levels { get; set; } = [400f, 500f, 615f];

    /// <summary>What decides the height outside explicit zones.</summary>
    public GenericFraming GenericRule { get; set; } = GenericFraming.Room;

    /// <summary>
    /// The generic rules measure rooms as if their doors were shut: a doorway bounds a room. Otherwise they
    /// see through every doorway, open or not.
    /// </summary>
    public bool DoorsBoundRooms { get; set; } = true;

    /// <summary>Room rule: the view must hold this share of the room's width and height (1: all of it, seen from its centre).</summary>
    public float RoomFactor { get; set; } = 1f;

    /// <summary>Sight rule: how far it looks for walls, in units.</summary>
    public float GenericRange { get; set; } = 440f;

    /// <summary>Sight rule: rays cast per tile.</summary>
    public int GenericRays { get; set; } = 48;

    /// <summary>Room kept around the room (room rule) or the farthest visible point (sight rule), in units.</summary>
    public float GenericMargin { get; set; } = 24f;

    /// <summary>A wider zone is announced this far ahead, along walkable tiles, in units.</summary>
    public float Anticipation { get; set; } = 64f;

    /// <summary>Seconds to widen the view.</summary>
    public float TransitionTime { get; set; } = 0.35f;

    /// <summary>Seconds to narrow it again.</summary>
    public float ReturnTime { get; set; } = 0.7f;

    /// <summary>Seconds a narrower zone must last before the view narrows.</summary>
    public float HoldTime { get; set; } = 1.5f;

    /// <summary>Screen ratio (width / height) the guaranteed view is computed for: the narrowest supported.</summary>
    public float ReferenceAspect { get; set; } = 4f / 3f;

    /// <summary>How pixel art is enlarged at a zoom that is not a whole number.</summary>
    public PixelZoomMode PixelZoom { get; set; } = PixelZoomMode.Sharp;
}

/// <summary>An explicit framing zone of a level, in tiles.</summary>
public sealed class FramingZone
{
    public string Id { get; set; } = "";
    public float X { get; set; }
    public float Y { get; set; }
    public float Width { get; set; }
    public float Height { get; set; }

    /// <summary>Visible world height inside the zone, in units.</summary>
    public float ViewHeight { get; set; } = 400f;
}

/// <summary>
/// When an armed enemy may start a targeted shot. Nothing here reads the camera, the mouse, the window or
/// the shake: the envelope is the view the framing guarantees around the player at rest.
/// </summary>
public sealed class EngagementSettings
{
    /// <summary>Enemies outside the guaranteed view come closer instead of shooting.</summary>
    public bool Envelope { get; set; } = true;

    /// <summary>
    /// Units taken off each side of the guaranteed view: the shooter's body, the camera lag behind a running
    /// player and part of the shake.
    /// </summary>
    public float Margin { get; set; } = 48f;

    /// <summary>Seconds of continuous aim before the first shot of an engagement.</summary>
    public float PrepareTime { get; set; } = 0.6f;

    /// <summary>The aim stops following the target this long before that first shot, in seconds.</summary>
    public float SteadyTime { get; set; } = 0.12f;

    /// <summary>Below this distance the preparation lasts <see cref="ClosePrepareTime"/>, in units (0: no such case).</summary>
    public float CloseRange { get; set; }

    /// <summary>Preparation at close range, in seconds.</summary>
    public float ClosePrepareTime { get; set; } = 0.6f;

    /// <summary>An aim broken for longer than this starts again from nothing, in seconds.</summary>
    public float AimGrace { get; set; } = 0.25f;

    /// <summary>
    /// Seconds during which an enemy that was attacked may answer from outside the envelope, still after its
    /// preparation (0: never).
    /// </summary>
    public float ReturnFireTime { get; set; }

    /// <summary>
    /// Seconds during which an enemy may answer, from outside the envelope and still after its preparation, a
    /// target that holds a firearm and has just fired it (0: never). Who opens fire from afar is shot back
    /// from afar.
    /// </summary>
    public float AnswerShotsTime { get; set; }
}

/// <summary>How the aim preparation shows and sounds. Asset ids, all replaceable.</summary>
public sealed class AimCueSettings
{
    /// <summary>Sound played where the enemy stands when it starts to aim.</summary>
    public string? AimSound { get; set; }

    public float AimSoundVolume { get; set; } = 0.9f;

    /// <summary>Sound played when the aim steadies, just before the shot.</summary>
    public string? SteadySound { get; set; }

    public float SteadySoundVolume { get; set; } = 0.8f;

    /// <summary>Length of the line drawn from the weapon while aiming, in units (0: none).</summary>
    public float AimLineLength { get; set; } = 56f;

    /// <summary>Draws a glint on the weapon while aiming, brighter as the shot nears.</summary>
    public bool Glint { get; set; } = true;

    /// <summary>Colour of both, as in themes ("#rrggbb").</summary>
    public string Color { get; set; } = "#ffe9a8";
}

/// <summary>The settings as loaded, with the named sets of changes that may be tried on top of them.</summary>
public sealed class FairnessCatalog
{
    public FairnessCatalog(FairnessSettings settings, IReadOnlyList<(string Name, FairnessSettings Settings)> presets)
    {
        Settings = settings;
        Presets = presets;
    }

    public FairnessSettings Settings { get; }

    /// <summary>Named variations, each a full set of settings (the base with its changes applied).</summary>
    public IReadOnlyList<(string Name, FairnessSettings Settings)> Presets { get; }
}
