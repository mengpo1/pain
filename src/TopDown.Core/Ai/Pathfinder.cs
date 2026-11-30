using System.Numerics;
using TopDown.Core.World;

namespace TopDown.Core.Ai;

/// <summary>
/// A* on the tile grid, 8 directions, without cutting corners. Buffers are reused between
/// searches so pathfinding does not allocate per call.
/// </summary>
/// <remarks>
/// A start or a goal can lie in a blocked tile: in the open part of a thin wall's tile, beside a prop.
/// Such a tile touches both sides of the obstacle, so the search only leaves it, or only ends next to
/// it, through the neighbours that a straight line from the actual position reaches. A start with no
/// such neighbour gets no path rather than one through the obstacle.
/// </remarks>
public sealed class Pathfinder
{
    private static readonly (int Dx, int Dy, float Cost)[] Neighbours =
    [
        (1, 0, 1f), (-1, 0, 1f), (0, 1, 1f), (0, -1, 1f),
        (1, 1, 1.4142f), (1, -1, 1.4142f), (-1, 1, 1.4142f), (-1, -1, 1.4142f),
    ];

    private readonly TileMap _map;
    private readonly Func<int, int, bool> _isWalkable;
    private readonly Func<Vector2, Vector2, float, bool>? _canWalkStraight;
    private readonly float[] _cost;
    private readonly int[] _parent;
    private readonly int[] _stamp;
    private readonly PriorityQueue<int, float> _open = new();
    private readonly List<int> _reversed = new();
    private int _currentStamp;

    /// <param name="canWalkStraight">
    /// Straight move test (from, to, radius) against the real obstacles; without it, a start or a goal
    /// in a blocked tile is linked to all its neighbours.
    /// </param>
    public Pathfinder(TileMap map, Func<int, int, bool> isWalkable, Func<Vector2, Vector2, float, bool>? canWalkStraight = null)
    {
        _map = map;
        _isWalkable = isWalkable;
        _canWalkStraight = canWalkStraight;
        int size = map.Width * map.Height;
        _cost = new float[size];
        _parent = new int[size];
        _stamp = new int[size];
    }

    /// <summary>Maximum number of expanded tiles before giving up.</summary>
    public int MaxExpandedNodes { get; init; } = 6000;

    public bool IsWalkable(int x, int y) => _map.InBounds(x, y) && _isWalkable(x, y);

    /// <summary>
    /// Fills <paramref name="result"/> with waypoints (tile centres, then the exact goal).
    /// Returns false when the goal cannot be reached. <paramref name="radius"/> is the walker's size,
    /// used to leave a blocked start tile.
    /// </summary>
    public bool FindPath(Vector2 from, Vector2 to, List<Vector2> result, float radius = 0f)
    {
        result.Clear();
        (int startX, int startY) = _map.TileAt(from);
        (int goalX, int goalY) = _map.TileAt(to);
        bool exactGoal = IsWalkable(goalX, goalY);
        // A goal in the open part of a blocked tile: the path ends on one of the neighbours a straight
        // line from the goal reaches (its side of the obstacle), the cheapest to get to, then at the goal.
        int goalSides = exactGoal ? 0 : StraightNeighbours(to, goalX, goalY, 0f);
        bool besideGoal = goalSides != 0;
        if (!exactGoal && !besideGoal && !TryNearestWalkable(ref goalX, ref goalY, startX, startY)) return false;
        if (!_map.InBounds(startX, startY)) return false;

        int width = _map.Width;
        int start = startY * width + startX;
        int goal = goalY * width + goalX;
        if (besideGoal ? IsGoalSide(startX, startY, goalX, goalY, goalSides) : start == goal)
        {
            result.Add(exactGoal ? to : _map.TileCenter(startX, startY));
            if (besideGoal) result.Add(to);
            return true;
        }

        // A start in a blocked tile only leaves it toward the neighbours the walker reaches in a straight
        // line: with its size, else with its centre. None: it is shut in, no path.
        int exits = 0;
        if (!IsWalkable(startX, startY) && _canWalkStraight is not null)
        {
            exits = StraightNeighbours(from, startX, startY, radius);
            if (exits == 0 && radius > 0f) exits = StraightNeighbours(from, startX, startY, 0f);
            if (exits == 0) return false;
        }

        // Several possible ends: the estimate stays below the distance to the nearest one.
        float slack = besideGoal ? 1.4142f : 0f;
        _currentStamp++;
        _open.Clear();
        Visit(start, 0f, -1);
        _open.Enqueue(start, Estimate(startX, startY, goalX, goalY, slack));

        int reached = -1;
        int expanded = 0;
        while (_open.TryDequeue(out int node, out float priority))
        {
            int x = node % width;
            int y = node / width;
            if (besideGoal ? IsGoalSide(x, y, goalX, goalY, goalSides) : node == goal)
            {
                reached = node;
                break;
            }

            // Skip stale queue entries (a cheaper route was found after this one was queued).
            if (priority - Estimate(x, y, goalX, goalY, slack) > _cost[node] + 0.001f) continue;
            if (++expanded > MaxExpandedNodes) return false;

            for (int i = 0; i < Neighbours.Length; i++)
            {
                (int dx, int dy, float stepCost) = Neighbours[i];
                int nx = x + dx;
                int ny = y + dy;
                if (!IsWalkable(nx, ny)) continue;
                if (node == start && exits != 0)
                {
                    // The straight line already rules out walls, corners and props in the way.
                    if ((exits & (1 << i)) == 0) continue;
                }
                else if (dx != 0 && dy != 0 && (!IsWalkable(x + dx, y) || !IsWalkable(x, y + dy))) continue;

                int next = ny * width + nx;
                float cost = _cost[node] + stepCost;
                if (_stamp[next] == _currentStamp && cost >= _cost[next]) continue;
                Visit(next, cost, node);
                _open.Enqueue(next, cost + Estimate(nx, ny, goalX, goalY, slack));
            }
        }

        if (reached < 0) return false;

        _reversed.Clear();
        for (int node = reached; node != start; node = _parent[node]) _reversed.Add(node);
        for (int i = _reversed.Count - 1; i >= 0; i--)
        {
            int node = _reversed[i];
            result.Add(_map.TileCenter(node % width, node / width));
        }

        if (exactGoal) result[^1] = to;
        else if (besideGoal) result.Add(to);
        return true;
    }

