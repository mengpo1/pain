using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Audio;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using TopDown.Content;
using TopDown.Content.Json;
using TopDown.Core.Definitions;
using TopDown.Desktop.Input;
using TopDown.Desktop.Screens;
using TopDown.Desktop.Ui;

namespace TopDown.Desktop;

/// <summary>Command-line options.</summary>
public sealed class LaunchOptions
{
    public string? ContentRoot { get; set; }
    public string? ModsRoot { get; set; }
    public string? Profile { get; set; }
    public List<string> ExtraMods { get; } = new();
    public string? Level { get; set; }
    public string? Language { get; set; }
    public string? Screenshot { get; set; }
    public int? Frames { get; set; }

    /// <summary>With <see cref="Screenshot"/>: also save every frame from this one on (name_0123.png), 60 per game second, for videos.</summary>
    public int? RecordFrom { get; set; }
    public bool Autopilot { get; set; }
    public string? Modifier { get; set; }

    /// <summary>ACTION-04/E2: difficulty level for this session, in place of the saved one (which is not overwritten).</summary>
    public string? Difficulty { get; set; }
    public bool Mute { get; set; }
    public int? Width { get; set; }
    public int? Height { get; set; }

    /// <summary>ACTION-03 prototype: floor rules on or off, preset and preferred position (pack with a ground.json).</summary>
    public bool? Ground { get; set; }
    public string? GroundPreset { get; set; }
    public string? GroundPrefer { get; set; }

    /// <summary>ACTION-03/E1: configuration a pair prefers (lateralPair, holdAndStrike, doubleHold).</summary>
    public string? GroundDuo { get; set; }

    /// <summary>ACTION-03/E2: reversal mode (off, contextual, explicit) instead of the settings'.</summary>
    public string? GroundReversal { get; set; }

    /// <summary>ACTION-03/E3: accents of the charter of impacts ("all", "visual", "sound", "off"), null for all.</summary>
    public string? GroundFx { get; set; }

    /// <summary>ACTION-03/E1: seconds into each attempt at which the J test key is pressed by itself (captures).</summary>
    public float? GroundRival { get; set; }

    /// <summary>ACTION-03/E4: seconds into each attempt at which the game pauses by itself for one second (captures).</summary>
    public float? PauseAt { get; set; }

    /// <summary>ACTION-03/E4: the "stress red" setting for this run (0 to 1), in place of the saved one.</summary>
    public float? StressRed { get; set; }

    /// <summary>Autopilot: presses per second on the floor and in a struggle.</summary>
    public float? Mash { get; set; }

    /// <summary>Autopilot that stands still and only presses on the floor.</summary>
    public bool Passive { get; set; }
    /// <summary>Debug layers on at start (same names as the keys F1 to F8 toggle).</summary>
    public List<string> DebugLayers { get; } = new();

    /// <summary>Framing experiment (ACTION-02): variant, preset and pixel zoom to start with.</summary>
    public string? Variant { get; set; }
    public string? Preset { get; set; }
    public string? PixelZoom { get; set; }
}

/// <summary>
/// What is being compared in the framing experiment (ACTION-02). Kept by the host so that a choice made
/// while playing survives restarts and level changes; unused without a <c>fairness.json</c>.
/// </summary>
public sealed class FairnessChoices
{
    /// <summary>Variant chosen by the player; null: the one of the settings.</summary>
    public TopDown.Core.Fairness.FairnessVariant? Variant { get; set; }

    /// <summary>Pixel zoom chosen by the player; null: the one of the settings.</summary>
    public TopDown.Core.Fairness.PixelZoomMode? PixelZoom { get; set; }

    /// <summary>Index of the preset in use; -1: the settings as written.</summary>
    public int Preset { get; set; } = -1;

    public bool ShowLabel { get; set; } = true;
}

/// <summary>The MonoGame application: window, main loop, current screen and content session.</summary>
public sealed class GameHost : Game
{
    private readonly GraphicsDeviceManager _graphics;
    private readonly LaunchOptions _options;
    private SpriteBatch _batch = null!;
    private Screen? _screen;
    private Screen? _nextScreen;
    private int _frame;
    private bool _audioAvailable;

