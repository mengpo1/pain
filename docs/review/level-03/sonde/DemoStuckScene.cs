using System.Numerics;
using TopDown.Content;
using TopDown.Core.Ai;
using TopDown.Core.Definitions;
using TopDown.Core.Geometry;
using TopDown.Core.World;
using Xunit.Abstractions;

namespace TopDown.Tests;

/// <summary>LEVEL-03 probe: an unscripted thug with a bat behind a corner plant, the player idle in view. Does it come?</summary>
public class DemoStuckScene(ITestOutputHelper output)
{
    [Theory]
    [InlineData(null, 14.5625f, 10.4375f)]          // P9, behind plant #22 (lobby, top right)
    [InlineData("noct_inspired", 14.1875f, 10.8125f)] // same pocket with the full walls (470, 362)
    public void Candidates(string? mod, float ex, float ey)
    {
        ContentDatabase content = DemoGeometry.Load(mod);
        var level0 = content.Levels["demo"];
        GameWorld any = GameWorld.Create(level0, content.Definitions, seed: 1);
        Vector2 at = level0.ToWorld(new Vector2(ex, ey));
        int shown = 0;
        for (int ty = 11; ty <= 17 && shown < 12; ty++)
        for (int tx = 1; tx <= 14 && shown < 12; tx++)
        {
            if (!any.Pathfinder.IsWalkable(tx, ty)) continue;
            Vector2 p = any.Map.TileCenter(tx, ty);
            float d = Vector2.Distance(p, at);
            if (d < 140f || d > 320f || any.Physics.CanWalkStraight(at, p, 10f) || !any.Physics.HasLineOfSight(at, p, Blocking.Vision)) continue;
            LevelDefinition level = DemoGeometry.Load(mod).Levels["demo"];
            level.Actors.Clear();
            level.Actors.Add(new LevelActor { Id = "stuck", Definition = "thug", Position = new Vector2(ex, ey), WeaponId = "bat", Behavior = AiBehavior.Guard, FacingDegrees = Geo.ToAngle(p - at) * 180f / MathF.PI });
            level.Player.Position = new Vector2(tx, ty);
            level.Weapons.Clear();
            GameWorld world = GameWorld.Create(level, content.Definitions, seed: 1);
            Actor thug = world.Actors.First(a => a != world.Player);
            string states = "";
            float away = 0f;
            for (int s = 1; s <= 12 * 120; s++)
            {
                world.Step(1f / 120f, new PlayerCommands { AimTarget = world.Player.Position + Vector2.UnitX });
                away = MathF.Max(away, Vector2.Distance(thug.Position, at));
                if (s % 240 == 0) states += $" t={s / 120}s {thug.Brain!.State} ({thug.Position.X:0},{thug.Position.Y:0})";
            }
            shown++;
            output.WriteLine($"{mod ?? "action"} player tile ({tx},{ty}) dist {d:0}: thug moved at most {away:0.0} |{states} | player hp {world.Player.Health}");
        }
    }
}
