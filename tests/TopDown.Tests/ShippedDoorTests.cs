using System.Numerics;
using TopDown.Content;
using TopDown.Core.Definitions;
using TopDown.Core.World;

namespace TopDown.Tests;

/// <summary>
/// The action pack's wooden door in real levels (thin walls, shipped tuning): kicked open at a run, it
/// swings out of the way at once and stays open, knocks down whoever it hits, and only them.
/// </summary>
public class ShippedDoorTests
{
    private const float Dt = 1f / 120f;

    private static string RepositoryRoot
    {
        get
        {
            string? directory = AppContext.BaseDirectory;
            while (directory is not null && !File.Exists(Path.Combine(directory, "TopDown.slnx")))
                directory = Path.GetDirectoryName(directory);
            return directory ?? throw new InvalidOperationException("Repository root not found.");
        }
    }

    /// <summary>A fresh copy each time: tests may change the definitions.</summary>
    private static ContentDatabase Load(bool scenes = false) => ContentLoader.Load(new ContentLoadOptions
    {
        ContentRoot = Path.Combine(RepositoryRoot, "Content"),
        ModsRoot = scenes ? Path.Combine(RepositoryRoot, "tools", "CalibrationScenes") : Path.Combine(RepositoryRoot, "Mods"),
        EnabledMods = scenes ? ["calibration"] : [],
    });

    /// <summary>
    /// A shipped level with the player at <paramref name="start"/> (tiles) and every enemy asleep in a far
    /// corner (one is kept so that the level is not won at once), unless <paramref name="enemies"/> says otherwise.
    /// </summary>
    private static GameWorld Level(ContentDatabase content, string id, Vector2 start, params LevelActor[] enemies)
    {
        LevelDefinition level = content.Levels[id];
        level.Player.Position = start;
        level.Actors.Clear();
        level.Actors.Add(new LevelActor { Id = "far", Definition = "thug", Position = new Vector2(1, 1), Behavior = AiBehavior.Dormant, WeaponId = LevelBuilder.NoWeapon });
        level.Actors.AddRange(enemies);
        return GameWorld.Create(level, content.Definitions, seed: 1);
    }

    private static LevelActor Sleeper(float x, float y) =>
        new() { Id = "sleeper", Definition = "thug", Position = new Vector2(x, y), Behavior = AiBehavior.Dormant, WeaponId = LevelBuilder.NoWeapon };

    private static Door DoorNear(GameWorld world, Vector2 tile) =>
        world.Doors.OrderBy(d => Vector2.Distance(d.Hinge, (tile + new Vector2(0.5f)) * 32f)).First();

    // ------------------------------------------------------------------ the way stays open

    [Theory]
    [InlineData(5f, 1f)]   // from the west room
    [InlineData(15f, -1f)] // from the east room
    public void A_door_kicked_open_at_a_run_stays_out_of_the_way(float startX, float direction)
    {
        // first_night: the door at (10, 12), in a thin vertical wall.
        GameWorld world = Level(Load(), "first_night", new Vector2(startX, 12));
        Door door = DoorNear(world, new Vector2(10, 12));
        Actor player = world.Player;
        var run = new PlayerCommands { Move = new Vector2(direction, 0f), AimTarget = player.Position + new Vector2(direction * 400f, 0f) };

        float? open = null, crossed = null, smallestAfterOpen = null;
        for (int i = 0; i < 360; i++)
        {
            world.Step(Dt, run);
            float swung = MathF.Abs(door.Angle) * 180f / MathF.PI;
            if (open is null && swung >= 85f) open = world.Time;
            if (open is not null) smallestAfterOpen = MathF.Min(smallestAfterOpen ?? swung, swung);
            if (crossed is null && (player.Position.X - door.Hinge.X) * direction > player.Radius) crossed = world.Time;
            Assert.NotEqual(ActorState.KnockedDown, player.State); // the pusher is never hit by its own door
        }

        // Open within three video frames, then never swinging back into the way.
        Assert.NotNull(open);
        Assert.True(smallestAfterOpen >= 85f, $"the door swung back to {smallestAfterOpen:0}°");
        // Through the doorway at almost full speed: at most one simulation step lost to the push.
        float distance = MathF.Abs(door.Hinge.X - (startX + 0.5f) * 32f) + player.Radius;
        Assert.InRange(crossed!.Value, 0f, distance / player.Definition.Speed + 0.05f);
    }

    [Fact]
    public void A_locked_door_stays_shut()
    {
        ContentDatabase content = Load();
        LevelDefinition level = content.Levels["first_night"];
        level.DoorSymbols["D"].Locked = true;
        GameWorld world = Level(content, "first_night", new Vector2(5, 12));
        Door door = DoorNear(world, new Vector2(10, 12));

        for (int i = 0; i < 240; i++) world.Step(Dt, new PlayerCommands { Move = Vector2.UnitX, AimTarget = world.Player.Position + new Vector2(400f, 0f) });

        Assert.Equal(0f, door.Angle);
        Assert.True(world.Player.Position.X < door.Hinge.X, "the player went through a locked door");
    }

    [Fact]
    public void A_self_closing_door_still_closes_behind_the_player()
    {
        // Doors meant to close keep doing so: the spring pulls them back whatever their bounce.
        ContentDatabase content = Load();
        content.Definitions.Doors["door_wood"].CloseSpring = 30f;
        GameWorld world = Level(content, "first_night", new Vector2(5, 12));
        Door door = DoorNear(world, new Vector2(10, 12));

        for (int i = 0; i < 120; i++) world.Step(Dt, new PlayerCommands { Move = Vector2.UnitX, AimTarget = world.Player.Position + new Vector2(400f, 0f) });
        for (int i = 0; i < 360; i++) world.Step(Dt, default);

        Assert.True(world.Player.Position.X > door.Hinge.X);
        Assert.InRange(MathF.Abs(door.Angle) * 180f / MathF.PI, 0f, 10f);
    }

    // ------------------------------------------------------------------ the door as a weapon

    [Fact]
    public void A_kicked_door_knocks_down_the_enemy_standing_behind_it()
    {
        // cal_door: a thug right behind the door at (14, 4).
        GameWorld world = Level(Load(scenes: true), "cal_door", new Vector2(2, 4), Sleeper(15, 4));
        Actor sleeper = world.FindActor("sleeper")!;
        bool hitByTheDoor = false;

        for (int i = 0; i < 360 && !hitByTheDoor; i++)
        {
            world.ClearEvents();
            world.Step(Dt, new PlayerCommands { Move = Vector2.UnitX, AimTarget = world.Player.Position + new Vector2(400f, 0f) });
            hitByTheDoor = world.Events.OfType<ActorKnockedDown>().Any(e => e.Target == sleeper && e.Method == HitMethod.Door);
        }

        Assert.True(hitByTheDoor);
        Assert.True(sleeper.IsDown);
    }

    [Fact]
    public void A_kicked_door_knocks_down_nobody_it_does_not_reach()
    {
        // Three tiles past the door, out of its sweep.
        GameWorld world = Level(Load(scenes: true), "cal_door", new Vector2(2, 4), Sleeper(18, 6));
        Actor sleeper = world.FindActor("sleeper")!;
        Door door = DoorNear(world, new Vector2(14, 4));

        for (int i = 0; i < 300; i++)
        {
            world.Step(Dt, new PlayerCommands { Move = Vector2.UnitX, AimTarget = world.Player.Position + new Vector2(400f, 0f) });
            Assert.False(sleeper.IsDown, "knocked down without being touched");
        }

        Assert.True(MathF.Abs(door.Angle) > 1.4f, "the door was not kicked open");
    }
}
