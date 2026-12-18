using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using TopDown.Content;
using TopDown.Core.Ground;
using TopDown.Core.World;
using TopDown.Desktop.Graphics;
using TopDown.Desktop.Input;

namespace TopDown.Desktop.Ui;

/// <summary>Which floor rules the next world gets, chosen at launch or with the test keys (ACTION-03 prototype).</summary>
public sealed class GroundChoice
{
    /// <summary>False: the pack's rules are left out, characters get up by themselves as in the shipped game.</summary>
    public bool Enabled { get; set; } = true;

    /// <summary>Name of a preset of <c>ground.json</c>, or null for its plain settings.</summary>
    public string? Preset { get; set; }

    /// <summary>Position preferred for executions ("lateral", "mounted"), or null to leave the settings decide.</summary>
    public string? Prefer { get; set; }

    /// <summary>ACTION-03/E1: configuration of a pair preferred ("lateralPair"…), or null to leave the settings decide.</summary>
    public string? PreferDuo { get; set; }

    /// <summary>ACTION-03/E2: reversal mode ("off", "contextual", "explicit"), or null to leave the settings decide.</summary>
    public string? Reversal { get; set; }

    /// <summary>ACTION-03/E3: accents of impacts.json shown ("all", "visual", "sound", "off"), null for all.</summary>
    public string? Fx { get; set; }

    public static readonly string[] FxModes = ["all", "visual", "sound", "off"];

    /// <summary>
    /// The floor rules this choice gives (refactored out of <see cref="GameHost.ApplyGroundChoice"/> for INTEGRATION-01/E1,
    /// unchanged): none when switched off; the named preset; else the pack's own settings (e4-15 on the integration branch).
    /// An unknown preset name is dropped, so that the next restart does not ask for it again.
    /// </summary>
    public GroundSettings? Resolve(GroundCatalog catalog)
    {
        GroundSettings settings = catalog.Settings;
        if (Preset is { } name)
        {
            if (catalog.Preset(name) is { } preset) settings = preset;
            else Preset = null;
        }

        return Enabled ? settings : null;
    }

    /// <summary>The N key (unchanged, moved here for INTEGRATION-01/E1): the pack's settings, then each preset in turn, then back.</summary>
    public void NextPreset(GroundCatalog catalog)
    {
        int index = catalog.Presets.ToList().FindIndex(p => p.Name == Preset);
        Preset = index + 1 < catalog.Presets.Count ? catalog.Presets[index + 1].Name : null;
    }
}

/// <summary>
/// Placeholder display of the experimental ACTION-03 floor rules: knocked out or conscious, effort made to get
/// up, the gauge of a struggle and who pressed. Plain shapes and text, drawn only when a pack brings the rules.
/// </summary>
public sealed class GroundHud
{
    private readonly UiContext _ui;
    private readonly Hud _hud;
    private readonly Queue<float> _presses = new();
    private int _counted, _lost;

    /// <summary>ACTION-03/E3: a pack brings a charter of impacts (the banner shows its accents and the key Y).</summary>
    public bool Impacts { get; set; }

    public GroundHud(UiContext ui, Hud hud)
    {
        _ui = ui;
        _hud = hud;
    }

    private ThemeColors C => _ui.Colors;
    private float S => _ui.Scale;

    private string Tx(string key, string fallback) => _ui.Texts.Has(key) ? _ui.Texts.Get(key) : fallback;

    public void Clear()
    {
        _presses.Clear();
        _counted = _lost = 0;
    }

    /// <summary>Keeps the player's counted presses of the last second, to show the rhythm really obtained.</summary>
    public void Update(GameWorld world)
    {
        if (world.Player.Ground is not { } state) return;
        for (; _counted < state.Counted; _counted++) _presses.Enqueue(world.Time);
        _lost = state.Lost;
        while (_presses.Count > 0 && world.Time - _presses.Peek() > 1f) _presses.Dequeue();
    }

