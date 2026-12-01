using System.Numerics;
using TopDown.Content;
using TopDown.Core.Ai;
using TopDown.Core.Definitions;
using TopDown.Core.Geometry;
using TopDown.Core.World;
using Xunit.Abstractions;
using static TopDown.Tests.DemoSweep;

namespace TopDown.Tests;

/// <summary>
/// LEVEL-03 probe: the whole demo level played by a copy of the game's autopilot (src/TopDown.Desktop/Screens/Autopilot.cs),
/// player kept alive, many seeds. Do enemies end up in a pocket during ordinary play, and do they stay there?
/// </summary>
public class DemoPlay(ITestOutputHelper output)
{
    private sealed class Pilot
    {
        private readonly List<Vector2> _path = new();
        private float _repathTime;
        private int _pathIndex;
        public bool TakeWeapons = true;

        public void Drive(GameWorld world, ref PlayerCommands commands, float time)
        {
            Actor player = world.Player;
            if (!player.IsAlive) return;
            if (player.State == ActorState.Executing) { commands.AttackPressed = true; return; }
            if (world.Combat.FindExecutionTarget(player) is not null) { commands.InteractPressed = true; commands.Move = Vector2.Zero; return; }
            Actor? enemy = world.Actors.Where(a => a.IsAlive && player.IsHostileTo(a) && (!a.IsDown || a.IsWounded))
                .OrderBy(a => a.IsDown).ThenBy(a => Vector2.Distance(a.Position, player.Position)).FirstOrDefault();
            Vector2 goal;
            if (TakeWeapons && player.Weapon is null && world.Weapons.FirstOrDefault(w => !w.IsFlying) is { } weapon && Vector2.Distance(weapon.Position, player.Position) < 260f)
            {
                goal = weapon.Position;
                if (world.Combat.FindPickup(player) is not null) commands.PickupOrThrowPressed = true;
            }
            else if (enemy is not null)
            {
                goal = enemy.Position;
                bool visible = world.Physics.HasLineOfSight(player.Position, enemy.Position, Blocking.Projectiles);
                commands.AimTarget = enemy.Position;
                float reach = world.Combat.CurrentWeapon(player) is { IsFirearm: true } ? 500f : 40f;
                if (visible && Vector2.Distance(enemy.Position, player.Position) < reach) { commands.AttackPressed = true; commands.AttackHeld = true; }
            }
            else { commands.Move = Vector2.Zero; return; }
            if (player.Weapon is { IsEmpty: true }) commands.ReloadPressed = true;
            if (time > _repathTime || _path.Count == 0)
            {
                world.Pathfinder.FindPath(player.Position, goal, _path);
                _pathIndex = 0;
                _repathTime = time + 0.3f;
            }
            while (_pathIndex < _path.Count - 1 && Vector2.Distance(_path[_pathIndex], player.Position) < 10f) _pathIndex++;
            Vector2 target = _path.Count > 0 ? _path[Math.Min(_pathIndex, _path.Count - 1)] : goal;
            Vector2 direction = target - player.Position;
            commands.Move = direction.LengthSquared() > 4f ? Vector2.Normalize(direction) : Vector2.Zero;
            if (enemy is null) commands.AimTarget = player.Position + commands.Move * 50f;
        }
    }

    internal static bool InPocket(GameWorld world, Actor a)
    {
        (int x, int y) = world.Map.TileAt(a.Position);
        return !world.Pathfinder.IsWalkable(x, y) && Exits(world, a.Position, a.Radius) == 0;
    }

