using TopDown.Core.Ground;

namespace TopDown.Core.Presentation;

/// <summary>
/// ACTION-03/E2: chooses the sounds of a feedback cue (<see cref="FeedbackCueSettings"/>): one variant of each layer,
/// never the same variant twice in a row, and nothing when the same cue sounded less than its minimum interval ago
/// (several counter-attacks at once, or in a row, do not pile up). Presentation only: it has no effect on the
/// simulation, and its own generator never shifts the world's draws.
/// </summary>
public sealed class CuePicker
{
    private readonly int _seed;
    private Random _random;
    private readonly Dictionary<string, int> _lastVariant = new(StringComparer.Ordinal);
    private readonly Dictionary<string, float> _lastTime = new(StringComparer.Ordinal);

    public CuePicker(int seed = 35)
    {
        _seed = seed;
        _random = new Random(seed);
    }

    /// <summary>Forgets what played (a new attempt).</summary>
    public void Reset()
    {
        _random = new Random(_seed);
        _lastVariant.Clear();
        _lastTime.Clear();
    }

    /// <summary>
    /// The sound ids to play now for <paramref name="cue"/>: its impact and its voice at the event, or its recovery
    /// sound at the end (<paramref name="recover"/>). Empty when that part of the cue sounded too recently.
    /// </summary>
    public IReadOnlyList<string> Pick(string cue, FeedbackCueSettings settings, bool recover, float time)
    {
        string gate = recover ? cue + "#recover" : cue;
        if (_lastTime.TryGetValue(gate, out float last) && time - last < settings.MinInterval) return [];
        var ids = new List<string>(2);
        if (recover)
        {
            if (Variant(cue + "#recover", settings.Recover) is { } recovery) ids.Add(recovery);
        }
        else
        {
            if (Variant(cue + "#impact", settings.Impact) is { } impact) ids.Add(impact);
            if (Variant(cue + "#voice", settings.Voice) is { } voice) ids.Add(voice);
        }

        if (ids.Count > 0) _lastTime[gate] = time;
        return ids;
    }

    /// <summary>A variant other than the previous one of this layer (when there are two or more).</summary>
    private string? Variant(string layer, List<string> variants)
    {
        if (variants.Count == 0) return null;
        int previous = _lastVariant.TryGetValue(layer, out int p) ? p : -1;
        int index = _random.Next(variants.Count);
        if (variants.Count > 1 && index == previous) index = (index + 1 + _random.Next(variants.Count - 1)) % variants.Count;
        _lastVariant[layer] = index;
        return variants[index];
    }
}