    /// <summary>The line that says which rules are in play (also when the pack's rules are switched off).</summary>
    public void DrawBanner(SpriteBatch batch, Rectangle screen, GroundChoice choice, GameWorld world)
    {
        string rules = world.Ground is null ? Tx("ground.banner.off", "FLOOR: base rules") : Tx("ground.banner.on", "FLOOR: prototype");
        string preset = choice.Preset ?? Tx("ground.banner.default", "default");
        string prefer = choice.Prefer is { } p ? Tx($"ground.position.{p}", p) : Tx("ground.banner.any", "any");
        string text = world.Ground is null
            ? $"{rules}   [G]"
            : $"{rules}   [G]   {Tx("ground.banner.preset", "preset")}: {preset} [N]   {Tx("ground.banner.position", "position")}: {prefer} [B]";
        // ACTION-03/E1: the configuration a pair takes, when pairs are on.
        if (world.Ground is { Settings.Duo.Enabled: true })
        {
            string duo = choice.PreferDuo is { } d ? Tx($"ground.duo.{d}", d) : Tx("ground.banner.any", "any");
            text += $"   {Tx("ground.banner.duo", "pair")}: {duo} [V]";
        }

        // ACTION-03/E2: the reversal mode in force, when the settings know reversals.
        if (world.Ground is { } floor && (floor.Settings.Counters.Reversal.ModeByLevel.Count > 0 || floor.Settings.Counters.Reversal.Mode != ReversalSettings.Off || choice.Reversal is not null))
            text += $"   {Tx("ground.banner.reversal", "reversal")}: {Tx($"ground.reversal.{floor.ReversalMode}", floor.ReversalMode)} [T]";
        if (Impacts && world.Ground is not null)
        {
            string fx = choice.Fx ?? GroundChoice.FxModes[0];
            text += $"   {Tx("ground.banner.fx", "impacts")}: {Tx($"ground.fx.{fx}", fx)} [Y]";
        }
        _ui.Text(batch, text, new Vector2(screen.Width * 0.5f, DiagnosticBanners.GroundTop(S)), DiagnosticBanners.TextSize, C.Text * 0.8f, Align.Center, 1f);
    }

