using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Evolve.Client.Ui.Kit;

// The Breakdown's parts (mockups.md §5.2: a character sheet, not a list): Medallion, StatTile + SourceBar, SlotCard,
// BodyFigure, BuildChip and DetailPanel. All of them take a LinkState, so one focus can light up whatever feeds it.

/// <summary>What the sheet's focus does to a part: nothing is linked · this is the focus · linked to the focus · not linked while something else is.</summary>
public enum LinkState { None, Focus, Linked, Dim }

/// <summary>A source's fill: what you started with (outline) · your stat picks (solid) · things on the page (striped) · only sometimes (dashed).</summary>
public enum SourceFill { Outline, Solid, Striped, Dashed }

/// <summary>One piece of a <see cref="Kit.SourceBar"/>. <c>Lit</c>: its source is the focus or linked (a linked stat shows which piece is meant).</summary>
public readonly record struct SourcePiece(float Size, SourceFill Fill, bool Lit = true);

/// <summary>A body part of <see cref="Kit.BodyFigure"/>: has an implant or not, and its link state.</summary>
public readonly record struct BodyPart(bool Filled, LinkState Link = LinkState.None);

public static partial class Kit
{
    /// <summary>Text on a linkable part: <paramref name="on"/>, or text.2 while something else is lit.</summary>
    public static Color LinkText(LinkState l, Color? on = null) => l == LinkState.Dim ? Ui.Txt2 : on ?? Ui.Txt;

    /// <summary>An icon or shape on a linkable part: text.1, or text.off while something else is lit.</summary>
    public static Color LinkIcon(LinkState l) => l == LinkState.Dim ? Ui.Off : Ui.Txt;

    /// <summary>
    /// The plate of a linkable part. Focus = the 3 px white frame. Linked = a raised fill, a 2 px text.1 frame and a dot on
    /// the top edge (a shape, so greyscale and a glance both tell it from the focus). Dim = the idle line, darker fill.
    /// </summary>
    public static void LinkPlate(CanvasItem c, Rect2 r, LinkState l, int radius)
    {
        Color fill = l switch { LinkState.Focus or LinkState.Linked => Ui.ButtonBg, LinkState.Dim => Ui.Surface0, _ => Ui.Tile };
        Ui.Box(c, r, fill, l switch { LinkState.Focus => Ui.Focus, LinkState.Linked => Ui.Txt, _ => Ui.LineIdle }, l switch { LinkState.Focus => FocusW, LinkState.Linked => FrameW, _ => Hair }, radius);
        if (l == LinkState.Linked) LinkDot(c, new Vector2(r.End.X - MathF.Max(16, radius), r.Position.Y + 1)); // right of centre: clear of rings and names
    }

    /// <summary>The "linked" mark: a filled 10 px dot with a dark rim.</summary>
    public static void LinkDot(CanvasItem c, Vector2 m)
    {
        c.DrawCircle(m, 8, Ui.ModalBg with { A = 1f }, true, -1, true);
        c.DrawCircle(m, 5, Ui.Txt, true, -1, true);
    }

    private static void DashedBox(CanvasItem c, Rect2 r, Color col, float w = 1.5f)
    {
        Vector2 a = r.Position, b = new(r.End.X, r.Position.Y), d = new(r.Position.X, r.End.Y), e = r.End;
        foreach ((Vector2 from, Vector2 to) in new[] { (a, b), (b, e), (e, d), (d, a) }) c.DrawDashedLine(from, to, col, w, 6f);
    }

    /// <summary>A strain's ring and glyph in one colour (round 3: strains are rings, never element colours).</summary>
    public static void StrainRing(CanvasItem c, Vector2 pos, float s, string glyph, Color col)
    {
        c.DrawArc(pos + new Vector2(s, s) * 0.5f, s * 0.5f - 1f, 0, Mathf.Tau, 32, col, MathF.Max(1.5f, s * 0.08f), true);
        if (glyph.Length > 0) Ui.Draw(c, glyph, pos + new Vector2(s, s) * 0.2f, s * 0.6f, col);
    }

    // ------------------------------------------------------------------ SlotCard

