using System;
using System.Collections.Generic;

namespace Evolve.Ui.Kit;

/// <summary>A focusable element registered for one frame: ID, rectangle, owner slot (-1 = shared) and whether it can take focus.</summary>
public readonly record struct Focusable(string Id, RectF Rect, int Owner, bool Enabled);

/// <summary>
/// The focus graph (ADR-0006 §8, design-system §8): each frame the components register their focusable rectangles; a
/// d-pad move goes to the nearest geometric neighbour in that direction, wrap off. Disabled elements and other players'
/// elements are skipped; a missing ID falls back to <see cref="First"/>. Pure, so four cursors are tested without Godot.
/// </summary>
public sealed class FocusGraph
{
    private readonly List<Focusable> _items = [];

    public IReadOnlyList<Focusable> Items => _items;

    public void Clear() => _items.Clear();

    public void Add(string id, RectF rect, int owner = -1, bool enabled = true) => _items.Add(new Focusable(id, rect, owner, enabled));

    private bool Usable(Focusable f, int slot) => f.Enabled && (f.Owner < 0 || f.Owner == slot);

    public bool Has(string? id, int slot) => id != null && _items.Exists(f => f.Id == id && Usable(f, slot));

    /// <summary>The top-left-most usable element for <paramref name="slot"/> (reading order), or null.</summary>
    public string? First(int slot)
    {
        Focusable? best = null;
        foreach (Focusable f in _items)
        {
            if (!Usable(f, slot)) continue;
            if (best is not Focusable b || f.Rect.Y < b.Rect.Y - 0.5f || (MathF.Abs(f.Rect.Y - b.Rect.Y) <= 0.5f && f.Rect.X < b.Rect.X)) best = f;
        }
        return best?.Id;
    }

    /// <summary>
    /// Where a press of (<paramref name="dx"/>, <paramref name="dy"/>) from <paramref name="from"/> goes for
    /// <paramref name="slot"/>: the closest element whose centre lies that way, preferring ones in line with the current
    /// one (the cross-axis offset counts double). Stays put at an edge (wrap off). An unknown <paramref name="from"/>
    /// returns <see cref="First"/>.
    /// </summary>
    public string? Move(string? from, int dx, int dy, int slot)
    {
        int at = from == null ? -1 : _items.FindIndex(f => f.Id == from && Usable(f, slot));
        if (at < 0) return First(slot);
        if (dx == 0 && dy == 0) return from;
        RectF cur = _items[at].Rect;
        string? best = null;
        float bestScore = float.MaxValue;
        foreach (Focusable f in _items)
        {
            if (f.Id == from || !Usable(f, slot)) continue;
            float ax = f.Rect.CenterX - cur.CenterX, ay = f.Rect.CenterY - cur.CenterY;
            float along = dx != 0 ? ax * Math.Sign(dx) : ay * Math.Sign(dy);
            if (along <= 0.5f) continue;
            // Elements that overlap the current one across the move axis are "in line" and win over diagonal ones.
            bool inLine = dx != 0 ? f.Rect.Y < cur.Bottom && cur.Y < f.Rect.Bottom : f.Rect.X < cur.Right && cur.X < f.Rect.Right;
            float cross = dx != 0 ? MathF.Abs(ay) : MathF.Abs(ax);
            if (!inLine && cross > along + 0.5f) continue; // outside the 45° cone: not "that way"
            float score = along + 2f * cross + (inLine ? 0f : 100000f);
            if (score < bestScore) { bestScore = score; best = f.Id; }
        }
        return best ?? from;
    }
}

/// <summary>Per-slot focus for a screen (ADR-0006 §8 <c>FocusSet</c>): slot → focused element ID, with a fallback to the graph's first element.</summary>
public sealed class FocusSet
{
    private readonly Dictionary<int, string> _focus = [];

    public string? this[int slot]
    {
        get => _focus.TryGetValue(slot, out string? id) ? id : null;
        set { if (value == null) _focus.Remove(slot); else _focus[slot] = value; }
    }

    /// <summary>The slot's focus if the graph still has it, else the graph's first element for it (and remember that).</summary>
    public string? Resolve(FocusGraph g, int slot)
    {
        string? id = this[slot];
        if (g.Has(id, slot)) return id;
        return this[slot] = g.First(slot);
    }

    /// <summary>Apply a d-pad move for <paramref name="slot"/>; returns the new focus.</summary>
    public string? Move(FocusGraph g, int slot, int dx, int dy) => this[slot] = g.Move(Resolve(g, slot), dx, dy, slot);

    public void Clear() => _focus.Clear();
}