    public void Draw(SpriteBatch batch, GameWorld world, Camera2D camera, Rectangle screen, Func<Actor, bool> isVisible)
    {
        if (world.Ground is not { } ground) return;
        Actor player = world.Player;
        foreach (Actor actor in world.Actors)
        {
            if (actor == player || !actor.IsAlive || actor.Ground is not { } state || !isVisible(actor)) continue;
            Vector2 at = camera.WorldToScreen(WorldRenderer.ToXna(actor.Position)) - new Vector2(0f, (actor.Radius + 14f) * camera.Zoom);
            // ACTION-03/E1: the counter-attack an attacker undergoes, named over its head while it lasts (at most 3 s shown).
            if (state.Counter is { } counter && counter != CounterSettings.PushName && world.Time - state.CounterAt < MathF.Min(state.CounterSeconds, 3f))
                _ui.Text(batch, Tx($"ground.counter.{counter}", counter).ToUpperInvariant(), at - new Vector2(0f, 12f * S), 13f, C.Accent, Align.Center, 1f);
            Struggle? struggle = ground.StruggleOf(actor);
            if (struggle is not null && struggle.Attacker != player && struggle.Defender != player)
            {
                if (struggle.Defender == actor) Gauge(batch, at, 60f * S, 6f * S, struggle, world.Time, playerAttacks: null);
            }
            else if (actor.State is ActorState.KnockedDown or ActorState.BeingExecuted && !actor.IsWounded)
            {
                if (!state.Conscious) KnockedOut(batch, at, state, world.Time, small: true);
                else if (actor.State == ActorState.KnockedDown && state.ByEffort) Pips(batch, at, state, 5f * S);
            }
        }

        if (world.Outcome != WorldOutcome.Playing || !player.IsAlive) return;
        Vector2 center = new(screen.Width * 0.5f, screen.Height - 150f * S);
        Struggle? own = ground.StruggleOf(player);
        GroundState? self = player.Ground;
        if (own is not null)
        {
            bool attacks = own.IsAttacker(player);
            string position = Tx($"ground.position.{own.Position}", own.Position).ToUpperInvariant();
            // ACTION-03/E1: against a pair, its configuration instead of the leader's position.
            if (own.Configuration is { } configuration) position = $"{Tx("ground.duo.title", "TWO")} — {Tx($"ground.duo.{configuration}", configuration).ToUpperInvariant()}";
            string keys = attacks ? $"[{_hud.KeyLabel(GameAction.Attack)}] / [{StruggleKey()}]" : $"[{StruggleKey()}]";
            string verb = attacks ? Tx("ground.struggle.attack", "FINISH") : Tx("ground.struggle.defend", "PUSH BACK");
            _ui.Text(batch, $"{position} — {keys} {verb}", center - new Vector2(0f, 34f * S), 20f, C.Accent, Align.Center);
            Gauge(batch, center, 320f * S, 16f * S, own, world.Time, attacks);
            float y = center.Y + 26f * S;
            if (attacks && ground.Settings.Struggle.LetGo == LetGoInput.Throw)
                _ui.Text(batch, $"[{_hud.KeyLabel(GameAction.PickupThrow)}] {Tx("ground.struggle.letGo", "let go")}", new Vector2(center.X, y + 16f * S), 14f, C.Text * 0.7f, Align.Center, 1f);
            Rhythm(batch, new Vector2(center.X, y), self);
            // ACTION-03/E2, explicit reversal: whether the player asks for it, and the key that toggles it.
            if (!attacks && ground.ReversalMode == ReversalSettings.Explicit && self is not null)
            {
                string answer = self.ReversalIntent ? Tx("ground.reversal.yes", "YES") : Tx("ground.reversal.no", "no");
                _ui.Text(batch, $"[{_hud.KeyLabel(GameAction.PickupThrow)}] {Tx("ground.reversal.ask", "roll over")}: {answer}",
                    new Vector2(center.X, y + 16f * S), 14f, self.ReversalIntent ? C.Accent : C.Text * 0.7f, Align.Center, 1f);
            }
        }
        else if (self is not null && player.State == ActorState.BeingExecuted && !player.IsWounded)
        {
            if (!self.Conscious) KnockedOut(batch, center, self, world.Time, small: false);
            else _ui.Text(batch, $"[{StruggleKey()}] {Tx("ground.struggle.defend", "PUSH BACK")}", center, 20f, C.Text * 0.6f, Align.Center);
        }
        else if (self is { ByEffort: true } && player.State == ActorState.KnockedDown)
        {
            if (!self.Conscious)
            {
                KnockedOut(batch, center, self, world.Time, small: false);
            }
            else
            {
                bool ready = ground.CanPress(player);
                _ui.Text(batch, $"[{StruggleKey()}] {Tx("ground.getUp", "GET UP")}", center - new Vector2(0f, 30f * S), 20f, ready ? C.Accent : C.Text * 0.5f, Align.Center);
                Pips(batch, center, self, 12f * S);
                Rhythm(batch, new Vector2(center.X, center.Y + 22f * S), self);
            }
        }
    }

    private string StruggleKey() => _hud.KeyLabel(GameAction.Struggle);

    /// <summary>Counted presses over the last second and presses lost: the rhythm the player really gets.</summary>
    private void Rhythm(SpriteBatch batch, Vector2 at, GroundState? state)
    {
        if (state is null) return;
        string text = $"{_presses.Count}/s   {Tx("ground.lost", "lost")} {_lost}   {Tx("ground.endurance", "endurance")} {state.Endurance * 100f:0}%";
        _ui.Text(batch, text, at, 13f, C.Text * 0.65f, Align.Center, 1f);
    }

    private void KnockedOut(SpriteBatch batch, Vector2 at, GroundState state, float time, bool small)
    {
        Texture2D pixel = _ui.Assets.Pixel;
        // Three dots turning above the head, and the time left as a bar that empties.
        float radius = (small ? 7f : 16f) * S, dot = (small ? 2.5f : 4f) * S;
        Vector2 hub = small ? at : at - new Vector2(0f, 52f * S);
        for (int i = 0; i < 3; i++)
        {
            float angle = time * 4f + i * MathF.Tau / 3f;
            Vector2 p = hub + new Vector2(MathF.Cos(angle) * radius, MathF.Sin(angle) * radius * 0.45f);
            Primitives.FillRect(batch, pixel, p - new Vector2(dot * 0.5f), new Vector2(dot), C.Secondary);
        }

        float width = (small ? 34f : 200f) * S, height = (small ? 3f : 8f) * S;
        float left = state.KnockedOutTotal > 0f ? Math.Clamp(state.KnockedOutLeft / state.KnockedOutTotal, 0f, 1f) : 0f;
        Vector2 bar = (small ? at + new Vector2(0f, 8f * S) : at) - new Vector2(width * 0.5f, 0f);
        Primitives.FillRect(batch, pixel, bar, new Vector2(width, height), C.Shadow * 0.7f);
        Primitives.FillRect(batch, pixel, bar, new Vector2(width * left, height), C.Secondary);
        if (!small) _ui.Text(batch, Tx("ground.knockedOut", "KNOCKED OUT"), at - new Vector2(0f, 34f * S), 20f, C.Secondary, Align.Center);
    }

