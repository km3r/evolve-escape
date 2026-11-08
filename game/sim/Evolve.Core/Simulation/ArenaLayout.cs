using System;
using System.Collections.Generic;
using Evolve.Core.Content;

namespace Evolve.Core.Simulation;

/// <summary>An axis-aligned rectangle in sim units.</summary>
public readonly record struct Rect(float MinX, float MinY, float MaxX, float MaxY, bool BlocksShots)
{
    public bool Contains(float x, float y, float pad = 0f) =>
        x > MinX - pad && x < MaxX + pad && y > MinY - pad && y < MaxY + pad;
}

/// <summary>
/// The arena the world runs in: bounds, obstacles and spawn points, from an <see cref="ArenaDef"/>, or an open floor the
/// size of the max-zoom frame when the setup names no arena (fixed test scenes).
/// </summary>
public sealed class ArenaLayout
{
    private static readonly (float X, float Y)[] DefaultSpawns = [(0f, 0f), (2f, 0f), (-2f, 0f), (0f, 2f)];

    private ArenaLayout(string? id, float width, float depth, Rect[] obstacles, (float X, float Y)[] spawns)
    {
        Id = id;
        Width = width;
        Depth = depth;
        Obstacles = obstacles;
        _obs = obstacles;
        PlayerSpawns = spawns;
    }

    /// <summary>The arena's content ID, or null for the open floor.</summary>
    public string? Id { get; }
    public float Width { get; }
    public float Depth { get; }
    public float HalfWidth => Width * 0.5f;
    public float HalfDepth => Depth * 0.5f;
    public IReadOnlyList<Rect> Obstacles { get; }

    /// <summary>The same obstacles as an array: the per-shot checks loop it without allocating (perf review).</summary>
    private readonly Rect[] _obs;
    public IReadOnlyList<(float X, float Y)> PlayerSpawns { get; }

    private readonly List<Rect> _doors = [];

    /// <summary>
    /// Closed force-field doors (M3: the Lockdown AI): they block bodies (movement, pathing) like walls, but never shots
    /// (they're not in <see cref="StopsShot"/> or <see cref="ShotClear"/>). The world sets them; doors are never cover.
    /// </summary>
    public IReadOnlyList<Rect> Doors => _doors;

    internal void SetDoors(IEnumerable<Rect> doors)
    {
        _doors.Clear();
        foreach (Rect d in doors) _doors.Add(d with { BlocksShots = false });
    }

    public static ArenaLayout From(ArenaDef def)
    {
        var obstacles = new Rect[def.Obstacles.Length];
        for (int i = 0; i < obstacles.Length; i++)
        {
            ArenaObstacleDef o = def.Obstacles[i];
            obstacles[i] = new Rect(o.X - o.Width / 2f, o.Y - o.Depth / 2f, o.X + o.Width / 2f, o.Y + o.Depth / 2f, o.BlocksShots);
        }
        var spawns = new (float, float)[def.PlayerSpawns.Length];
        for (int i = 0; i < spawns.Length; i++) spawns[i] = (def.PlayerSpawns[i].X, def.PlayerSpawns[i].Y);
        return new ArenaLayout(def.Id, def.Width, def.Depth, obstacles, spawns);
    }

    /// <summary>No arena: an open floor exactly the size of the max-zoom frame.</summary>
    public static ArenaLayout OpenFloor(CameraRules camera) =>
        new(null, camera.GroundWidth(camera.Def.MaxSize), camera.GroundDepth(camera.Def.MaxSize), [], DefaultSpawns);

    public (float X, float Y) PlayerSpawn(int slot)
    {
        (float x, float y) = PlayerSpawns[slot % PlayerSpawns.Count];
        float shift = slot / PlayerSpawns.Count * 1.5f; // more players than spawns: step aside
        return (x + shift, y);
    }

    public bool InBounds(float x, float y, float pad = 0f) =>
        x >= -HalfWidth + pad && x <= HalfWidth - pad && y >= -HalfDepth + pad && y <= HalfDepth - pad;

    /// <summary>True if a point is inside any obstacle (grown by <paramref name="pad"/>).</summary>
    public bool Blocked(float x, float y, float pad = 0f)
    {
        foreach (Rect r in _obs)
            if (r.Contains(x, y, pad)) return true;
        foreach (Rect r in _doors)
            if (r.Contains(x, y, pad)) return true;
        return false;
    }

    /// <summary>True if a point is inside a wall that stops projectiles, or outside the arena.</summary>
    public bool StopsShot(float x, float y)
    {
        if (!InBounds(x, y)) return true;
        foreach (Rect r in _obs)
            if (r.BlocksShots && r.Contains(x, y)) return true;
        return false;
    }

    /// <summary>True if a straight shot from (x0, y0) to (x1, y1) crosses no wall that stops projectiles.</summary>
    public bool ShotClear(float x0, float y0, float x1, float y1)
    {
        float dx = x1 - x0, dy = y1 - y0;
        foreach (Rect r in _obs)
        {
            if (!r.BlocksShots) continue;
            // Slab test of the segment against the rectangle.
            float t0 = 0f, t1 = 1f;
            if (!Clip(-dx, x0 - r.MinX, ref t0, ref t1) || !Clip(dx, r.MaxX - x0, ref t0, ref t1) ||
                !Clip(-dy, y0 - r.MinY, ref t0, ref t1) || !Clip(dy, r.MaxY - y0, ref t0, ref t1)) continue;
            return false;
        }
        return true;

        static bool Clip(float p, float q, ref float t0, ref float t1)
        {
            if (p == 0f) return q >= 0f;
            float t = q / p;
            if (p < 0f)
            {
                if (t > t1) return false;
                if (t > t0) t0 = t;
            }
            else
            {
                if (t < t0) return false;
                if (t < t1) t1 = t;
            }
            return true;
        }
    }

    /// <summary>Push a circle out of every obstacle and back inside the bounds. Moving into a wall slides along it.</summary>
    public (float X, float Y) Resolve(float x, float y, float radius)
    {
        for (int pass = 0; pass < 2; pass++)
            for (int k = 0; k < Obstacles.Count + _doors.Count; k++)
            {
                Rect r = k < Obstacles.Count ? Obstacles[k] : _doors[k - Obstacles.Count];
                float cx = Math.Clamp(x, r.MinX, r.MaxX), cy = Math.Clamp(y, r.MinY, r.MaxY);
                float dx = x - cx, dy = y - cy, d2 = dx * dx + dy * dy;
                if (d2 >= radius * radius) continue;
                if (d2 > 1e-10f)
                {
                    float d = MathF.Sqrt(d2), push = radius - d;
                    x += dx / d * push;
                    y += dy / d * push;
                }
                else
                {
                    // Centre inside the block: leave by the shortest side.
                    float left = x - r.MinX, right = r.MaxX - x, down = y - r.MinY, up = r.MaxY - y;
                    float min = MathF.Min(MathF.Min(left, right), MathF.Min(down, up));
                    if (min == left) x = r.MinX - radius;
                    else if (min == right) x = r.MaxX + radius;
                    else if (min == down) y = r.MinY - radius;
                    else y = r.MaxY + radius;
                }
            }
        return (Math.Clamp(x, -HalfWidth + radius, HalfWidth - radius), Math.Clamp(y, -HalfDepth + radius, HalfDepth - radius));
    }
}
