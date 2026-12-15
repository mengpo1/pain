using System.Numerics;
using TopDown.Core.Definitions;

namespace TopDown.Core.World;

/// <summary>
/// Something that happened during a simulation step. The presentation layer reads these
/// to play sounds, spawn particles and shake the camera; the simulation never depends on them.
/// </summary>
public abstract record GameEvent;

public enum HitMethod
{
    Melee,
    Firearm,
    Thrown,
    Door,
    Execution,
}

public enum SurfaceKind
{
    Wall,
    Door,
    Prop,
    Actor,
}

public sealed record ShotFired(Actor Shooter, WeaponDefinition Weapon, Vector2 Muzzle, float Angle) : GameEvent;

/// <summary>Visual trace of an instant (hitscan) bullet.</summary>
public sealed record BulletTrace(Vector2 From, Vector2 To) : GameEvent;

public sealed record BulletImpact(Vector2 Position, Vector2 Normal, SurfaceKind Surface) : GameEvent;

public sealed record MeleeSwing(Actor Attacker, WeaponDefinition Weapon) : GameEvent;

public sealed record WeaponEmpty(Actor Owner, WeaponDefinition Weapon) : GameEvent;

public sealed record ActorHit(Actor Target, Actor? Source, Vector2 Direction, HitMethod Method, string DamageType, float Damage, WeaponDefinition? Weapon) : GameEvent;

public sealed record ActorKnockedDown(Actor Target, Actor? Source, HitMethod Method) : GameEvent;

/// <summary>A hit that would have killed left the target wounded, crawling on the floor.</summary>
public sealed record ActorWounded(Actor Target, Actor? Source, Vector2 Direction, HitMethod Method) : GameEvent;

/// <param name="Severed">Indices (in the victim's sprite parts) of the body parts the blow cut off.</param>
public sealed record ActorKilled(Actor Victim, Actor? Killer, Vector2 Direction, HitMethod Method, string DamageType,
    WeaponDefinition? Weapon = null, IReadOnlyList<int>? Severed = null) : GameEvent;

/// <summary>
/// Points the player earned (score enabled only), where the victim fell: for a kill, or for knocking an enemy
/// down (<paramref name="Knockdown"/>).
/// </summary>
public sealed record PointsScored(Vector2 Position, int Points, int Combo, HitMethod Method, bool Knockdown = false) : GameEvent;

/// <summary>
/// A combo of <paramref name="Count"/> kills has run out (score enabled only); <paramref name="Points"/> is what
/// its kills earned, already in the total.
/// </summary>
public sealed record ComboEnded(int Count, int Points) : GameEvent;

public sealed record WeaponPickedUp(Actor Actor, WeaponDefinition Weapon) : GameEvent;

public sealed record WeaponThrown(Actor Actor, WeaponDefinition Weapon) : GameEvent;

public sealed record ThrownWeaponBounced(Vector2 Position, WeaponDefinition Weapon) : GameEvent;

public sealed record DoorHit(Door Door, float Strength) : GameEvent;

public sealed record DoorPushed(Door Door) : GameEvent;

public sealed record TileBroken(int X, int Y, TileDefinition Tile, Vector2 Position) : GameEvent;

public sealed record NoiseMade(Vector2 Position, float Radius) : GameEvent;

public sealed record EnemyAlerted(Actor Enemy) : GameEvent;

/// <summary>
/// An enemy starts to aim at its target (engagement rules of <see cref="Fairness.FairnessRuntime"/>): its
/// first shot comes after <paramref name="Duration"/> seconds of unbroken aim.
/// </summary>
public sealed record AimStarted(Actor Enemy, Actor Target, float Duration) : GameEvent;

/// <summary>The aim of an enemy stops following its target: the shot is about to leave.</summary>
public sealed record AimSteadied(Actor Enemy, Actor Target) : GameEvent;

public sealed record ExecutionStarted(Actor Executioner, Actor Victim, ExecutionAnimation Animation) : GameEvent;

/// <summary>One blow (or the shot) of an execution. <paramref name="Final"/> is the killing blow.</summary>
public sealed record ExecutionStrike(Actor Executioner, Actor Victim, WeaponDefinition Weapon, int Index, bool Final, bool Shot, ExecutionAnimation Animation) : GameEvent;

public sealed record ItemCollected(Actor Actor, ItemPickup Item) : GameEvent;

public sealed record Activated(Interactable Interactable) : GameEvent;

