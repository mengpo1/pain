using Microsoft.Xna.Framework.Graphics;

namespace TopDown.Desktop.Screens;

/// <summary>One state of the application (menu, gameplay…). The host shows one at a time.</summary>
public abstract class Screen : IDisposable
{
    protected Screen(GameHost host) => Host = host;

    protected GameHost Host { get; }
    protected GameSession Session => Host.Session;

    /// <summary>Shows the operating system cursor (menus) or hides it (gameplay crosshair).</summary>
    public virtual bool ShowSystemCursor => true;

    /// <summary>
    /// INTEGRATION-01/E1 (T7): one line on what the screen shows, written to the log with a screenshot so that a check
    /// of the picture can also check what it was taken of (zoom, tremor, struggle). Null: nothing to add.
    /// </summary>
    public virtual string? CaptureNote => null;

    public abstract void Update(float dt);
    public abstract void Draw(SpriteBatch batch, float dt);

    public virtual void Dispose()
    {
    }
}