    /// <summary>With --frames, the mean frame time is logged from this frame on (the first ones load things).</summary>
    private const int TimedFromFrame = 30;
    private readonly System.Diagnostics.Stopwatch _timer = new();

    public GameHost(LaunchOptions options)
    {
        _options = options;
        Paths = new AppPaths(options.ContentRoot, options.ModsRoot);
        Log.Open(Paths.LogFile);
        Settings = UserSettings.Load(Paths.SettingsFile);
        // ACTION-04/E2 (R1 guide): where this run reads and writes its settings, so that a test can check its isolation.
        Log.Info($"Settings file: {Paths.SettingsFile}; log file: {Paths.LogFile}.");
        if (options.Language is not null) Settings.Language = options.Language;

        _graphics = new GraphicsDeviceManager(this)
        {
            PreferredBackBufferWidth = options.Width ?? Settings.WindowWidth,
            PreferredBackBufferHeight = options.Height ?? Settings.WindowHeight,
            IsFullScreen = Settings.Fullscreen && options.Screenshot is null,
            SynchronizeWithVerticalRetrace = Settings.VSync,
            HardwareModeSwitch = false,
        };
        IsFixedTimeStep = false;
        Window.AllowUserResizing = true;
        Window.ClientSizeChanged += (_, _) => OnResize();
        Input = new InputState(InputBindings.Create(Settings.Bindings, Log.Warning));
        Difficulty = new DifficultySelection(options.Difficulty, Log.Warning);
    }

    public AppPaths Paths { get; }
    public UserSettings Settings { get; }
    public InputState Input { get; }
    public DebugOverlay Debug { get; } = new();
    public FairnessChoices Fairness { get; } = new();

    /// <summary>ACTION-04/E2: the difficulty level the next level is played at (only with a pack that has a difficulty.json).</summary>
    public DifficultySelection Difficulty { get; }

    /// <summary>
    /// ACTION-04/E2: the player changes the difficulty (main menu, end-of-level screen; never during a level). Saved for the
    /// loaded profile. Does nothing where the profile has no catalog or a single level.
    /// </summary>
    private void LoadDifficulty()
    {
        Difficulty.Load(Session.Content.Difficulty, Settings, Session.Profile.Id);
        if (Difficulty.Active is { } level) Log.Info($"Difficulty of profile '{Session.Profile.Id}': {level.Name} ({Difficulty.Source}).");
    }

    public bool CycleDifficulty(int step)
    {
        if (!Difficulty.Cycle(step, Settings, Session.Profile.Id)) return false;
        Log.Info($"Difficulty of profile '{Session.Profile.Id}': {Difficulty.Active!.Name} (saved).");
        SaveSettings();
        return true;
    }

    /// <summary>ACTION-03 prototype: the floor rules the next world gets (only with a pack that has a ground.json).</summary>
    public GroundChoice Ground { get; } = new();

    /// <summary>Autopilot: presses per second on the floor and in a struggle.</summary>
    public float MashRate => _options.Mash ?? 7f;

    /// <summary>Autopilot that stands still and only presses on the floor.</summary>
    public bool PassiveAutopilot => _options.Passive;

    /// <summary>ACTION-03/E1: seconds into each attempt at which the J test key acts by itself, if set.</summary>
    public float? GroundRivalAt => _options.GroundRival;

    /// <summary>ACTION-03/E4: seconds into each attempt at which the game pauses by itself for one second, if set.</summary>
    public float? PauseAt => _options.PauseAt;

    /// <summary>ACTION-03/E4: how much of the stress red is drawn (the command line's, else the player's setting).</summary>
    public float StressRed => Math.Clamp(_options.StressRed ?? Settings.StressRed, 0f, 1f);