    /// <summary>
    /// An implant beside the figure: its strain ring over its name (<paramref name="beside"/>: ring left of the name, the
    /// quadrant size). Empty = a dashed card without words; the body part it points at says which slot it is.
    /// </summary>
    public static void SlotCard(CanvasItem c, Rect2 r, string name, string strainGlyph, LinkState l, bool beside)
    {
        if (name.Length == 0)
        {
            if (l == LinkState.Focus) LinkPlate(c, r, l, RSm);
            DashedBox(c, l == LinkState.Focus ? r.Grow(-6) : r, l == LinkState.Dim ? Ui.LineIdle : Ui.Off);
            return;
        }
        LinkPlate(c, r, l, RSm);
        if (beside)
        {
            StrainRing(c, new Vector2(r.Position.X + S2, r.Position.Y + (r.Size.Y - IconCard) / 2), IconCard, strainGlyph, LinkIcon(l));
            float nx = r.Position.X + S2 + IconCard + S2;
            Ui.TextMid(c, new Vector2(nx, r.Position.Y), r.Size.Y, name, TMin, LinkText(l), Ui.Bold, r.End.X - S1 - nx);
            return;
        }
        float h = IconCard + 2 + Line(TMin), y = r.Position.Y + (r.Size.Y - h) / 2;
        StrainRing(c, new Vector2(r.Position.X + (r.Size.X - IconCard) / 2, y), IconCard, strainGlyph, LinkIcon(l));
        Ui.Text(c, new Vector2(r.Position.X + S1, y + IconCard + 2), name, TMin, LinkText(l), Ui.Bold, r.Size.X - 2 * S1, HorizontalAlignment.Center);
    }

    // ------------------------------------------------------------------ BodyFigure

    /// <summary>Where a slot's line ends on the figure, as a share of its box (head, arms: the left one, torso, legs: the left one).</summary>
    public static readonly Vector2 HeadAt = new(0.5f, 0.11f), ArmAt = new(0.12f, 0.40f), TorsoAt = new(0.5f, 0.40f), LegAt = new(0.36f, 0.78f);

    /// <summary>
    /// The test subject from the front (0.55 wide × 1 high): a part with an implant is solid, an empty one dashed. While
    /// something is lit, linked parts stay text.1 and the others step back.
    /// </summary>
    public static void BodyFigure(CanvasItem c, Rect2 f, BodyPart head, BodyPart arms, BodyPart torso, BodyPart legs)
    {
        float w = f.Size.X, h = f.Size.Y;
        Vector2 P(float x, float y) => f.Position + new Vector2(x * w, y * h);
        void Part(Vector2[] pts, BodyPart p)
        {
            Vector2[] loop = [.. pts, pts[0]];
            if (p.Filled)
            {
                Color col = p.Link == LinkState.Dim ? Ui.LineOff : Ui.Txt;
                c.DrawColoredPolygon(pts, col);
                c.DrawPolyline(loop, col, 1.5f, true);
                return;
            }
            c.DrawColoredPolygon(pts, Ui.Surface0);
            Color line = p.Link is LinkState.Focus or LinkState.Linked ? Ui.Txt : p.Link == LinkState.Dim ? Ui.LineOff : Ui.Txt2;
            // Dashes along the outline: every other stretch of equal length.
            float dash = MathF.Max(4f, h * 0.022f), at = 0;
            for (int i = 0; i + 1 < loop.Length; i++)
            {
                Vector2 a = loop[i], b = loop[i + 1];
                float len = a.DistanceTo(b), t = 0;
                while (t < len)
                {
                    float step = MathF.Min(dash - at % dash, len - t);
                    if ((int)((at + 0.01f) / dash) % 2 == 0) c.DrawLine(a.Lerp(b, t / len), a.Lerp(b, (t + step) / len), line, 1.5f, true);
                    t += MathF.Max(step, 0.05f);
                    at += MathF.Max(step, 0.05f);
                }
            }
        }
        // Round limbs: a capsule from a to b whose ends have their own radii.
        Vector2[] Limb(Vector2 a, Vector2 b, float ra, float rb)
        {
            float dir = (b - a).Angle();
            var pts = new List<Vector2>();
            for (int i = 0; i <= 10; i++) pts.Add(a + Vector2.FromAngle(dir + Mathf.Pi / 2 + i * Mathf.Pi / 10) * ra);
            for (int i = 0; i <= 10; i++) pts.Add(b + Vector2.FromAngle(dir - Mathf.Pi / 2 + i * Mathf.Pi / 10) * rb);
            return [.. pts];
        }
        float u = h / 100f;
        // Two arms and two legs per slot; gaps between the parts keep them apart when they are all solid.
        foreach (int side in new[] { -1, 1 })
        {
            float X(float dx) => 0.5f + side * dx;
            Part(Limb(P(X(0.335f), 0.245f), P(X(0.43f), 0.55f), 4.6f * u, 3.4f * u), arms);
            Part(Limb(P(X(0.125f), 0.615f), P(X(0.16f), 0.95f), 5.6f * u, 4.2f * u), legs);
        }
        // Torso: broad shoulders to a narrower waist, corners cut.
        Part([P(0.29f, 0.195f), P(0.71f, 0.195f), P(0.745f, 0.235f), P(0.70f, 0.42f), P(0.69f, 0.525f), P(0.66f, 0.545f), P(0.34f, 0.545f), P(0.31f, 0.525f), P(0.30f, 0.42f), P(0.255f, 0.235f)], torso);
        var skull = new Vector2[24];
        for (int i = 0; i < 24; i++) skull[i] = P(0.5f, 0.09f) + new Vector2(MathF.Cos(i * Mathf.Tau / 24) * 7.2f * u, MathF.Sin(i * Mathf.Tau / 24) * 8.4f * u);
        Part(skull, head);
    }

