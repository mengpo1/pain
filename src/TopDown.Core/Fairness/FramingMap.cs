using System.Numerics;
using TopDown.Core.Definitions;
using TopDown.Core.Geometry;
using TopDown.Core.World;

namespace TopDown.Core.Fairness;

/// <summary>
/// The visible height the framing asks for on every tile of a level. Built once from the tiles and the
/// zones written for the level, and from nothing else: no actor, door state or prop is read, so the framing
/// cannot tell where anyone is.
/// </summary>
public sealed class FramingMap
{
    private readonly float[] _raw;
    private readonly float[] _heights;

    private FramingMap(int width, int height, float tileSize, float[] raw, float[] heights)
    {
        Width = width;
        Height = height;
        TileSize = tileSize;
        _raw = raw;
        _heights = heights;
    }

    public int Width { get; }
    public int Height { get; }
    public float TileSize { get; }

    /// <summary>Height asked on a tile once wider neighbours are announced (0: nobody stands there).</summary>
    public float At(int x, int y) => InBounds(x, y) ? _heights[y * Width + x] : 0f;

    /// <summary>Height of the tile itself, before wider neighbours are announced.</summary>
    public float RawAt(int x, int y) => InBounds(x, y) ? _raw[y * Width + x] : 0f;

    /// <summary>Height asked where someone stands; 0 if the place and its neighbours are solid.</summary>
    public float At(Vector2 position)
    {
        int x = (int)MathF.Floor(position.X / TileSize), y = (int)MathF.Floor(position.Y / TileSize);
        float here = At(x, y);
        if (here > 0f) return here;
        float best = 0f;
        for (int dy = -1; dy <= 1; dy++)
            for (int dx = -1; dx <= 1; dx++)
                best = MathF.Max(best, At(x + dx, y + dy));
        return best;
    }

    private bool InBounds(int x, int y) => x >= 0 && y >= 0 && x < Width && y < Height;

