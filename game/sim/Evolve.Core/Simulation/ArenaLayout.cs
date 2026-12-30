using System.Linq;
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

    /// <summary><see cref="ArenaObstacleDef.Look"/> of each of <see cref="Obstacles"/>, in the same order (the client draws them).</summary>
    public IReadOnlyList<string> Looks { get; private set; } = [];

    /// <summary>The same obstacles as an array: the per-shot checks loop it without allocating (perf review).</summary>
    private readonly Rect[] _obs;
    public IReadOnlyList<(float X, float Y)> PlayerSpawns { get; }

    /// <summary>The sides <see cref="ArenaDef.OpenEdges"/> names.</summary>
    public static readonly string[] Sides = ["north", "east", "south", "west"];
    private int _open; // bit = index in Sides

    /// <summary>True when some side of this arena is open (<see cref="ArenaDef.OpenEdges"/>).</summary>
    public bool HasOpenEdge => _open != 0;

    /// <summary>True for a body (<paramref name="r"/> = its radius) pushed against an open side's rail or a gap's: it tips over.</summary>
    public bool OverTheEdge(float x, float y, float r)
    {
        if (_open == 0) return false;
        if ((_open & 1) != 0 && y > HalfDepth - r || (_open & 2) != 0 && x > HalfWidth - r || (_open & 4) != 0 && y < r - HalfDepth || (_open & 8) != 0 && x < r - HalfWidth) return true;
        for (int i = 0; i < _obs.Length; i++) if (Looks[i] == GapLook && _obs[i].Contains(x, y, r)) return true;
        return false;
    }

    /// <summary><see cref="ArenaObstacleDef.Look"/> of a piece with no floor.</summary>
    public const string GapLook = "gap";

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
        var obstacles = new List<Rect>();
        var breakables = new List<(Rect Rect, float Hp)>();
        var looks = new List<string>();
        foreach (ArenaObstacleDef o in def.Obstacles)
        {
            var r = new Rect(o.X - o.Width / 2f, o.Y - o.Depth / 2f, o.X + o.Width / 2f, o.Y + o.Depth / 2f, o.BlocksShots);
            if (o.Hp > 0f) breakables.Add((r, o.Hp));
            else { obstacles.Add(r); looks.Add(o.Look); }
        }
        var spawns = new (float, float)[def.PlayerSpawns.Length];
        for (int i = 0; i < spawns.Length; i++) spawns[i] = (def.PlayerSpawns[i].X, def.PlayerSpawns[i].Y);
        var layout = new ArenaLayout(def.Id, def.Width, def.Depth, [.. obstacles], spawns);
        layout.Looks = looks;
        foreach (string side in def.OpenEdges) layout._open |= 1 << Array.IndexOf(Sides, side);
        layout._breakRects = [.. breakables.Select(b => b.Rect)];
        layout._breakMax = [.. breakables.Select(b => b.Hp)];
        layout._breakHp = [.. layout._breakMax];
        return layout;
    }

    // ---------------------------------------------------------------- breakable cover (M3: warden-unit.md pillars, freight-dock crates)
    private Rect[] _breakRects = [];
    private float[] _breakMax = [], _breakHp = [];

    /// <summary>Breakable cover pieces (up or broken). While up they block bodies, pathing (as dynamic cells) and shots.</summary>
    public int BreakableCount => _breakRects.Length;
    public Rect Breakable(int i) => _breakRects[i];
    public bool BreakableUp(int i) => _breakHp[i] > 0f;
    public float BreakableHp(int i) => _breakHp[i];

    /// <summary>Every piece back to full HP (a new wave).</summary>
    internal void RestoreBreakables() => Array.Copy(_breakMax, _breakHp, _breakMax.Length);

    /// <summary>The up piece containing a point (grown by <paramref name="pad"/>), or −1.</summary>
    internal int BreakableAt(float x, float y, float pad = 0f)
    {
        for (int i = 0; i < _breakRects.Length; i++)
            if (_breakHp[i] > 0f && _breakRects[i].Contains(x, y, pad)) return i;
        return -1;
    }

    /// <summary>Damage a piece; true if this broke it.</summary>
    internal bool DamageBreakable(int i, float damage)
    {
        if (_breakHp[i] <= 0f) return false;
        _breakHp[i] = MathF.Max(0f, _breakHp[i] - damage);
        return _breakHp[i] <= 0f;
    }

    /// <summary>Permanent obstacles only (the flow field's fixed cells; breakables and doors are dynamic cells).</summary>
    internal bool BlockedStatic(float x, float y, float pad)
    {
        foreach (Rect r in _obs)
            if (r.Contains(x, y, pad)) return true;
        return false;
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
        return BreakableAt(x, y, pad) >= 0;
    }

    /// <summary>True if a point is inside a wall that stops projectiles, or outside the arena.</summary>
    public bool StopsShot(float x, float y)
    {
        if (!InBounds(x, y)) return true;
        foreach (Rect r in _obs)
            if (r.BlocksShots && r.Contains(x, y)) return true;
        int b = BreakableAt(x, y);
        return b >= 0 && _breakRects[b].BlocksShots;
    }

    /// <summary>True if a straight shot from (x0, y0) to (x1, y1) crosses no wall that stops projectiles.</summary>
    public bool ShotClear(float x0, float y0, float x1, float y1)
    {
        float dx = x1 - x0, dy = y1 - y0;
        for (int k = 0; k < _obs.Length + _breakRects.Length; k++)
        {
            bool cover = k >= _obs.Length;
            Rect r = cover ? _breakRects[k - _obs.Length] : _obs[k];
            if (!r.BlocksShots || (cover && _breakHp[k - _obs.Length] <= 0f)) continue;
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
        // From outside the arena (a spawn's jitter) a corner block would push further out, and the clamp below back into it.
        x = Math.Clamp(x, -HalfWidth, HalfWidth);
        y = Math.Clamp(y, -HalfDepth, HalfDepth);
        for (int pass = 0; pass < 2; pass++)
            for (int k = 0; k < Obstacles.Count + _doors.Count + _breakRects.Length; k++)
            {
                if (k >= Obstacles.Count + _doors.Count && _breakHp[k - Obstacles.Count - _doors.Count] <= 0f) continue; // broken cover
                Rect r = k < Obstacles.Count ? Obstacles[k] : k < Obstacles.Count + _doors.Count ? _doors[k - Obstacles.Count] : _breakRects[k - Obstacles.Count - _doors.Count];
                float cx = Math.Clamp(x, r.MinX, r.MaxX), cy = Math.Clamp(y, r.MinY, r.MaxY);
                float dx = x - cx, dy = y - cy, d2 = dx * dx + dy * dy;
                if (d2 >= radius * radius) continue;
                if (d2 > 1e-10f)
                {
                    float d = SimMath.Sqrt(d2), push = radius - d;
                    x += dx / d * push;
                    y += dy / d * push;
                }
                else
                {
                    // Centre inside the block: leave by the shortest side that has room for it inside the arena. A block in a
                    // corner has two sides that lead out through the arena's wall, which would put it straight back inside.
                    float room = 2f * radius;
                    float left = r.MinX - room < -HalfWidth ? float.MaxValue : x - r.MinX, right = r.MaxX + room > HalfWidth ? float.MaxValue : r.MaxX - x;
                    float down = r.MinY - room < -HalfDepth ? float.MaxValue : y - r.MinY, up = r.MaxY + room > HalfDepth ? float.MaxValue : r.MaxY - y;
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