    /// <summary>
    /// Gives the definitions the floor rules chosen in <see cref="Ground"/>: the pack's settings or one of its
    /// presets, or none at all (the base rules). Does nothing without a ground.json.
    /// </summary>
    public void ApplyGroundChoice()
    {
        ContentDatabase content = Session.Content;
        if (content.Ground is not { } catalog)
        {
            if (!Ground.Enabled || Ground.Preset is not null || Ground.Prefer is not null)
                Log.Warning("Floor rule options are ignored: no loaded pack has a ground.json (see docs/review/action-03).");
            return;
        }

        if (Ground.Preset is { } name && catalog.Preset(name) is null)
            Log.Warning($"Unknown floor rules preset '{name}'. Known: {string.Join(", ", catalog.Presets.Select(p => p.Name))}.");
        content.Definitions.Ground = Ground.Resolve(catalog);
    }
    public GameSession Session { get; private set; } = null!;
    public IReadOnlyList<ProfileDefinition> Profiles { get; private set; } = [];

    protected override void LoadContent()
    {
        _batch = new SpriteBatch(GraphicsDevice);
        _audioAvailable = !_options.Mute && ProbeAudio();
        Profiles = LoadProfiles();
        ProfileDefinition profile = Profiles.FirstOrDefault(p => p.Id == (_options.Profile ?? Settings.Profile)) ?? Profiles[0];
        if (_options.ExtraMods.Count > 0)
            profile = new ProfileDefinition { Id = profile.Id, NameKey = profile.NameKey, Mods = [.. profile.Mods, .. _options.ExtraMods] };

        Session = GameSession.Load(GraphicsDevice, Paths, Settings, profile, _audioAvailable);
        LoadDifficulty();
        ApplyFairnessOptions();
        if (_options.Ground is { } groundRules) Ground.Enabled = groundRules;
        Ground.Preset = _options.GroundPreset;
        Ground.Prefer = _options.GroundPrefer;
        Ground.PreferDuo = _options.GroundDuo;
        Ground.Reversal = _options.GroundReversal;
        Ground.Fx = _options.GroundFx;
        ApplyGroundChoice();
        UpdateTitle();
        OnResize();
        SetScreen(CreateFirstScreen());
    }

    private void ApplyFairnessOptions()
    {
        Debug.Enable(_options.DebugLayers, Log.Warning);
        if (_options.Variant is { } variant)
        {
            if (Enum.TryParse(variant, true, out TopDown.Core.Fairness.FairnessVariant parsed)) Fairness.Variant = parsed;
            else Log.Warning($"Unknown variant '{variant}' (A, B, C or D).");
        }

        if (_options.PixelZoom is { } zoom)
        {
            if (Enum.TryParse(zoom, true, out TopDown.Core.Fairness.PixelZoomMode parsed)) Fairness.PixelZoom = parsed;
            else Log.Warning($"Unknown pixel zoom '{zoom}' (integer, nearest, sharp, bilinear or screen).");
        }

        if (_options.Preset is { } preset)
        {
            int index = Session.Content.Fairness?.Presets.ToList().FindIndex(p => string.Equals(p.Name, preset, StringComparison.OrdinalIgnoreCase)) ?? -1;
            if (index >= 0) Fairness.Preset = index;
            else Log.Warning($"Unknown preset '{preset}'.");
        }

        if ((_options.Variant ?? _options.PixelZoom ?? _options.Preset) is not null && Session.Content.Fairness is null)
            Log.Warning("--variant, --preset and --pixel-zoom need a pack with a fairness.json (e.g. --mods tools/Prototypes --mod action02).");
    }

    private Screen CreateFirstScreen()
    {
        if (_options.Level is null) return new MenuScreen(this);
        ContentDatabase content = Session.Content;
        if (!content.Levels.TryGetValue(_options.Level, out LevelDefinition? level) || content.InvalidLevels.Contains(level.Id))
        {
            Log.Error($"Level '{_options.Level}' does not exist or is invalid; opening the menu.");
            return new MenuScreen(this);
        }

        List<LevelDefinition> playlist = content.PlayableCampaign.ToList();
        int index = playlist.FindIndex(l => l.Id == level.Id);
        if (index < 0)
        {
            playlist = [level];
            index = 0;
        }

        content.Definitions.Modifiers.TryGetValue(_options.Modifier ?? Settings.Modifier ?? "", out ModifierDefinition? modifier);
        return new PlayScreen(this, playlist, index, modifier ?? ModifierDefinition.None, _options.Autopilot);
    }

