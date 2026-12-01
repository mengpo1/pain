using System.Numerics;
using TopDown.Content;
using TopDown.Core.Ai;
using TopDown.Core.Definitions;
using TopDown.Core.Geometry;
using TopDown.Core.World;
using Xunit.Abstractions;
using static TopDown.Tests.DemoSweep;

namespace TopDown.Tests;

/// <summary>LEVEL-03 probe: pockets as physical regions, their causes, and what a real enemy does there.</summary>
public class DemoStudy(ITestOutputHelper output)
{
    internal sealed record Pocket(int Id, List<Spot> Spots, List<(int X, int Y)> Tiles, List<int> Props, List<(int X, int Y)> Room, (int X, int Y) Door);
    internal sealed record Run(bool Reached, float Time, float MaxAway, Vector2 End);

    /// <summary>Positions without a body exit, joined when 16 units or less apart with a clear line between them.</summary>
    internal static List<Pocket> Pockets(ContentDatabase content, List<Spot> spots, float radius)
    {
        GameWorld world = Quiet(content);
        var special = spots.Where(s => s.Exit != "body").ToList();
        int[] parent = Enumerable.Range(0, special.Count).ToArray();
        int Find(int i) => parent[i] == i ? i : parent[i] = Find(parent[i]);
        for (int i = 0; i < special.Count; i++)
            for (int j = i + 1; j < special.Count; j++)
                if (Vector2.Distance(special[i].At, special[j].At) <= 16f && world.Physics.CanWalkStraight(special[i].At, special[j].At, 0f))
                    parent[Find(i)] = Find(j);
        var pockets = new List<Pocket>();
        var props = world.Props.ToList();
        foreach (var g in special.Select((s, i) => (s, i)).GroupBy(t => Find(t.i)).OrderBy(g => g.Min(t => t.s.Tile.Y)).ThenBy(g => g.Min(t => t.s.Tile.X)))
        {
            var group = g.Select(t => t.s).ToList();
            var tiles = group.Select(s => s.Tile).Distinct().OrderBy(t => t.Y).ThenBy(t => t.X).ToList();
            // Props blocking a tile around the positions (they take away the walkable neighbours).
            var cause = Enumerable.Range(0, props.Count).Where(p => tiles.Any(t =>
                Enumerable.Range(-1, 3).Any(dy => Enumerable.Range(-1, 3).Any(dx => props[p].Bounds.Intersects(world.Map.TileRect(t.X + dx, t.Y + dy)))))).ToList();
            (List<(int, int)> room, (int, int) door) = PhysicalRoom(content, group, radius);
            pockets.Add(new Pocket(pockets.Count, group, tiles, cause, room, door));
        }
        return pockets;
    }

    internal static bool OutOfPocket(GameWorld world, Vector2 p, float r)
    {
        (int x, int y) = world.Map.TileAt(p);
        return world.Pathfinder.IsWalkable(x, y) || Exits(world, p, r) > 0;
    }

    /// <summary>
    /// The player walks out of the pocket (from its most visited position, 16 directions, 1 s). The room is the
    /// flood fill from the first walkable tile it gets to in a straight line once out of the pocket (before any door).
    /// </summary>
    internal static (List<(int X, int Y)>, (int, int)) PhysicalRoom(ContentDatabase content, List<Spot> group, float radius)
    {
        Spot rep = group.OrderByDescending(s => s.Hits).First();
        var votes = new Dictionary<(int, int), int>();
        GameWorld any = Quiet(content);
        var doors = DoorTiles(any);
        for (int k = 0; k < 16; k++)
        {
            GameWorld world = Quiet(content);
            Actor p = world.Player;
            p.Position = p.PreviousPosition = rep.At;
            Vector2 dir = Geo.FromAngle(k * MathF.PI / 8f);
            for (int s = 0; s < 120; s++)
            {
                world.Step(Dt, new PlayerCommands { Move = dir, AimTarget = p.Position + dir * 50f });
                (int x, int y) = world.Map.TileAt(p.Position);
                (int, int)? first = null;
                if (world.Pathfinder.IsWalkable(x, y)) first = (x, y);
                else
                    for (int dy = -1; dy <= 1 && first is null; dy++) for (int dx = -1; dx <= 1 && first is null; dx++)
                        if (world.Pathfinder.IsWalkable(x + dx, y + dy) && world.Physics.CanWalkStraight(p.Position, world.Map.TileCenter(x + dx, y + dy), radius)) first = (x + dx, y + dy);
                if (first is null) continue;
                if (!doors.Contains(first.Value)) votes[first.Value] = votes.GetValueOrDefault(first.Value) + 1;
                break;
            }
        }
        if (votes.Count == 0) return ([], (0, 0));
        // Several directions may lead to different rooms (through a door): keep the room most of them reach.
        var rooms = votes.Keys.Select(t => Flood(any, t)).ToList();
        var best = rooms.OrderByDescending(r => votes.Where(v => r.Contains(v.Key)).Sum(v => v.Value)).First();
        return (best, (0, 0));
    }

