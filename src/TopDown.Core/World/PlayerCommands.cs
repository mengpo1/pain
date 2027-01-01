using System.Numerics;

namespace TopDown.Core.World;

/// <summary>
/// What the player wants to do during one simulation step, independent of any input device.
/// "Pressed" flags are true only for the step that consumes them.
/// </summary>
public struct PlayerCommands
{
    /// <summary>Movement direction; longer than 1 is clamped (diagonals are normalised).</summary>
    public Vector2 Move;

    /// <summary>World position the character looks at.</summary>
    public Vector2 AimTarget;

    public bool AttackPressed;
    public bool AttackHeld;
    public bool PickupOrThrowPressed;
    public bool InteractPressed;

    /// <summary>Held: run (when the character has stamina).</summary>
    public bool Run;
    public bool ReloadPressed;
    public bool HealPressed;

    /// <summary>
    /// One press of effort: to get up, to push an attacker back or to force a finishing blow. Only
    /// read when the experimental ACTION-03 floor rules are loaded.
    /// </summary>
    public bool StrugglePressed;

    /// <summary>Held: guard with bare hands. Only read when the punch settings of a pack enable the guard.</summary>
    public bool GuardHeld;

    /// <summary>The guard key went down: may open a parry window. <see cref="GuardHeld"/> is still needed.</summary>
    public bool ParryPressed;
}