    /// <summary>Profiles from Content/profiles.json; "base only" if the file is missing.</summary>
    private List<ProfileDefinition> LoadProfiles()
    {
        var fallback = new List<ProfileDefinition> { new() { Id = "action", NameKey = "profile.action" } };
        if (!File.Exists(Paths.ProfilesFile)) return fallback;
        try
        {
            var node = ContentJson.ParseFile(Paths.ProfilesFile);
            List<ProfileDefinition>? profiles = node?["profiles"] is { } list ? ContentJson.Deserialize<List<ProfileDefinition>>(list) : null;
            return profiles is { Count: > 0 } ? profiles : fallback;
        }
        catch (Exception exception) when (exception is System.Text.Json.JsonException or IOException or InvalidOperationException)
        {
            Log.Error($"Invalid {Paths.ProfilesFile}: {exception.Message}");
            return fallback;
        }
    }

    private static bool ProbeAudio()
    {
        try
        {
            _ = SoundEffect.MasterVolume;
            using var probe = new DynamicSoundEffectInstance(22050, AudioChannels.Mono);
            return true;
        }
        catch (Exception exception) when (exception is NoAudioHardwareException or InvalidOperationException or TypeInitializationException or DllNotFoundException)
        {
            Log.Warning($"Audio unavailable, the game runs silently: {exception.Message}");
            return false;
        }
    }

    public void SetScreen(Screen screen) => _nextScreen = screen;

    /// <summary>Reloads all content with another set of mods (menu "Profile" option).</summary>
    public void ChangeProfile(ProfileDefinition profile)
    {
        Settings.Profile = profile.Id;
        SaveSettings();
        ReloadSession(profile);
    }

    /// <summary>Re-reads content files from disk (F9): edit JSON, press F9, see the change.</summary>
    public void ReloadSession(ProfileDefinition? profile = null)
    {
        _screen?.Dispose();
        _screen = null;
        _nextScreen?.Dispose();
        _nextScreen = null;
        Session.Dispose();
        Session = GameSession.Load(GraphicsDevice, Paths, Settings, profile ?? Session.Profile, _audioAvailable);
        LoadDifficulty();
        ApplyGroundChoice();
        UpdateTitle();
        OnResize();
        SetScreen(new MenuScreen(this));
    }

    public void SaveSettings() => Settings.Save(Paths.SettingsFile);

    public void UpdateTitle() => Window.Title = Session.Texts.Get(Session.Content.Game.TitleKey);

    public void ToggleFullscreen()
    {
        Settings.Fullscreen = !Settings.Fullscreen;
        _graphics.IsFullScreen = Settings.Fullscreen;
        _graphics.ApplyChanges();
        SaveSettings();
        OnResize();
    }

    private void OnResize()
    {
        if (Session is null) return;
        Rectangle bounds = Window.ClientBounds;
        if (!_graphics.IsFullScreen && bounds.Width > 0 && bounds.Height > 0 &&
            (bounds.Width != _graphics.PreferredBackBufferWidth || bounds.Height != _graphics.PreferredBackBufferHeight))
        {
            _graphics.PreferredBackBufferWidth = bounds.Width;
            _graphics.PreferredBackBufferHeight = bounds.Height;
            _graphics.ApplyChanges();
        }

        Session.Ui.Scale = MathF.Max(0.6f, GraphicsDevice.Viewport.Height / 720f);
    }

    protected override void Update(GameTime gameTime)
    {
        if (_nextScreen is not null)
        {
            _screen?.Dispose();
            _screen = _nextScreen;
            _nextScreen = null;
        }

        float dt = (float)gameTime.ElapsedGameTime.TotalSeconds;
        Input.Enabled = IsActive || _options.Autopilot;
        Input.Update();
        if (Input.KeyPressed(Keys.F11)) ToggleFullscreen();
        if (Input.KeyPressed(Keys.F9))
        {
            Log.Info("Reloading content (F9).");
            ReloadSession();
            return;
        }

        if (_options.Screenshot is not null) dt = 1f / 60f;
        _screen?.Update(dt);
        IsMouseVisible = _screen?.ShowSystemCursor ?? true;
        Session.Audio.Update(dt);
        base.Update(gameTime);
    }

