using System;
using System.Collections.Generic;

namespace Evolve.Ui.Kit;

/// <summary>How much room a player's panel has (ui-ux §5.2): L = the 1P full screen, M = a 2P tall half, S = a 3P/4P quadrant.</summary>
public enum SizeClass { S, M, L }

/// <summary>One player's panel: its slot, rectangle and size class.</summary>
public sealed record PanelRect(int Slot, RectF Rect, SizeClass Size);

/// <summary>
/// The solver's answer for one player count: each panel, the shared strip (2P top, 4P centre) or the shared quadrant (3P
/// bottom-right), and per size class how much of the one section model fits. Card counts never change with the canvas
/// width: the extra 16:9 width widens cards (ui-ux §5.2).
/// </summary>
public sealed record QuadrantLayout(
    int Players,
    float CanvasW,
    float CanvasH,
    RectF Safe,
    IReadOnlyList<PanelRect> Panels,
    RectF? Strip,
    RectF? SharedQuadrant,
    SizeClass Size,
    int ShopCards,
    int PickCards,
    int SummaryLines,
    bool BuildColumn)
{
    /// <summary>Every rectangle the layout hands out (panels, strip, shared quadrant), for overlap and safe-area checks.</summary>
    public IEnumerable<RectF> All()
    {
        foreach (PanelRect p in Panels) yield return p.Rect;
        if (Strip is RectF s) yield return s;
        if (SharedQuadrant is RectF q) yield return q;
    }
}

/// <summary>Tunables of the solver (design px). The defaults reproduce today's break layout at 1280×800 (BreakScreen.LayoutFor).</summary>
public sealed record QuadrantRules
{
    /// <summary>The horizontal gap between two panels side by side.</summary>
    public float Gap { get; init; } = 12f;
    /// <summary>The shared strip's height at 100% text (2P top strip, 4P centre strip).</summary>
    public float StripH { get; init; } = 36f;
    /// <summary>The gap between the 2P top strip and the panels under it.</summary>
    public float StripGap2P { get; init; } = 8f;
    public int ShopCards { get; init; } = 4;
    public int PickCards { get; init; } = 3;
    /// <summary>A panel this wide (or wider) is size class L.</summary>
    public float LargeMinW { get; init; } = 1000f;
    /// <summary>A panel this tall (or taller) that isn't L is size class M.</summary>
    public float MediumMinH { get; init; } = 600f;
}

/// <summary>
/// The 1–4P quadrant solver (design-system §8): a pure function of (player count, canvas design size incl. 16:9 width,
/// safe inset, text scale) → panel rects, the shared strip or quadrant, and each panel's size class. Select keeps its 4
/// fixed columns through <see cref="Columns"/>.
/// </summary>
public static class QuadrantSolver
{
    public static readonly QuadrantRules Default = new();

    /// <summary>The safe rectangle: <paramref name="inset"/> (a fraction, e.g. 0.03 = <c>safe.menu</c>) of each side, floored to whole pixels.</summary>
    public static RectF SafeArea(float canvasW, float canvasH, float inset)
    {
        float ix = MathF.Floor(canvasW * inset), iy = MathF.Floor(canvasH * inset);
        return new RectF(ix, iy, canvasW - 2 * ix, canvasH - 2 * iy);
    }

    public static QuadrantLayout Solve(int players, float canvasW, float canvasH, float safeInset, float textScale = 1f, QuadrantRules? rules = null)
    {
        rules ??= Default;
        if (players is < 1 or > 4) throw new ArgumentOutOfRangeException(nameof(players), players, "1–4 players");
        RectF safe = SafeArea(canvasW, canvasH, safeInset);
        float strip = MathF.Round(rules.StripH * MathF.Max(1f, textScale));
        float halfW = MathF.Floor((safe.W - rules.Gap) * 0.5f);
        float rightX = safe.Right - halfW;
        var panels = new List<PanelRect>();
        RectF? stripRect = null, shared = null;
        switch (players)
        {
            case 1:
                panels.Add(new PanelRect(0, safe, SizeClass.L));
                break;
            case 2:
            {
                stripRect = new RectF(safe.X, safe.Y, safe.W, strip);
                float top = safe.Y + strip + rules.StripGap2P;
                panels.Add(new PanelRect(0, new RectF(safe.X, top, halfW, safe.Bottom - top), SizeClass.M));
                panels.Add(new PanelRect(1, new RectF(rightX, top, halfW, safe.Bottom - top), SizeClass.M));
                break;
            }
            default:
            {
                // Two rows of quadrants around a centre band: the strip at 4P, a gap at 3P (its shared info is the BR quadrant).
                float band = strip + 12f;
                float h = MathF.Floor((safe.H - band) * 0.5f);
                float bottomY = safe.Bottom - h;
                RectF[] q = [new(safe.X, safe.Y, halfW, h), new(rightX, safe.Y, halfW, h), new(safe.X, bottomY, halfW, h), new(rightX, bottomY, halfW, h)];
                for (int i = 0; i < players; i++) panels.Add(new PanelRect(i, q[i], SizeClass.S));
                float mid = safe.Y + h + (bottomY - safe.Y - h - strip) * 0.5f;
                if (players == 4) stripRect = new RectF(safe.X, mid, safe.W, strip);
                else shared = q[3];
                break;
            }
        }
        // A panel's class comes from its size (a very wide 2P half at 21:9 stays M: the class decides structure, not width).
        for (int i = 0; i < panels.Count; i++)
        {
            RectF r = panels[i].Rect;
            SizeClass c = r.W >= rules.LargeMinW ? SizeClass.L : r.H >= rules.MediumMinH ? SizeClass.M : SizeClass.S;
            panels[i] = panels[i] with { Size = c };
        }
        SizeClass size = panels[0].Size;
        return new QuadrantLayout(players, canvasW, canvasH, safe, panels, stripRect, shared, size,
            rules.ShopCards, rules.PickCards, size == SizeClass.S ? 1 : 2, size == SizeClass.L);
    }

    /// <summary>
    /// <paramref name="count"/> equal columns across <paramref name="area"/> with <paramref name="gap"/> between them
    /// (select's 4 fixed columns at every player count, ui-ux §6.2; cards in a row).
    /// </summary>
    public static RectF[] Columns(RectF area, int count, float gap)
    {
        if (count < 1) return [];
        float w = (area.W - gap * (count - 1)) / count;
        var cols = new RectF[count];
        for (int i = 0; i < count; i++) cols[i] = new RectF(area.X + i * (w + gap), area.Y, w, area.H);
        return cols;
    }
}
