using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Evolve.Client.Ui;

/// <summary>
/// The text-fit probe (M4 Issue 9 AC "every screen still fits", QA G14): while <see cref="Ui.Probe"/> is set, every text
/// drawn through <see cref="Ui.Text"/> and every opaque box is recorded, in design pixels. After a frame,
/// <see cref="Issues"/> reports text that runs off its screen, visible text that overlaps other text (text hidden by a
/// later opaque box, e.g. under a modal, doesn't count), text below the 20 px floor (N1 Issue 20), and numbers that had to be trimmed (numbers, prices and costs are
/// never truncated, ui-ux §20.7.4). Self-test only.
/// </summary>
public sealed class FitProbe
{
    private readonly record struct Entry(ulong Canvas, Rect2 R, string S, bool Trimmed, Vector2 Bounds, int Order, int Px);

    private readonly List<Entry> _texts = [];
    private readonly List<(ulong Canvas, Rect2 R, int Order)> _covers = [];
    private int _order;

    /// <summary>Texts recorded since <see cref="Clear"/>.</summary>
    public int Count => _texts.Count;

    public void Clear()
    {
        _texts.Clear();
        _covers.Clear();
        _order = 0;
    }

    /// <summary>Whether any recorded text (or glyph name) contains <paramref name="s"/>, in any case.</summary>
    public bool Shows(string s) => _texts.Any(t => t.S.Contains(s, StringComparison.OrdinalIgnoreCase));

    private static Vector2 BoundsOf(CanvasItem c) => c is UiCanvas u && !u.Center ? u.DesignSize : new Vector2(Ui.W, Ui.H);

    /// <summary>Record a text box; <paramref name="px"/> is its pixel size (0 for glyphs and the letters inside them, which the floor doesn't cover).</summary>
    public void Text(CanvasItem c, Rect2 r, string s, bool trimmed, int px = 0) => _texts.Add(new Entry(c.GetInstanceId(), r, s, trimmed, BoundsOf(c), _order++, px));

    public void Cover(CanvasItem c, Rect2 r) => _covers.Add((c.GetInstanceId(), r, _order++));

    /// <summary>The glyph body of a text box (the line box minus most of the ascender/descender room), for overlap tests.</summary>
    private static Rect2 Body(Rect2 r) => new(r.Position.X + 1, r.Position.Y + r.Size.Y * 0.22f, MathF.Max(0, r.Size.X - 2), r.Size.Y * 0.58f);

    private static float Area(Rect2 r) => MathF.Max(0, r.Size.X) * MathF.Max(0, r.Size.Y);

    private static bool IsNumber(string s) => s.Any(char.IsDigit) && !s.Any(char.IsLetter);

    /// <summary>
    /// Visible text cut short with "…" (by <see cref="Ui.Text"/>, <see cref="Ui.Layout"/> or <see cref="Ui.Wrap"/>); the self-test fails on any
    /// (playtest 2026-11-16 F5: labels and descriptions must not end in "…").
    /// </summary>
    public IEnumerable<string> Trimmed() =>
        _texts.Where(t => (t.Trimmed || t.S.EndsWith('…')) && !_covers.Any(cv => cv.Canvas == t.Canvas && cv.Order > t.Order
                     && Area(cv.R.Intersection(Body(t.R))) >= 0.5f * Area(Body(t.R)))).Select(t => t.S);

    /// <summary>What doesn't fit on <paramref name="screen"/> (one line per problem; empty = it fits).</summary>
    public List<string> Issues(string screen)
    {
        var issues = new List<string>();
        var visible = new List<Entry>();
        foreach (Entry t in _texts)
        {
            Rect2 b = Body(t.R);
            bool hidden = _covers.Any(cv => cv.Canvas == t.Canvas && cv.Order > t.Order && Area(cv.R.Intersection(b)) >= 0.5f * Area(b));
            if (hidden) continue;
            visible.Add(t);
            if (t.R.Position.X < -2 || t.R.End.X > t.Bounds.X + 2 || t.R.Position.Y < -2 || t.R.End.Y > t.Bounds.Y + 2)
                issues.Add($"{screen}: '{t.S}' runs off the screen ({t.R.Position.X:0},{t.R.Position.Y:0} {t.R.Size.X:0}×{t.R.Size.Y:0})");
            if (t.Trimmed && IsNumber(t.S)) issues.Add($"{screen}: number trimmed '{t.S}'");
            if (t.Px > 0 && t.Px < Ui.MinPx) issues.Add($"{screen}: '{t.S}' is {t.Px} px, below the {Ui.MinPx} px floor (design-system §3.1)");
        }
        for (int i = 0; i < visible.Count; i++)
            for (int j = i + 1; j < visible.Count; j++)
            {
                if (visible[i].Canvas != visible[j].Canvas) continue;
                Rect2 a = Body(visible[i].R), b = Body(visible[j].R);
                Rect2 x = a.Intersection(b);
                if (x.Size.X > 2f && x.Size.Y > 2f)
                    issues.Add($"{screen}: '{visible[i].S}' overlaps '{visible[j].S}'");
            }
        return issues;
    }
}
