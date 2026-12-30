namespace TopDown.Core.World;

/// <summary>
/// ACTION-04/E3b (specification R3, § 3.11 and 3.12): what a character is worth in an exchange of punches, the player
/// included. Nothing else lives here: the damage stays with the weapon, the strength in a struggle and the knock-out
/// condition with the floor rules (<see cref="Ground.ActorGroundValues"/>). Read through <see cref="Actor.Strike"/> only.
/// </summary>
/// <param name="Impact">What one punch takes from the balance of its target.</param>
/// <param name="Balance">What it takes to floor this character. Up to 1: any punch does.</param>
/// <param name="Stagger">Multiplies the stagger its punches cause (<see cref="Definitions.PunchSettings.Stagger"/>).</param>
public readonly record struct StrikeValues(float Impact, float Balance, float Stagger)
{
    /// <summary>The damage type of a punch: the only blows the balance resists.</summary>
    public const string PunchType = "unarmed";

    public static StrikeValues Standard { get; } = new(1f, 1f, 1f);
}