    /// <summary>A slot card's line to its body part: a dark casing (it crosses the figure), the line, and a dot on the part.</summary>
    public static void SlotLine(CanvasItem c, Vector2 card, Vector2 part, LinkState l)
    {
        Color col = l switch { LinkState.Dim => Ui.LineOff, LinkState.None => Ui.Txt2, _ => Ui.Txt }, dark = Ui.ModalBg with { A = 1f };
        float w = l is LinkState.Focus or LinkState.Linked ? 3f : 2f;
        // Level with the part it's one straight line; otherwise it leaves the card level and bends once.
        Vector2 bend = new(card.X + MathF.Sign(part.X - card.X) * MathF.Min(14, MathF.Abs(part.X - card.X) * 0.4f), card.Y);
        Vector2[] pts = MathF.Abs(part.Y - card.Y) < 1.5f ? [card, part] : [card, bend, part];
        for (int i = 0; i + 1 < pts.Length; i++) c.DrawLine(pts[i], pts[i + 1], dark, w + 4, true);
        c.DrawCircle(part, 8, dark, true, -1, true);
        for (int i = 0; i + 1 < pts.Length; i++) c.DrawLine(pts[i], pts[i + 1], col, w, true);
        c.DrawCircle(part, 5, col, true, -1, true);
    }

    // ------------------------------------------------------------------ Medallion

    /// <summary>
    /// A strain: its glyph inside a ring cut into one segment per piece of its largest set, thick for the pieces you have and
    /// a thin outline for the missing ones. A set that's on fills the disc and adds a ★. Linked = an outer ring + dot.
    /// </summary>
    public static void Medallion(CanvasItem c, Vector2 m, float d, string glyph, int have, int of, bool setOn, LinkState l)
    {
        float band = MathF.Max(5f, d * 0.105f), r = d / 2 - band / 2 - 1;
        Color on = LinkIcon(l), off = l == LinkState.Dim ? Ui.LineOff : Ui.Txt2;
        if (l == LinkState.Focus) Ui.Box(c, new Rect2(m - new Vector2(d, d) / 2, new Vector2(d, d)).Grow(4), Ui.ButtonBg, Ui.Focus, FocusW, RLg);
        if (l == LinkState.Linked)
        {
            c.DrawArc(m, d / 2 + 4, 0, Mathf.Tau, 48, Ui.Txt, FrameW, true);
            LinkDot(c, m - new Vector2(0, d / 2 + 4));
        }
        if (setOn) c.DrawCircle(m, r - band / 2 - 2, l == LinkState.Dim ? Ui.Tile : Ui.LineOff, true, -1, true);
        float cut = 0.16f, step = Mathf.Tau / Math.Max(1, of);
        for (int i = 0; i < of; i++)
        {
            float a = -Mathf.Pi / 2 + i * step + cut / 2, b = a + step - cut;
            if (i < have) { c.DrawArc(m, r, a, b, 24, on, band, true); continue; }
            float ri = r - band / 2 + 0.75f, ro = r + band / 2 - 0.75f;
            c.DrawArc(m, ri, a, b, 24, off, 1.5f, true);
            c.DrawArc(m, ro, a, b, 24, off, 1.5f, true);
            foreach (float e in new[] { a, b }) c.DrawLine(m + Vector2.FromAngle(e) * ri, m + Vector2.FromAngle(e) * ro, off, 1.5f, true);
        }
        float g = d * 0.5f;
        if (glyph.Length > 0) Ui.Draw(c, glyph, m - new Vector2(g, g) / 2, g, on);
        if (!setOn) return;
        float s = MathF.Min(IconMin, d * 0.4f);
        Vector2 at = m + new Vector2(d * 0.40f, -d * 0.36f);
        c.DrawCircle(at, s * 0.62f, l == LinkState.Focus ? Ui.ButtonBg : Ui.ModalBg with { A = 1f }, true, -1, true);
        Ui.Draw(c, G.Star, at - new Vector2(s, s) / 2, s, on);
    }