    public static FramingMap Build(TileMap map, FramingSettings settings, IReadOnlyList<FramingZone>? zones)
    {
        int width = map.Width, height = map.Height;
        float[] levels = settings.Levels.Where(l => l > 0f).Order().ToArray();
        if (levels.Length == 0) levels = [400f];
        var raw = new float[width * height];
        bool Door(int x, int y) => settings.DoorsBoundRooms && map.IsJoint(x, y) && !map.Blocks(x, y, Blocking.Movement);
        bool Open(int x, int y) => !map.Blocks(x, y, Blocking.Movement) && !Door(x, y);

        // 1. The generic rule, on open tiles.
        switch (settings.GenericRule)
        {
            case GenericFraming.Room:
                MeasureRooms(map, settings, levels, raw, Open);
                break;
            case GenericFraming.Sight:
                TileMap sight = settings.DoorsBoundRooms ? WithDoorsShut(map) : map;
                for (int y = 0; y < height; y++)
                    for (int x = 0; x < width; x++)
                        if (Open(x, y)) raw[y * width + x] = SightLevel(sight, x, y, settings, levels);
                break;
            default:
                for (int y = 0; y < height; y++)
                    for (int x = 0; x < width; x++)
                        if (Open(x, y)) raw[y * width + x] = levels[0];
                break;
        }

        // 2. The zones written for the level replace it.
        foreach (FramingZone zone in zones ?? [])
        {
            if (zone.ViewHeight <= 0f) continue;
            var area = new RectF(zone.X, zone.Y, zone.Width, zone.Height);
            for (int y = 0; y < height; y++)
                for (int x = 0; x < width; x++)
                    if (Open(x, y) && area.Contains(new Vector2(x + 0.5f, y + 0.5f))) raw[y * width + x] = zone.ViewHeight;
        }

        // 3. A doorway belongs to the wider of the rooms it joins.
        for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
                if (Door(x, y)) raw[y * width + x] = MathF.Max(levels[0], Widest(raw, width, height, x, y, diagonals: false));

        // 4. Wider tiles are announced to those one walks from, one tile per pass: never through a wall.
        float[] heights = (float[])raw.Clone();
        int passes = (int)MathF.Round(MathF.Max(0f, settings.Anticipation) / map.TileSize);
        var next = new float[heights.Length];
        for (int pass = 0; pass < passes; pass++)
        {
            for (int y = 0; y < height; y++)
                for (int x = 0; x < width; x++)
                    next[y * width + x] = heights[y * width + x] > 0f ? MathF.Max(heights[y * width + x], Widest(heights, width, height, x, y, diagonals: false)) : 0f;
            (heights, next) = (next, heights);
        }

        // 5. Thin walls and windows one can stand against take the widest space they touch.
        float[] walkedRaw = (float[])raw.Clone(), walked = (float[])heights.Clone();
        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                if (Open(x, y) || Door(x, y)) continue;
                raw[y * width + x] = Widest(walkedRaw, width, height, x, y, diagonals: true);
                heights[y * width + x] = Widest(walked, width, height, x, y, diagonals: true);
            }
        }

        return new FramingMap(width, height, map.TileSize, raw, heights);
    }

    private static float Widest(float[] values, int width, int height, int x, int y, bool diagonals)
    {
        float widest = 0f;
        for (int dy = -1; dy <= 1; dy++)
        {
            for (int dx = -1; dx <= 1; dx++)
            {
                if ((dx == 0 && dy == 0) || (!diagonals && dx != 0 && dy != 0)) continue;
                if (x + dx < 0 || y + dy < 0 || x + dx >= width || y + dy >= height) continue;
                widest = MathF.Max(widest, values[(y + dy) * width + x + dx]);
            }
        }

        return widest;
    }

    /// <summary>
    /// The same tiles with every doorway walled up: rooms are measured as if their doors were shut, whatever
    /// the doors do later, so that opening one never changes the framing.
    /// </summary>
    private static TileMap WithDoorsShut(TileMap map)
    {
        var copy = new TileMap(map.Width, map.Height, map.TileSize, TileDefinition.Void);
        for (int y = 0; y < map.Height; y++)
            for (int x = 0; x < map.Width; x++)
                if (!map.IsJoint(x, y)) copy.Set(x, y, map.Get(x, y));
        return copy;
    }

    /// <summary>
    /// Room rule. Open tiles joined side by side form a room; walls, windows and (shut) doorways bound it. The
    /// room asks for the smallest level whose view, at the reference ratio, holds its bounding box.
    /// </summary>
    private static void MeasureRooms(TileMap map, FramingSettings settings, float[] levels, float[] raw, Func<int, int, bool> open)
    {
        int width = map.Width, height = map.Height;
        var seen = new bool[width * height];
        var queue = new Queue<int>();
        var room = new List<int>();
        float aspect = MathF.Max(0.5f, settings.ReferenceAspect);
        for (int start = 0; start < seen.Length; start++)
        {
            if (seen[start] || !open(start % width, start / width)) continue;
            room.Clear();
            queue.Enqueue(start);
            seen[start] = true;
            int minX = int.MaxValue, minY = int.MaxValue, maxX = int.MinValue, maxY = int.MinValue;
            while (queue.Count > 0)
            {
                int index = queue.Dequeue();
                int x = index % width, y = index / width;
                room.Add(index);
                (minX, minY, maxX, maxY) = (Math.Min(minX, x), Math.Min(minY, y), Math.Max(maxX, x), Math.Max(maxY, y));
                Visit(x - 1, y);
                Visit(x + 1, y);
                Visit(x, y - 1);
                Visit(x, y + 1);
            }

            float roomWidth = (maxX - minX + 1) * map.TileSize, roomHeight = (maxY - minY + 1) * map.TileSize;
            float needed = settings.RoomFactor * MathF.Max(roomHeight + 2f * settings.GenericMargin, (roomWidth + 2f * settings.GenericMargin) / aspect);
            float level = Smallest(levels, needed);
            foreach (int index in room) raw[index] = level;
        }

        void Visit(int x, int y)
        {
            if (x < 0 || y < 0 || x >= width || y >= height) return;
            int index = y * width + x;
            if (seen[index] || !open(x, y)) return;
            seen[index] = true;
            queue.Enqueue(index);
        }
    }

    private static float Smallest(float[] levels, float needed)
    {
        foreach (float level in levels)
            if (level >= needed) return level;
        return levels[^1];
    }

    /// <summary>
    /// Sight rule: the smallest level whose view, at the reference ratio, holds everything the walls let one
    /// see from the tile within the range; the largest level when none does.
    /// </summary>
    private static float SightLevel(TileMap map, int x, int y, FramingSettings settings, float[] levels)
    {
        Vector2 from = map.TileCenter(x, y);
        int rays = Math.Max(8, settings.GenericRays);
        float farX = 0f, farY = 0f;
        for (int i = 0; i < rays; i++)
        {
            Vector2 to = from + Geo.FromAngle(i * MathF.Tau / rays) * settings.GenericRange;
            Vector2 end = map.Raycast(from, to, Blocking.Vision, out TileHit hit) ? hit.Point : to;
            farX = MathF.Max(farX, MathF.Abs(end.X - from.X));
            farY = MathF.Max(farY, MathF.Abs(end.Y - from.Y));
        }

        float aspect = MathF.Max(0.5f, settings.ReferenceAspect);
        return Smallest(levels, MathF.Max(2f * (farY + settings.GenericMargin), 2f * (farX + settings.GenericMargin) / aspect));
    }
}
