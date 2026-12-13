using System.Numerics;
using TopDown.Core.Definitions;
using TopDown.Core.Ground;
using TopDown.Core.World;
using static TopDown.Tests.TestContent;

namespace TopDown.Tests;

/// <summary>
/// Helpers of the ACTION-03 tests (experimental floor rules, docs/review/action-03): hand-made settings
/// with a silent, regular AI so each test scripts every press, and loops that press at a given rate.
/// </summary>
internal static class Action03Support
{
    /// <summary>
    /// Trial values close to the prototype pack's, except that the AI never presses by itself (rate 0,
    /// no irregularity, never lets go): tests press for it with <see cref="GroundSystem.Press"/>.
    /// </summary>
    public static GroundSettings Settings(Action<GroundSettings>? configure = null)
    {
        var settings = new GroundSettings
        {
            Presses = { MaxPerSecond = 10f, Early = EarlyPress.Lost, SwallowAfter = 0.2f },
            Causes =
            {
                ["door"] = new DownCauseSettings { KnockedOut = true },
                ["melee:blunt"] = new DownCauseSettings { KnockedOut = true },
                ["melee:unarmed"] = new DownCauseSettings { KnockedOut = true, Seconds = 1.2f, MinForceRatio = 1.5f },
                ["thrown"] = new DownCauseSettings(),
                ["release"] = new DownCauseSettings(),
                ["default"] = new DownCauseSettings(),
            },
            GetUp = { Presses = 5f, Delay = 0f },
            Positions =
            {
                [GroundSettings.Lateral] = new PositionSettings { Start = 0.5f, Attacker = 1.2f, Defender = 1.3f, PushSpeed = 260f, Stagger = 0.6f },
                [GroundSettings.LateralHold] = new PositionSettings { Start = 0.55f, Attacker = 1f, Defender = 1f, PushSpeed = 220f, Stagger = 0.7f },
                [GroundSettings.Mounted] = new PositionSettings { Start = 0.6f, Attacker = 1f, Defender = 0.7f, PushSpeed = 200f, Stagger = 0.9f },
            },
            AnimationPositions = { ["bite"] = GroundSettings.LateralHold },
            WeaponForce = { ["default"] = 1f, ["bat"] = 2.5f },
            Actors = { ["default"] = new ActorGroundSettings { PressRate = 0f, Reaction = 0f } },
            Fatigue = { PerPress = 0f },
            Ai = { Jitter = 0f, LetGoBelowEndurance = 0f },
        };
        configure?.Invoke(settings);
        return settings;
    }

    /// <summary>The test definitions with the floor rules, plus a blunt weapon that knocks down without killing.</summary>
    public static DefinitionSet Definitions(Action<GroundSettings>? configure = null, Action<GameRules>? rules = null, bool ground = true)
    {
        DefinitionSet definitions = TestContent.Definitions(rules);
        var weapons = (Dictionary<string, WeaponDefinition>)definitions.Weapons;
        weapons["baton"] = new WeaponDefinition
        {
            Id = "baton", Kind = WeaponKind.Melee, SpriteId = "weapon.bat", Damage = 0, DamageType = "blunt",
            Range = 24, ArcDegrees = 120, AttackDuration = 0.25f, HitDelay = 0.07f, FireRate = 2.5f,
            Knockdown = true, KnockdownDuration = 2.5f, Knockback = 160f,
            Execution = new ExecutionDefinition { Strikes = 2, WindUp = 0.1f, StrikeInterval = 0.15f, Recovery = 0.1f },
        };
        if (ground) definitions.Ground = Settings(configure);
        return definitions;
    }

    /// <summary>A room with the player at tile (3, 3) and the given characters.</summary>
    public static GameWorld Arena(DefinitionSet definitions, string? playerWeapon = null, params LevelActor[] actors) =>
        World(new LevelDefinitionBuilder(Room(16, 7), new Vector2(3, 3), playerWeapon: playerWeapon).With(actors).Build(), definitions);

    /// <summary>
    /// Steps the world for <paramref name="seconds"/> (or until <paramref name="until"/>). The player presses
    /// the struggle key <paramref name="playerRate"/> times per second, evenly spaced, first press on the first step;
    /// <paramref name="other"/> presses at <paramref name="otherRate"/> the same way. Returns the time spent.
    /// </summary>
    public static float Mash(GameWorld world, float seconds, float playerRate = 0f, Actor? other = null, float otherRate = 0f,
        Func<bool>? until = null, PlayerCommands commands = default)
    {
        int steps = (int)MathF.Round(seconds / Dt);
        float player = 1f, ai = 1f;
        for (int i = 0; i < steps; i++)
        {
            if (until?.Invoke() == true) return i * Dt;
            commands.StrugglePressed = false;
            if (playerRate > 0f && player >= 1f - 1e-4f)
            {
                commands.StrugglePressed = true;
                player -= 1f;
            }

            if (other is not null && otherRate > 0f && ai >= 1f - 1e-4f)
            {
                world.Ground!.Press(other);
                ai -= 1f;
            }

            world.Step(Dt, commands);
            commands.InteractPressed = commands.AttackPressed = commands.PickupOrThrowPressed = false;
            player += playerRate * Dt;
            ai += otherRate * Dt;
        }

        return steps * Dt;
    }

    /// <summary>One step with one press of the struggle key.</summary>
    public static void PressOnce(GameWorld world, PlayerCommands commands = default)
    {
        commands.StrugglePressed = true;
        world.Step(Dt, commands);
    }

    public static void Steps(GameWorld world, int count, PlayerCommands commands = default)
    {
        for (int i = 0; i < count; i++)
        {
            world.Step(Dt, commands);
            commands.InteractPressed = commands.AttackPressed = commands.PickupOrThrowPressed = commands.StrugglePressed = false;
        }
    }

    /// <summary>Floors a character as a hit of the given kind would (through the real hit code).</summary>
    public static void Floor(GameWorld world, Actor target, HitMethod method, string damageType, float duration = 2f, Actor? source = null) =>
        world.Combat.ApplyHit(target, new Hit(0f, damageType, true, duration, Vector2.UnitX, 0f, source, method));

    /// <summary>The player starts executing the nearest floored character (interact press), nothing else.</summary>
    public static void Engage(GameWorld world) =>
        world.Step(Dt, new PlayerCommands { InteractPressed = true, AimTarget = world.Player.Position + Vector2.UnitX * 50f });

    public static IEnumerable<T> Events<T>(GameWorld world) where T : GameEvent => world.Events.OfType<T>();
}