    [Theory]
    [InlineData(null, true)]
    [InlineData(null, false)]
    [InlineData("noct_inspired", true)]
    public void Playthroughs(string? mod, bool weapons)
    {
        ContentDatabase content = DemoGeometry.Load(mod);
        int runs = 40, completed = 0, entries = 0, stuckRuns = 0;
        var log = new List<string>();
        for (int seed = 1; seed <= runs; seed++)
        {
            LevelDefinition level = DemoGeometry.Load(mod).Levels["demo"];
            level.Player.Position += new Vector2((seed % 5 - 2) * 0.3f, (seed / 5 % 3 - 1) * 0.3f);
            // Test bench only: the player takes no damage and cannot be executed, so the run goes on.
            content.Definitions.Rules.Execution.EnemiesCanExecute = false;
            GameWorld world = GameWorld.Create(level, content.Definitions, seed: seed, modifier: new ModifierDefinition { Id = "bench", DamageTaken = 0f });
            var pilot = new Pilot { TakeWeapons = weapons };
            var inside = new Dictionary<Actor, (float Since, Vector2 At, string How)>();
            var downAt = new Dictionary<Actor, float>();
            var reported = new HashSet<Actor>();
            bool anyStuck = false;
            float t = 0f;
            for (int s = 0; s < 240 * 120 && !world.Objectives.AllComplete; s++)
            {
                var c = new PlayerCommands { AimTarget = world.Player.Position + Vector2.UnitX };
                pilot.Drive(world, ref c, t);
                world.Step(Dt, c);
                t += Dt;
                foreach (Actor a in world.Actors)
                {
                    if (a == world.Player || !a.IsAlive) { inside.Remove(a); continue; }
                    if (a.IsDown) { downAt[a] = t; inside.Remove(a); continue; }
                    if (!InPocket(world, a)) { inside.Remove(a); continue; }
                    if (!inside.ContainsKey(a))
                    {
                        string how = downAt.TryGetValue(a, out float d) && t - d < 0.5f ? "got up there (knocked down)" : $"walked/pushed in ({a.Brain?.State})";
                        inside[a] = (t, a.Position, how);
                        entries++;
                        log.Add($"   seed {seed} t={t:0.0}s {a.Definition.Id} enters a pocket at ({a.Position.X:0}, {a.Position.Y:0}) tile {world.Map.TileAt(a.Position)}: {how}");
                    }
                    else if (t - inside[a].Since > 3f && !reported.Contains(a) && Vector2.Distance(a.Position, inside[a].At) < 12f)
                    {
                        reported.Add(a);
                        anyStuck = true;
                        log.Add($"   seed {seed} t={t:0.0}s {a.Definition.Id} STILL there after 3 s ({a.Brain?.State}), player at ({world.Player.Position.X:0}, {world.Player.Position.Y:0}) straight line {world.Physics.CanWalkStraight(a.Position, world.Player.Position, a.Radius)}");
                    }
                }
            }
            if (!world.Objectives.AllComplete && Environment.GetEnvironmentVariable("LEVEL03_DEBUG") == "1")
            {
                var path = new List<Vector2>();
                foreach (Actor a in world.Actors.Where(a => a != world.Player && a.IsAlive))
                    log.Add($"   debug seed {seed}: player ({world.Player.Position.X:0},{world.Player.Position.Y:0}) tile {world.Map.TileAt(world.Player.Position)} {world.Player.State} weapon {world.Player.Weapon?.Definition.Id ?? "fists"} execTarget {world.Combat.FindExecutionTarget(world.Player)?.Definition.Id}; {a.Definition.Id} hp {a.Health} state {a.State} pos ({a.Position.X:0.0},{a.Position.Y:0.0}) dist {Vector2.Distance(a.Position, world.Player.Position):0.0} facing-player {MathF.Abs(Geo.AngleDifference(world.Player.Facing, Geo.ToAngle(a.Position - world.Player.Position))):0.00}; {a.Definition.Id} tile {world.Map.TileAt(a.Position)} exits {Exits(world, a.Position, a.Radius)}; player->enemy path {world.Pathfinder.FindPath(world.Player.Position, a.Position, path)} ({path.Count}); enemy->player path r {world.Pathfinder.FindPath(a.Position, world.Player.Position, path, a.Radius)} ({path.Count}) {string.Join(" ", path.Take(6).Select(p => world.Map.TileAt(p)))}; brain path {a.Brain?.Path.Count} straight {world.Physics.CanWalkStraight(a.Position, world.Player.Position, a.Radius)} LOS {world.Physics.HasLineOfSight(a.Position, world.Player.Position, Blocking.Vision)}");
            }
            if (world.Objectives.AllComplete) completed++;
            if (anyStuck) stuckRuns++;
            log.Add($" seed {seed}: {(world.Objectives.AllComplete ? $"complete at {t:0.0} s" : $"NOT complete after {t:0} s, {world.Actors.Count(a => a != world.Player && a.IsAlive)} enemies alive: {string.Join(", ", world.Actors.Where(a => a != world.Player && a.IsAlive).Select(a => $"{a.Definition.Id} ({a.Position.X:0}, {a.Position.Y:0}) {a.State}/{a.Brain?.State} inPocket {InPocket(world, a)}"))}")}");
        }
        output.WriteLine($"== {mod ?? "action"} weapons {weapons}: {runs} runs, {completed} completed, {entries} pocket entries, {stuckRuns} runs with an enemy held 3+ s in a pocket");
        foreach (string line in log) output.WriteLine(line);
    }
}