    // ------------------------------------------------------------------ Tile, linkable

    /// <summary>
    /// A weapon on the sheet: mode, short name, element, and its tier as pips instead of words (Evolved: a badge beside the
    /// name and the double frame). <paramref name="oneRow"/>: the pips sit on the name's line, for a quadrant.
    /// </summary>
    public static void Tile(CanvasItem c, Rect2 r, LinkState l, string name, CardKind mode, int tier, bool evolved, string? element, bool filled, bool oneRow)
    {
        LinkPlate(c, r, l, RSm);
        if (evolved) Ui.Frame(c, r.Grow(-4), l == LinkState.Dim ? Ui.LineOff : Ui.Txt2, 1, RSm);
        const float pip = 12, pg = 4;
        float pad = S3, x = r.Position.X + pad, end = r.End.X - pad, pw = tier * (pip + pg) - pg;
        int size = oneRow || r.Size.Y >= Line(TLabel) + pip + S4 ? TLabel : TMin; // a short tile (130%) keeps both rows with a smaller name
        float h1 = Line(size), top = oneRow ? r.Position.Y + (r.Size.Y - h1) / 2 : r.Position.Y + (r.Size.Y - h1 - 2 - pip) / 2;
        Ui.Draw(c, KindGlyph(mode), new Vector2(x, top + (h1 - IconMin) / 2), IconMin, l == LinkState.Dim ? Ui.Off : Ui.Txt2);
        float nx = x + IconMin + S2;
        if (element != null)
        {
            var at = new Vector2(end - IconMin, top + (h1 - IconMin) / 2);
            Ui.Element(c, element, at, IconMin, filled);
            if (l == LinkState.Dim) c.DrawColoredPolygon(Ui.Hex(at - new Vector2(1, 1), IconMin + 2), Ui.Surface0 with { A = 0.5f });
            end -= IconMin + S2;
        }
        if (evolved) { Ui.Draw(c, G.Evolved, new Vector2(end - IconMin, top + (h1 - IconMin) / 2), IconMin, LinkIcon(l)); end -= IconMin + S2; }
        float px = oneRow ? end - pw : nx, py = oneRow ? r.Position.Y + r.Size.Y / 2 : top + h1 + 2 + pip / 2;
        Ui.Text(c, new Vector2(nx, top), name, size, LinkText(l), Ui.Bold, (oneRow ? px - S2 : end) - nx);
        for (int i = 0; i < tier; i++) c.DrawRect(new Rect2(px + i * (pip + pg), py - pip / 2, pip, pip), l == LinkState.Dim ? Ui.Off : Ui.Txt2);
    }

    // ------------------------------------------------------------------ StatTile + SourceBar

    /// <summary>The least height of a <see cref="StatTile"/> (<paramref name="wide"/>: the value and the bar share a line).</summary>
    public static float StatTileMin(bool wide) => wide ? Line(TMin) + Line(TLabel) + S2 : Line(TMin) + Line(TNum) + BarH + S1;

    private const float BarH = 12;

    /// <summary>A stat that changed: its name, its value (▼ = something is lowering it) and, under it, what the value is made of.</summary>
    public static void StatTile(CanvasItem c, Rect2 r, string name, string value, bool lowered, IReadOnlyList<SourcePiece> pieces, LinkState l, bool wide = false)
    {
        LinkPlate(c, r, l, RSm);
        float x = r.Position.X + S2, w = r.Size.X - 2 * S2, y = r.Position.Y + MathF.Max(1, (r.Size.Y - StatTileMin(wide)) / 2);
        Ui.Text(c, new Vector2(x, y), name, TMin, l is LinkState.Focus or LinkState.Linked ? Ui.Txt : Ui.Txt2, null, w);
        y += Line(TMin);
        int size = wide ? TLabel : TNum;
        float vw = Ui.Text(c, new Vector2(x, y), value, size, LinkText(l), Ui.Bold);
        if (lowered) { Down(c, new Vector2(x + vw + S2, y + Line(size) / 2), LinkIcon(l)); vw += S2 + 16; }
        if (!wide) { SourceBar(c, new Rect2(x, y + Line(size) - 1, w, BarH), pieces, l); return; }
        float bx = x + MathF.Max(vw, Ui.Width("+30%", size, Ui.Bold)) + S2;
        SourceBar(c, new Rect2(bx, y + (Line(size) - BarH) / 2, r.End.X - S2 - bx, BarH), pieces, l);
    }

