namespace TopDown.Core.Fairness;

/// <summary>
/// Moves the visible height between what the tiles ask for: it widens at once, over
/// <see cref="FramingSettings.TransitionTime"/>, and narrows only when a narrower demand has lasted
/// <see cref="FramingSettings.HoldTime"/>, over <see cref="FramingSettings.ReturnTime"/>. It runs on the
/// simulation clock from the player's position alone, so the same run always frames the same way and the
/// engagement rules can rely on it.
/// </summary>
public sealed class FramingDirector
{
    private readonly FramingSettings _settings;
    private float _from;
    private float _elapsed;
    private float _duration;
    private float _narrowerFor;

    public FramingDirector(FramingSettings settings, float start)
    {
        _settings = settings;
        Goal = _from = ViewHeight = PreviousViewHeight = start;
    }

    /// <summary>Visible height now, in units.</summary>
    public float ViewHeight { get; private set; }

    /// <summary>Visible height one step earlier (to draw between two steps).</summary>
    public float PreviousViewHeight { get; private set; }

    /// <summary>Height the view is moving to.</summary>
    public float Goal { get; private set; }

    /// <summary>True while the view is changing.</summary>
    public bool Moving => _elapsed < _duration;

    /// <summary>Advances by <paramref name="dt"/> with what the player's tile asks for (0: nothing known, keep).</summary>
    public void Update(float dt, float asked)
    {
        PreviousViewHeight = ViewHeight;
        if (asked > 0f)
        {
            if (asked > Goal)
            {
                Start(asked, _settings.TransitionTime);
                _narrowerFor = 0f;
            }
            else if (asked < Goal)
            {
                _narrowerFor += dt;
                if (_narrowerFor >= _settings.HoldTime)
                {
                    Start(asked, _settings.ReturnTime);
                    _narrowerFor = 0f;
                }
            }
            else
            {
                _narrowerFor = 0f;
            }
        }

        if (_elapsed >= _duration) return;
        _elapsed = MathF.Min(_duration, _elapsed + dt);
        float t = _duration <= 0f ? 1f : _elapsed / _duration;
        // Eased, and in zoom rather than in height, so the image grows at an even pace.
        float eased = t * t * (3f - 2f * t);
        ViewHeight = 1f / Lerp(1f / _from, 1f / Goal, eased);
        if (_elapsed >= _duration) ViewHeight = Goal;
    }

    private void Start(float goal, float duration)
    {
        _from = ViewHeight;
        Goal = goal;
        _elapsed = 0f;
        _duration = MathF.Max(0f, duration);
        if (_duration <= 0f) ViewHeight = goal;
    }

    private static float Lerp(float a, float b, float t) => a + (b - a) * t;
}
