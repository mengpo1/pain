using System.Numerics;
using TopDown.Content;
using TopDown.Core.Ai;
using TopDown.Core.Definitions;
using TopDown.Core.Geometry;
using TopDown.Core.World;
using Xunit.Abstractions;
using static TopDown.Tests.DemoSweep;

namespace TopDown.Tests;

/// <summary>LEVEL-03 probe: two ordinary ways for an enemy to end in a pocket, then the player goes away.</summary>
public class DemoScenarios(ITestOutputHelper output)
{
    private static GameWorld World(ContentDatabase content, string enemy, Vector2 enemyAt, Vector2 playerAt, string? playerWeapon)
    {
        LevelDefinition level = content.Levels["demo"];
        level.Actors.Clear();
        level.Actors.Add(new LevelActor { Id = "hunter", Definition = enemy, Position = new Vector2(1, 1), WeaponId = enemy == "dog" ? null : LevelBuilder.NoWeapon });
        level.Actors.Add(new LevelActor { Id = "far", Definition = "thug", Position = new Vector2(-50, -50), Behavior = AiBehavior.Dormant, WeaponId = LevelBuilder.NoWeapon });
        level.Triggers.Clear();
        level.Weapons.Clear();
        level.Player.WeaponId = playerWeapon ?? LevelBuilder.NoWeapon;
        content.Definitions.Rules.Execution.EnemiesCanExecute = false;
        GameWorld world = GameWorld.Create(level, content.Definitions, seed: 1, modifier: new ModifierDefinition { Id = "bench", DamageTaken = 0f });
        Actor hunter = Hunter(world);
        hunter.Position = hunter.PreviousPosition = enemyAt;
        world.Player.Position = world.Player.PreviousPosition = playerAt;
        return world;
    }

    private static Actor Hunter(GameWorld world) => world.Actors.First(a => a != world.Player && a.Brain is { State: not AiState.Dormant });

    /// <summary>The player walks the waypoints (straight from one to the next) for at most <paramref name="seconds"/>.</summary>
    private static void Walk(GameWorld world, List<Vector2> waypoints, float seconds, Action? each = null)
    {
        int i = 0;
        for (int s = 0; s < seconds * 120; s++)
        {
            Actor p = world.Player;
            while (i < waypoints.Count && Vector2.Distance(p.Position, waypoints[i]) < 6f) i++;
            Vector2 move = i < waypoints.Count ? Geo.NormalizeOrZero(waypoints[i] - p.Position) : Vector2.Zero;
            world.Step(Dt, new PlayerCommands { Move = move, Run = true, AimTarget = p.Position + (move == Vector2.Zero ? Vector2.UnitX : move) * 50f });
            each?.Invoke();
        }
    }

    private sealed record Outcome(string Text, bool Stuck);

    /// <summary>After the player went away: is the enemy in the pocket, without reaching the player, after 6 s?</summary>
    private static Outcome Watch(GameWorld world, Vector2 playerAt, float seconds)
    {
        Actor hunter = Hunter(world);
        world.Player.Position = world.Player.PreviousPosition = playerAt;
        Vector2 start = hunter.Position;
        bool wasIn = DemoPlay.InPocket(world, hunter);
        float away = 0f;
        for (int s = 1; s <= seconds * 120; s++)
        {
            hunter.Brain!.AlertTo(world.Player);
            world.Step(Dt, new PlayerCommands { AimTarget = playerAt + Vector2.UnitX });
            world.Player.Position = world.Player.PreviousPosition = playerAt;
            away = MathF.Max(away, Vector2.Distance(start, hunter.Position));
            if (Vector2.Distance(hunter.Position, playerAt) <= hunter.Radius + world.Player.Radius + 14f)
                return new($"{(wasIn ? "in pocket" : "outside")} at ({start.X:0}, {start.Y:0}), reaches the player in {s * Dt:0.00} s", false);
        }
        return new($"{(wasIn ? "IN POCKET" : "outside")} at ({start.X:0}, {start.Y:0}), does not reach the player in {seconds:0} s (moved at most {away:0} units)", wasIn && away < 12f);
    }