public sealed record ObjectiveCompleted(int Index, ObjectiveDefinition Objective) : GameEvent;

public sealed record LevelCompleted : GameEvent;

public sealed record PlayerDied(Actor Player) : GameEvent;

/// <summary>A level script asks to show a message.</summary>
public sealed record MessageRequested(string TextKey, float Duration) : GameEvent;

/// <summary>A level script asks to play a sound.</summary>
public sealed record SoundRequested(string SoundId, Vector2? Position) : GameEvent;

/// <summary>The player received something (ammunition, medkits, a mission item; weapons lie on the floor).</summary>
public sealed record LootReceived(IReadOnlyList<LootEntry> Loot, Vector2 Position) : GameEvent;

/// <summary>A message from the observer, shown in the radio panel.</summary>
public sealed record TransmissionRequested(string TextKey, float Duration, string? Sound) : GameEvent;

/// <summary>A character appeared during the level (trigger).</summary>
public sealed record ActorSpawned(Actor Actor) : GameEvent;

public sealed record ReloadStarted(Actor Actor, WeaponDefinition Weapon) : GameEvent;

public sealed record ReloadFinished(Actor Actor, WeaponDefinition Weapon, int Rounds) : GameEvent;

public sealed record Healed(Actor Actor, float Amount) : GameEvent;

/// <summary>A creature crouches before leaping at its target (the warning).</summary>
public sealed record LeapStarted(Actor Actor, Actor Target) : GameEvent;

public sealed record LeapLaunched(Actor Actor, Vector2 Direction) : GameEvent;

public sealed record LeapLanded(Actor Actor, bool HitSomeone) : GameEvent;

// --- ACTION-03 experimental floor rules (only emitted when a pack brings ground.json) ---

/// <summary>A character fell under the floor rules: by which cause, knocked out or conscious.</summary>
public sealed record ActorFloored(Actor Actor, string Cause, bool KnockedOut, float Seconds) : GameEvent;

/// <summary>A knocked-out character regained consciousness (still on the floor).</summary>
public sealed record ActorCameTo(Actor Actor) : GameEvent;

/// <summary>A press towards getting up. Not counted: knocked out, or faster than the cadence limit.</summary>
public sealed record GetUpPress(Actor Actor, float Effort, float Needed, bool Counted) : GameEvent;

/// <summary>The effort to get up is complete: the character starts rising.</summary>
public sealed record ActorRose(Actor Actor) : GameEvent;

public sealed record StruggleStarted(Actor Attacker, Actor Defender, string Position, float Gauge) : GameEvent;

/// <summary>Presses weighed in one step of a struggle and the gauge after them.</summary>
public sealed record StruggleExchange(Actor Attacker, Actor Defender, bool AttackerPressed, bool DefenderPressed, float Gauge) : GameEvent;

public sealed record StruggleEnded(Actor Attacker, Actor Defender, Ground.StruggleOutcome Outcome, float Gauge) : GameEvent;

// --- ACTION-03/E1 (only emitted when the pack's ground.json turns pairs and counter-attacks on) ---

/// <summary>A second attacker joined an execution: the pair, its configuration.</summary>
public sealed record DuoFormed(Actor Leader, Actor Assistant, Actor Victim, string Configuration) : GameEvent;

/// <summary>A pair came apart: <paramref name="Left"/> left it (hit, killed, moved, or the execution ended).</summary>
public sealed record DuoBroken(Actor Remaining, Actor Left, Actor Victim) : GameEvent;

/// <summary>A defender that won its struggle counter-attacked one attacker: "kneel", "projection", "leg", "second" or "push".</summary>
public sealed record CounterAttack(Actor Defender, Actor Target, string Kind) : GameEvent;

/// <summary>ACTION-03/E2: the effect of a counter-attack is over (the one on its knees gets back up).</summary>
public sealed record CounterRecovered(Actor Actor, string Kind) : GameEvent;

/// <summary>
/// ACTION-03/E2: the defender of a duel rolled its attacker over and took its place astride; <paramref name="Chain"/>
/// counts the successive reversals between the two (1 for the first).
/// </summary>
public sealed record Reversed(Actor NewAttacker, Actor NewDefender, int Chain) : GameEvent;

/// <summary>ACTION-03/E2: a reversal was wanted but could not be done; the E1 counter applied. Reason: see GroundSystem.</summary>
public sealed record ReversalDeclined(Actor Defender, Actor Attacker, string Reason) : GameEvent;