    /// <summary>▼, 16 px wide.</summary>
    private static void Down(CanvasItem c, Vector2 left, Color col) => c.DrawColoredPolygon([left + new Vector2(0, -6), left + new Vector2(16, -6), left + new Vector2(8, 7)], col);

    /// <summary>What a value is made of: pieces sized by amount (at least 12 px, 3 px apart), told apart by fill, not colour.</summary>
    public static void SourceBar(CanvasItem c, Rect2 r, IReadOnlyList<SourcePiece> pieces, LinkState l)
    {
        if (pieces.Count == 0) return;
        const float gap = 3, least = 12;
        float room = r.Size.X - gap * (pieces.Count - 1), sum = pieces.Sum(p => p.Size), extra = MathF.Max(0, room - least * pieces.Count), x = r.Position.X;
        foreach (SourcePiece p in pieces)
        {
            var b = new Rect2(x, r.Position.Y, least + extra * (sum > 0 ? p.Size / sum : 0), r.Size.Y);
            Color col = l == LinkState.Dim || !p.Lit ? Ui.Off : Ui.Txt;
            switch (p.Fill)
            {
                case SourceFill.Solid: c.DrawRect(b, col); break;
                case SourceFill.Dashed: DashedBox(c, b.Grow(-0.75f), col); break;
                case SourceFill.Striped:
                    for (float s = b.Position.X - b.Size.Y; s < b.End.X; s += 7)
                    {
                        float a = MathF.Max(s, b.Position.X), e = MathF.Min(s + b.Size.Y, b.End.X);
                        if (e > a) c.DrawLine(new Vector2(a, b.End.Y - (a - s)), new Vector2(e, b.End.Y - (e - s)), col, 3f, true);
                    }
                    c.DrawRect(b.Grow(-0.75f), col, false, 1.5f);
                    break;
                default: c.DrawRect(b.Grow(-0.75f), col, false, 1.5f); break;
            }
            x += b.Size.X + gap;
        }
    }

    // ------------------------------------------------------------------ BuildChip

    public static float BuildChipWidth(string text) => S2 + IconMin + S1 + Ui.Width(text, TMin, Ui.Bold) + S3;

    /// <summary>A serum (a pill with its strain's glyph) or an item (a square tag): shape tells them apart. Returns the width.</summary>
    public static float BuildChip(CanvasItem c, Vector2 pos, float h, string text, string glyph, bool serum, LinkState l)
    {
        var r = new Rect2(pos, new Vector2(BuildChipWidth(text), h));
        LinkPlate(c, r, l, serum ? (int)(h / 2) : 0);
        Ui.Draw(c, glyph, new Vector2(pos.X + S2, pos.Y + (h - IconMin) / 2), IconMin, LinkIcon(l));
        Ui.TextMid(c, new Vector2(pos.X + S2 + IconMin + S1, pos.Y), h, text, TMin, LinkText(l), Ui.Bold);
        return r.Size.X;
    }

    // ------------------------------------------------------------------ DetailPanel

    public static float DetailPanelH => Line(TLabel) + 2 * Line(TBody) + S3 + 1;

    /// <summary>The one place with sentences: the focused thing's mark, name, where it comes from and two lines on what it does.</summary>
    public static void DetailPanel(CanvasItem c, Rect2 r, Action<Vector2, float> mark, string name, string from, string line1, string line2)
    {
        Ui.Box(c, r, Ui.Surface0, Ui.LineFrame, Hair, RMd);
        const float g = 48;
        mark(new Vector2(r.Position.X + S4, r.Position.Y + (r.Size.Y - g) / 2), g);
        float x = r.Position.X + S4 + g + S4, w = r.End.X - S4 - x, y = r.Position.Y + S1 + 2;
        float nw = Ui.Text(c, new Vector2(x, y), name, TLabel, Ui.Txt, Ui.Bold, w);
        if (from.Length > 0) Ui.Text(c, new Vector2(x + nw + S4, y + (Line(TLabel) - Line(TMin)) / 2), from, TMin, Ui.Txt2, null, w - nw - S4, HorizontalAlignment.Right);
        y += Line(TLabel);
        if (line1.Length > 0) Ui.Text(c, new Vector2(x, y), line1, TBody, Ui.Txt, null, w);
        if (line2.Length > 0) Ui.Text(c, new Vector2(x, y + Line(TBody)), line2, TBody, Ui.Txt2, null, w);
    }
}