    [Theory]
    [InlineData(null, "thug", 10f)]
    [InlineData(null, "brute", 14f)]
    [InlineData(null, "dog", 9f)]
    public void LureThenLeave(string? mod, string enemy, float radius)
    {
        List<Spot> spots = Sweep(mod, radius);
        ContentDatabase content = LoadWithRadius(mod, radius);
        GameWorld any = Quiet(content);
        var pockets = DemoStudy.Pockets(content, spots, radius);
        int runs = 0, stuck = 0, entered = 0;
        output.WriteLine($"== {mod ?? "action"} {enemy}: lure into the pocket, then leave for the far end of the room");
        foreach (var p in pockets.Where(p => p.Room.Count > 0))
        {
            Spot rep = DemoStudy.Representatives(p.Spots, 1)[0];
            // The room tile where the body gets out, and the room tile farthest from it.
            var exit = p.Room.OrderBy(t => Vector2.Distance(any.Map.TileCenter(t.X, t.Y), rep.At)).First();
            Vector2 exitAt = any.Map.TileCenter(exit.X, exit.Y);
            var path = new List<Vector2>();
            var far = p.Room.OrderByDescending(t => any.Pathfinder.FindPath(exitAt, any.Map.TileCenter(t.X, t.Y), path) ? path.Count : 0).First();
            any.Pathfinder.FindPath(exitAt, any.Map.TileCenter(far.X, far.Y), path);
            var route = new List<Vector2> { exitAt };
            route.AddRange(path);
            // Enemy starts on the room tiles 3 to 5 tiles from the exit.
            foreach (var t in p.Room.Where(t => { float d = Vector2.Distance(any.Map.TileCenter(t.X, t.Y), exitAt) / 32f; return d >= 3f && d <= 5f; }).Take(6))
            {
                GameWorld world = World(content, enemy, any.Map.TileCenter(t.X, t.Y), rep.At, null);
                Hunter(world).Brain!.AlertTo(world.Player);
                bool inside = false;
                Walk(world, [rep.At], 2.5f, () => inside |= DemoPlay.InPocket(world, Hunter(world)));
                Walk(world, route, 4f, () => inside |= DemoPlay.InPocket(world, Hunter(world)));
                Outcome o = Watch(world, world.Player.Position, 6f);
                runs++;
                if (inside) entered++;
                if (o.Stuck) stuck++;
                if (inside || o.Stuck) output.WriteLine($"   P{p.Id} {string.Join(" ", p.Props.Select(i => $"#{i}"))} enemy from {t}: entered pocket {inside} | {o.Text}");
            }
        }
        output.WriteLine($"   total: {runs} runs, enemy entered the pocket in {entered}, stuck there after the player left in {stuck}");
    }

    [Theory]
    [InlineData(null, "thug", 10f, "bat")]
    [InlineData(null, "thug", 10f, null)]
    [InlineData(null, "brute", 14f, "bat")]
    [InlineData(null, "dog", 9f, "bat")]
    public void KnockedIntoThePocket(string? mod, string enemy, float radius, string? weapon)
    {
        List<Spot> spots = Sweep(mod, radius);
        ContentDatabase content = LoadWithRadius(mod, radius);
        GameWorld any = Quiet(content);
        var pockets = DemoStudy.Pockets(content, spots, radius);
        int runs = 0, inPocket = 0, stuck = 0;
        output.WriteLine($"== {mod ?? "action"} {enemy}, player with {weapon ?? "fists"}: hit toward the pocket, then the player goes to the far end of the room");
        foreach (var p in pockets.Where(p => p.Room.Count > 0))
        {
            Spot rep = DemoStudy.Representatives(p.Spots, 1)[0];
            var exit = p.Room.OrderBy(t => Vector2.Distance(any.Map.TileCenter(t.X, t.Y), rep.At)).First();
            Vector2 exitAt = any.Map.TileCenter(exit.X, exit.Y);
            var far = p.Room.OrderByDescending(t => Vector2.Distance(any.Map.TileCenter(t.X, t.Y), exitAt)).First();
            // Room tiles near the pocket; the enemy stands there, the player 26 units behind it, both on the line to the pocket.
            foreach (var t in p.Room.Where(t => Vector2.Distance(any.Map.TileCenter(t.X, t.Y), rep.At) < 80f))
            for (int k = 0; k < 16; k++)
            {
                Vector2 dir = Geo.FromAngle(k * MathF.PI / 8f);
                Vector2 enemyAt = any.Map.TileCenter(t.X, t.Y);
                if (Vector2.Dot(dir, Geo.NormalizeOrZero(rep.At - enemyAt)) < 0.5f) continue;
                Vector2 playerAt = enemyAt - dir * 26f;
                (int px, int py) = any.Map.TileAt(playerAt);
                if (!any.Pathfinder.IsWalkable(px, py) || !any.Physics.CanWalkStraight(playerAt, enemyAt, radius)) continue;
                GameWorld world = World(content, enemy, enemyAt, playerAt, weapon);
                Actor hunter = Hunter(world);
                world.Player.Facing = Geo.ToAngle(dir);
                // One blow, then 3 s for the enemy to fall, slide and get up, the player standing still.
                for (int s = 0; s < 360; s++)
                    world.Step(Dt, new PlayerCommands { AttackPressed = s == 0, AimTarget = hunter.Position });
                runs++;
                if (!DemoPlay.InPocket(world, hunter)) continue;
                inPocket++;
                Outcome o = Watch(world, any.Map.TileCenter(far.X, far.Y), 6f);
                if (o.Stuck) stuck++;
                output.WriteLine($"   P{p.Id} {string.Join(" ", p.Props.Select(i => $"#{i}"))} hit from tile {t} dir {k}: {o.Text}");
            }
        }
        output.WriteLine($"   total: {runs} blows, enemy ends in the pocket after {inPocket}, still stuck 6 s after the player left in {stuck}");
    }
}