    /// <summary>Door tiles, from the level's own map symbols.</summary>
    internal static HashSet<(int, int)> DoorTiles(GameWorld world)
    {
        LevelDefinition level = world.Level;
        var tiles = new HashSet<(int, int)>();
        for (int y = 0; y < level.Map.Count; y++)
            for (int x = 0; x < level.Map[y].Length; x++)
                if (level.DoorSymbols.ContainsKey(level.Map[y][x].ToString())) tiles.Add((x, y));
        return tiles;
    }

    internal static List<(int X, int Y)> Flood(GameWorld world, (int X, int Y) from)
    {
        var doors = DoorTiles(world);
        var seen = new HashSet<(int, int)> { from };
        var queue = new Queue<(int X, int Y)>([from]);
        while (queue.Count > 0)
        {
            var c = queue.Dequeue();
            foreach (var (dx, dy) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
            {
                var n = (c.X + dx, c.Y + dy);
                if (world.Pathfinder.IsWalkable(n.Item1, n.Item2) && !doors.Contains(n) && seen.Add(n)) queue.Enqueue(n);
            }
        }
        return seen.OrderBy(t => t.Item2).ThenBy(t => t.Item1).Select(t => (t.Item1, t.Item2)).ToList();
    }

    /// <summary>
    /// An enemy at <paramref name="at"/> that always knows where the player stands (alerted every step), so only
    /// navigation decides. Reached: within reach of the player. MaxAway: how far it ever got from its start.
    /// </summary>
    internal static Run Pursue(ContentDatabase content, string enemy, Vector2 at, Vector2 player, float seconds, List<Vector2>? trace = null)
    {
        LevelDefinition level = content.Levels["demo"];
        level.Actors.Clear();
        level.Actors.Add(new LevelActor { Id = "hunter", Definition = enemy, Position = new Vector2(1, 1), WeaponId = enemy == "dog" ? null : LevelBuilder.NoWeapon });
        level.Actors.Add(new LevelActor { Id = "far", Definition = "thug", Position = new Vector2(-50, -50), Behavior = AiBehavior.Dormant, WeaponId = LevelBuilder.NoWeapon });
        level.Triggers.Clear();
        GameWorld world = GameWorld.Create(level, content.Definitions, seed: 1);
        Actor hunter = world.Actors.First(a => a != world.Player && a.Brain is { State: not AiState.Dormant });
        hunter.Position = hunter.PreviousPosition = at;
        world.Player.Position = world.Player.PreviousPosition = player;
        float away = 0f;
        for (int s = 1; s <= (int)(seconds * 120); s++)
        {
            hunter.Brain!.AlertTo(world.Player);
            world.Step(Dt, new PlayerCommands { AimTarget = player + Vector2.UnitX });
            world.Player.Position = world.Player.PreviousPosition = player;
            world.Player.Velocity = Vector2.Zero;
            away = MathF.Max(away, Vector2.Distance(hunter.Position, at));
            if (trace is not null && s % 12 == 0) trace.Add(hunter.Position);
            if (Vector2.Distance(hunter.Position, world.Player.Position) <= hunter.Radius + world.Player.Radius + 14f)
                return new Run(true, s * Dt, away, hunter.Position);
        }
        return new Run(false, seconds, away, hunter.Position);
    }

    internal static List<Spot> Representatives(List<Spot> spots, int count)
    {
        var picked = new List<Spot>();
        foreach (Spot s in spots.OrderByDescending(s => s.Hits).ThenBy(s => s.At.X).ThenBy(s => s.At.Y))
        {
            if (picked.Any(p => Vector2.Distance(p.At, s.At) < 10f)) continue;
            picked.Add(s);
            if (picked.Count == count) break;
        }
        return picked;
    }

    internal static int PhysicalExits(ContentDatabase content, Vector2 at, float r)
    {
        int n = 0;
        for (int k = 0; k < 16; k++)
        {
            GameWorld world = Quiet(content);
            Actor p = world.Player;
            p.Position = p.PreviousPosition = at;
            Vector2 dir = Geo.FromAngle(k * MathF.PI / 8f);
            for (int s = 0; s < 120; s++)
            {
                world.Step(Dt, new PlayerCommands { Move = dir, AimTarget = p.Position + dir * 50f });
                if (Vector2.Distance(p.Position, at) > 16f && OutOfPocket(world, p.Position, r)) { n++; break; }
            }
        }
        return n;
    }

    [Theory]
    [InlineData(null, "thug", 10f)]
    [InlineData(null, "dog", 9f)]
    [InlineData(null, "brute", 14f)]
    [InlineData("noct_inspired", "thug", 10f)]
    [InlineData("noct_inspired", "dog", 9f)]
    [InlineData("noct_inspired", "brute", 14f)]
    public void Table(string? mod, string enemy, float radius)
    {
        List<Spot> spots = Sweep(mod, radius);
        ContentDatabase content = LoadWithRadius(mod, radius);
        GameWorld world = Quiet(content);
        List<Pocket> pockets = Pockets(content, spots, radius);
        output.WriteLine($"== {mod ?? "action"} {enemy} r={radius}: {spots.Count} end positions in blocked tiles, {spots.Count(s => s.Exit != "body")} without a body exit, {pockets.Count} pockets");
        var path = new List<Vector2>();
        foreach (Pocket p in pockets)
        {
            string kinds = string.Join(" ", p.Spots.GroupBy(s => s.Exit).Select(k => $"{k.Key}:{k.Count()}"));
            var xs = p.Spots.Select(s => s.At.X); var ys = p.Spots.Select(s => s.At.Y);
            output.WriteLine($"P{p.Id} {p.Spots.Count} positions [{kinds}] hits {p.Spots.Sum(s => s.Hits)} | x {xs.Min():0.0}..{xs.Max():0.0} y {ys.Min():0.0}..{ys.Max():0.0} | tiles {string.Join(" ", p.Tiles)} | props {string.Join(" ", p.Props.Select(i => $"#{i} {world.Props[i].Definition.Sprite[5..]}"))} | room {p.Room.Count} tiles from {(p.Room.Count > 0 ? p.Room[0] : default)}");
            if (p.Room.Count == 0) continue;
            // Control: an enemy on the room tile nearest the pocket.
            var near = p.Room.OrderBy(t => Vector2.Distance(world.Map.TileCenter(t.X, t.Y), p.Spots[0].At)).First();
            Vector2 control = world.Map.TileCenter(near.X, near.Y);
            var controlRuns = p.Room.Select(t => Pursue(content, enemy, control, world.Map.TileCenter(t.X, t.Y), 5f)).ToList();
            output.WriteLine($"   control: {enemy} on room tile {near} reaches the player on {controlRuns.Count(r => r.Reached)}/{p.Room.Count} room tiles within 5 s (mean {controlRuns.Where(r => r.Reached).Select(r => r.Time).DefaultIfEmpty().Average():0.00} s, worst {controlRuns.Where(r => r.Reached).Select(r => r.Time).DefaultIfEmpty().Max():0.00} s)");
            foreach (Spot rep in Representatives(p.Spots, 3))
            {
                int physical = PhysicalExits(content, rep.At, radius);
                int astar = p.Room.Count(t => world.Pathfinder.FindPath(rep.At, world.Map.TileCenter(t.X, t.Y), path, radius));
                int straight = p.Room.Count(t => world.Physics.CanWalkStraight(rep.At, world.Map.TileCenter(t.X, t.Y), radius));
                int reached = 0, immobile = 0; float worst = 0f, sum = 0f;
                foreach (var t in p.Room)
                {
                    Run r = Pursue(content, enemy, rep.At, world.Map.TileCenter(t.X, t.Y), 5f);
                    if (r.Reached) { reached++; worst = MathF.Max(worst, r.Time); sum += r.Time; }
                    else if (r.MaxAway < 12f) immobile++;
                }
                int caught = p.Room.Count(t => Pursue(content, enemy, world.Map.TileCenter(t.X, t.Y), rep.At, 6f).Reached);
                output.WriteLine($"   ({rep.At.X:0.0}, {rep.At.Y:0.0}) tile {rep.Tile} exit {rep.Exit} hits {rep.Hits} | player walks out {physical}/16 dirs | A* {astar}/{p.Room.Count}, straight line {straight} | {enemy} there reaches player: {reached}/{p.Room.Count} (mean {(reached > 0 ? sum / reached : 0):0.00} s, worst {worst:0.00} s), immobile {immobile} | player there caught from {caught}/{p.Room.Count}");
            }
        }
    }
}