    /// <summary>One square per press needed to get up, filled as the effort is made.</summary>
    private void Pips(SpriteBatch batch, Vector2 at, GroundState state, float size)
    {
        Texture2D pixel = _ui.Assets.Pixel;
        int needed = Math.Clamp((int)MathF.Ceiling(state.EffortNeeded - 0.001f), 1, 20);
        float gap = size * 0.4f, width = needed * size + (needed - 1) * gap;
        Vector2 start = at - new Vector2(width * 0.5f, 0f);
        for (int i = 0; i < needed; i++)
        {
            Vector2 p = start + new Vector2(i * (size + gap), 0f);
            float fill = Math.Clamp(state.Effort - i, 0f, 1f);
            Primitives.FillRect(batch, pixel, p, new Vector2(size), C.Shadow * 0.7f);
            if (fill > 0f) Primitives.FillRect(batch, pixel, p, new Vector2(size * fill, size), C.Accent);
            Primitives.Rect(batch, pixel, p, new Vector2(size), C.Text * 0.7f);
        }
    }

    /// <summary>
    /// The gauge of a struggle. Left end: the defender is free; right end: the final blow. The player's side is in
    /// the accent colour (null: a struggle between two others). Each end flashes when its side has just pressed.
    /// </summary>
    private void Gauge(SpriteBatch batch, Vector2 center, float width, float height, Struggle struggle, float time, bool? playerAttacks)
    {
        Texture2D pixel = _ui.Assets.Pixel;
        Color attacker = playerAttacks == true ? C.Accent : C.Danger;
        Color defender = playerAttacks == false ? C.Accent : playerAttacks == true ? C.Danger : C.Secondary;
        Vector2 origin = center - new Vector2(width * 0.5f, height * 0.5f);
        float mark = Math.Clamp(struggle.Gauge, 0f, 1f) * width;
        Primitives.FillRect(batch, pixel, origin - new Vector2(2f), new Vector2(width + 4f, height + 4f), C.Shadow * 0.8f);
        // What each side still has to cross: the defender pushes the mark to the left, the attacker to the right.
        Primitives.FillRect(batch, pixel, origin, new Vector2(mark, height), defender * 0.55f);
        Primitives.FillRect(batch, pixel, origin + new Vector2(mark, 0f), new Vector2(width - mark, height), attacker * 0.55f);

        float pulseA = Pulse(time - struggle.LastAttackerPress), pulseD = Pulse(time - struggle.LastDefenderPress);
        float end = MathF.Max(4f, height * 0.5f);
        Primitives.FillRect(batch, pixel, origin + new Vector2(width, -2f), new Vector2(end, height + 4f), Color.Lerp(attacker * 0.5f, Color.White, pulseA));
        Primitives.FillRect(batch, pixel, origin - new Vector2(end, 2f), new Vector2(end, height + 4f), Color.Lerp(defender * 0.5f, Color.White, pulseD));
        // Where the struggle began, then the mark itself.
        Primitives.FillRect(batch, pixel, origin + new Vector2(struggle.StartGauge * width - 0.5f, -3f), new Vector2(1f, height + 6f), C.Text * 0.5f);
        Primitives.FillRect(batch, pixel, origin + new Vector2(mark - 2f, -4f), new Vector2(4f, height + 8f), Color.White);
        if (playerAttacks is null) return;
        _ui.Text(batch, Tx("ground.gauge.free", "FREE"), origin + new Vector2(-end - 6f, -2f), 13f, defender, Align.Right, 1f);
        _ui.Text(batch, Tx("ground.gauge.finish", "FINISHED"), origin + new Vector2(width + end + 6f, -2f), 13f, attacker, Align.Left, 1f);
    }

    private static float Pulse(float since) => since is >= 0f and < 0.12f ? 1f - since / 0.12f : 0f;
}
