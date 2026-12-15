using TopDown.Core.Definitions;
using TopDown.Core.Ground;
using TopDown.Core.World;
using static TopDown.Tests.TestContent;

namespace TopDown.Tests;

/// <summary>
/// Helpers of the ACTION-03/E2 tests (docs/review/action-03-e2): the E2 trial values on top of the E1 test values
/// (silent AI, every press scripted), and duels astride for the reversal.
/// </summary>
internal static class Action03E2Support
{
    public static readonly string[] Sounds = ["impact.1", "impact.2", "impact.3"];

    /// <summary>The E2 values of the pack: no double hold, recovery phase, low-blow cue; reversal in <paramref name="reversal"/> mode.</summary>
    public static Action<GroundSettings> E2(string reversal = ReversalSettings.Contextual, Action<GroundSettings>? more = null) => s =>
    {
        s.Duo.Allowed = [DuoSettings.LateralPair, DuoSettings.HoldAndStrike];
        s.Duo.Configurations["lateral"] = [DuoSettings.LateralPair, DuoSettings.HoldAndStrike];
        s.Duo.Configurations["mounted"] = [DuoSettings.HoldAndStrike];
        s.Duo.Configurations["default"] = [DuoSettings.HoldAndStrike, DuoSettings.LateralPair];
        s.Counters.Kneel.RecoverSeconds = 0.6f;
        s.Counters.Reversal.Mode = reversal;
        s.Feedback["counter.kneel"] = new FeedbackCueSettings
        {
            Impact = [.. Sounds], Voice = ["voice.1", "voice.2", "voice.3"], Recover = ["recover.1", "recover.2"], MinInterval = 0.6f,
        };
        s.Animations[GroundSystem.RecoverKey] = ["pain.recover"];
        more?.Invoke(s);
    };

    /// <summary>
    /// A duel astride (head bash): the first attacker sits on the victim, nobody joins, the other attacker stays far. The victim is the player, or a
    /// rival AI when <paramref name="playerDefends"/> is false.
    /// </summary>
    public static Action03E1Support.Pair Astride(bool playerDefends = true, string reversal = ReversalSettings.Contextual,
        Action<GroundSettings>? more = null, string attackers = "dummy", string? firstWeapon = "none", bool third = false,
        System.Numerics.Vector2? at = null, string[]? map = null, System.Numerics.Vector2? firstAt = null, System.Numerics.Vector2? secondAt = null) =>
        new(playerDefends, configure: E2(reversal, more), first: ExecutionAnimation.HeadBash, join: false, attackers: attackers,
            firstWeapon: firstWeapon, third: third, at: at, map: map, firstAt: firstAt,
            // The other attacker of the helper stays far away (a duel): out of the third-party range.
            secondAt: secondAt ?? new System.Numerics.Vector2(1.5f, 7f));

    /// <summary>The struggle the player or the AI is in, after <paramref name="seconds"/> of everybody pressing at its rate.</summary>
    public static string Trace(GameWorld world) => string.Join("\n", world.Events.Select(e => e switch
    {
        StruggleEnded ended => $"ended {ended.Attacker.Id}>{ended.Defender.Id} {ended.Outcome}",
        CounterAttack counter => $"counter {counter.Defender.Id}>{counter.Target.Id} {counter.Kind}",
        Reversed reversed => $"reversed {reversed.NewAttacker.Id}>{reversed.NewDefender.Id} #{reversed.Chain}",
        ReversalDeclined declined => $"declined {declined.Defender.Id}>{declined.Attacker.Id} {declined.Reason}",
        StruggleStarted started => $"started {started.Attacker.Id}>{started.Defender.Id} {started.Position} {started.Gauge:0.###}",
        ActorKilled killed => $"killed {killed.Victim.Id}",
        NoiseMade noise => $"noise {noise.Position.X:0.#},{noise.Position.Y:0.#} {noise.Radius:0.#}",
        CounterRecovered recovered => $"recovered {recovered.Actor.Id} {recovered.Kind}",
        _ => null,
    }).Where(line => line is not null));
}
