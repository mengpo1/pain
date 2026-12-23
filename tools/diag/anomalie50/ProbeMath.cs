namespace TopDown.Core.Geometry;

/// <summary>Diagnostic only (anomaly #50): each function goes through MathF, or through Math in double then rounded, per variant.</summary>
public static class ProbeMath
{
    public static bool WideAtan2, WideSinCos, WideExp, WideAsin;

    /// <summary>Atan2 calls whose two results differ, since the last reset (bits of the arguments and results of the first).</summary>
    public static long Calls, Differ;
    public static string? First;

    public static void Set(string variant)
    {
        bool all = variant.StartsWith("all");
        WideAtan2 = all || variant.Contains("atan2");
        WideSinCos = all || variant.Contains("sincos");
        StableSide = variant.Contains("side");
        WideExp = all || variant.Contains("exp");
        WideAsin = all || variant.Contains("asin");
    }

    /// <summary>ExecutionPose.SideOf: with StableSide, a killer on the axis of the body (within the slack, in pixels) takes the right side.</summary>
    public static bool StableSide;
    public const float SideSlack = 0.01f;
    public static readonly List<float> Offsets = [];

    public static int Side(float offset)
    {
        Offsets.Add(offset);
        return offset < (StableSide ? -SideSlack : 0f) ? -1 : 1;
    }

    public static float Atan2(float y, float x)
    {
        float narrow = MathF.Atan2(y, x), wide = (float)Math.Atan2(y, x);
        Calls++;
        if (BitConverter.SingleToInt32Bits(narrow) != BitConverter.SingleToInt32Bits(wide))
        {
            Differ++;
            First ??= FormattableString.Invariant($"atan2f({y:R}, {x:R}) = {narrow:R}, correctly rounded {wide:R}, from {new System.Diagnostics.StackTrace(1).GetFrames().Take(4).Select(f => f.GetMethod()?.DeclaringType?.Name + "." + f.GetMethod()?.Name).Aggregate((a, b) => a + " < " + b)}");
        }

        return WideAtan2 ? wide : narrow;
    }

    public static float Sin(float x) => WideSinCos ? (float)Math.Sin(x) : MathF.Sin(x);
    public static float Cos(float x) => WideSinCos ? (float)Math.Cos(x) : MathF.Cos(x);
    public static float Exp(float x) => WideExp ? (float)Math.Exp(x) : MathF.Exp(x);
    public static float Asin(float x) => WideAsin ? (float)Math.Asin(x) : MathF.Asin(x);
}