    /// <summary>
    /// Walkable neighbours of tile (<paramref name="x"/>, <paramref name="y"/>) whose centre a straight
    /// move of the given size from <paramref name="from"/> reaches, as a bit mask over
    /// <see cref="Neighbours"/>. 0 without the straight move test.
    /// </summary>
    private int StraightNeighbours(Vector2 from, int x, int y, float size)
    {
        if (_canWalkStraight is null) return 0;
        int mask = 0;
        for (int i = 0; i < Neighbours.Length; i++)
        {
            int nx = x + Neighbours[i].Dx;
            int ny = y + Neighbours[i].Dy;
            if (IsWalkable(nx, ny) && _canWalkStraight(from, _map.TileCenter(nx, ny), size)) mask |= 1 << i;
        }

        return mask;
    }

    /// <summary>Whether tile (x, y) is one of the goal tile's neighbours in <paramref name="sides"/>.</summary>
    private static bool IsGoalSide(int x, int y, int goalX, int goalY, int sides)
    {
        int dx = x - goalX;
        int dy = y - goalY;
        for (int i = 0; i < Neighbours.Length; i++)
        {
            if (Neighbours[i].Dx == dx && Neighbours[i].Dy == dy) return (sides & (1 << i)) != 0;
        }

        return false;
    }

    private static float Estimate(int x, int y, int goalX, int goalY, float slack) =>
        MathF.Max(0f, Heuristic(x, y, goalX, goalY) - slack);

    private void Visit(int node, float cost, int parent)
    {
        _stamp[node] = _currentStamp;
        _cost[node] = cost;
        _parent[node] = parent;
    }

    /// <summary>Walkable tile around an unwalkable goal, the closest to the start among the nearest ring.</summary>
    private bool TryNearestWalkable(ref int x, ref int y, int fromX, int fromY)
    {
        for (int radius = 1; radius <= 3; radius++)
        {
            int bestX = 0, bestY = 0, bestDistance = int.MaxValue;
            for (int dy = -radius; dy <= radius; dy++)
            {
                for (int dx = -radius; dx <= radius; dx++)
                {
                    if (!IsWalkable(x + dx, y + dy)) continue;
                    int distance = (x + dx - fromX) * (x + dx - fromX) + (y + dy - fromY) * (y + dy - fromY);
                    if (distance >= bestDistance) continue;
                    bestDistance = distance;
                    bestX = x + dx;
                    bestY = y + dy;
                }
            }

            if (bestDistance == int.MaxValue) continue;
            x = bestX;
            y = bestY;
            return true;
        }

        return false;
    }

    private static float Heuristic(int x, int y, int goalX, int goalY)
    {
        int dx = Math.Abs(x - goalX);
        int dy = Math.Abs(y - goalY);
        return Math.Max(dx, dy) + 0.4142f * Math.Min(dx, dy);
    }
}