    protected override void Draw(GameTime gameTime)
    {
        float dt = _options.Screenshot is not null ? 1f / 60f : (float)gameTime.ElapsedGameTime.TotalSeconds;
        // ACTION-03/E3: the screen asked the whole image to tremble: drawn off screen, then put down shifted.
        Vector2 tremor = Tremor;
        bool shifted = tremor != Vector2.Zero;
        _drawnTremor = tremor;
        if (shifted) EnsureFrame();
        GraphicsDevice.SetRenderTarget(shifted ? _frameTarget : null);
        GraphicsDevice.Clear(Color.Black);
        _screen?.Draw(_batch, dt);
        if (shifted)
        {
            GraphicsDevice.SetRenderTarget(null);
            GraphicsDevice.Clear(Color.Black);
            _batch.Begin(SpriteSortMode.Deferred, BlendState.Opaque, SamplerState.PointClamp);
            _batch.Draw(_frameTarget!, new Vector2(MathF.Round(tremor.X), MathF.Round(tremor.Y)), Color.White);
            _batch.End();
        }

        base.Draw(gameTime);

        _frame++;
        if (_frame == TimedFromFrame) _timer.Restart();
        if (_options.RecordFrom is { } from && _frame >= from && _options.Screenshot is { } pattern
            && !(_options.Frames is { } last && _frame >= last))
            SaveScreenshot(Path.Combine(Path.GetDirectoryName(pattern) ?? ".", $"{Path.GetFileNameWithoutExtension(pattern)}_{_frame:0000}.png"), quiet: true);
        if (_options.Frames is { } frames && _frame >= frames)
        {
            if (_options.Screenshot is { } path) SaveScreenshot(path);
            if (_frame > TimedFromFrame)
                Log.Info(FormattableString.Invariant($"Frame time: {_timer.Elapsed.TotalMilliseconds / (_frame - TimedFromFrame):0.000} ms on average over {_frame - TimedFromFrame} frames (update and draw)."));
            Log.Info($"Stopping after {_frame} frames as requested.");
            Exit();
        }
    }

    /// <summary>
    /// ACTION-03/E3: how far to move the whole drawn image this frame (screen pixels), set by the screen (the stress of
    /// the floor fights). Zero: drawn straight to the window, as before. The aim and the mouse are not moved.
    /// </summary>
    public Vector2 Tremor { get; set; }

    private RenderTarget2D? _frameTarget;

    /// <summary>The tremor of the last frame drawn (INTEGRATION-01/E1, T7: written to the log with the screenshot).</summary>
    private Vector2 _drawnTremor;

    private void EnsureFrame()
    {
        int width = Math.Max(1, GraphicsDevice.PresentationParameters.BackBufferWidth);
        int height = Math.Max(1, GraphicsDevice.PresentationParameters.BackBufferHeight);
        if (_frameTarget is not null && _frameTarget.Width == width && _frameTarget.Height == height) return;
        _frameTarget?.Dispose();
        _frameTarget = new RenderTarget2D(GraphicsDevice, width, height, false, SurfaceFormat.Color, DepthFormat.None);
    }

    private void SaveScreenshot(string path, bool quiet = false)
    {
        int width = GraphicsDevice.PresentationParameters.BackBufferWidth;
        int height = GraphicsDevice.PresentationParameters.BackBufferHeight;
        var data = new Color[width * height];
        GraphicsDevice.GetBackBufferData(data);
        using var texture = new Texture2D(GraphicsDevice, width, height);
        texture.SetData(data);
        using FileStream stream = File.Create(path);
        texture.SaveAsPng(stream, width, height);
        if (quiet) return;
        Log.Info($"Screenshot saved to {path}.");
        Log.Info(FormattableString.Invariant(
            $"Screenshot state: tremor {_drawnTremor.X:0.00},{_drawnTremor.Y:0.00} (drawn off screen: {(_drawnTremor != Vector2.Zero ? "yes" : "no")}); {_screen?.CaptureNote ?? "-"}"));
    }

    protected override void UnloadContent()
    {
        _screen?.Dispose();
        Session?.Dispose();
        _batch?.Dispose();
        _frameTarget?.Dispose();
        Log.Close();
        base.UnloadContent();
    }
}
