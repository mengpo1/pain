namespace TopDown.Desktop.Ui;

/// <summary>
/// INTEGRATION-01/E1 (mengpo1/pain#48), S3: the one-line status banners of the prototype packs at the top of the screen.
/// Each pack alone keeps its own place (the floor rules' line at 8, the framing line at 6, in UI units); with both packs
/// loaded, the framing line goes one line lower instead of being written over the floor rules' line.
/// </summary>
public static class DiagnosticBanners
{
    /// <summary>Text size of the banners, in UI units.</summary>
    public const float TextSize = 14f;

    /// <summary>From one banner's top to the next: more than the text, its descenders and its shadow.</summary>
    public const float LineSpacing = 20f;

    /// <summary>Top of the floor rules' banner (ACTION-03 packs), as before the integration.</summary>
    public static float GroundTop(float scale) => 8f * scale;

    /// <summary>Top of the framing banner (ACTION-02 pack): its own place alone, under the floor rules' banner when there is one.</summary>
    public static float FairnessTop(float scale, bool groundBanner) => (groundBanner ? 8f + LineSpacing : 6f) * scale;
}
