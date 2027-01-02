using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Evolve.Ui;
using Evolve.Ui.Kit;
using Godot;

namespace Evolve.Client.Ui.Kit;

// The component kit (design-system §7, N1 Issue 21). Every component draws from tokens only (Ui.* / Theme), reports
// its text and opaque boxes to the fit probe through Ui.Text / Ui.Box, takes a player owner where relevant, and has
// every state in the gallery (screen/gallery). Pure layout maths lives in Evolve.Ui.Kit (unit-tested without Godot).
// Today's screens don't use these yet: N2 rebuilds every screen from them after the Issue 22 mock-ups.

public enum FrameState { Active, Ready, Nudged, Disconnected, Out, Empty }

public enum CardKind { Auto, Aimed, Hybrid, Serum, Implant, Item, Stat }

/// <summary>Card states (design-system §7). Flags, because a card can be NEW and focused and locked at once.</summary>
[Flags]
public enum CardState { None = 0, Focus = 1, Hovered = 2, CantAfford = 4, Locked = 8, Unlocked = 16, New = 32, Chosen = 64, Dimmed = 128 }

public enum TileState { Filled, Empty, Target, Focus }

public enum ChipKind { Strain, Family, Status, Difficulty, Research, Count }

public enum DeltaVariant { Row, Inline, Compact }

public enum TabState { Current, Available, Disabled }

public enum StepperState { Normal, Focus, AtMin, AtMax, Wrap }

/// <summary>A tab: label, badge ("" = none), state.</summary>
public readonly record struct TabItem(string Label, string Badge, TabState State);

public static partial class Kit
{
    // ------------------------------------------------------------------ tokens the kit reads (resolved once)

    private static float Space(string k, float fallback) => Theme.Data.Space.TryGetValue(k, out double v) ? (float)v : fallback;
    private static float Radius(string k, float fallback) => Theme.Data.Radius.TryGetValue(k, out double v) ? (float)v : fallback;
    private static float Stroke(string k, float fallback) => Theme.Data.Stroke.TryGetValue(k, out double v) ? (float)v : fallback;

    public static readonly float S1 = Space("1", 4), S2 = Space("2", 8), S3 = Space("3", 12), S4 = Space("4", 16), S5 = Space("5", 24);
    public static readonly int RSm = (int)Radius("sm", 4), RMd = (int)Radius("md", 6), RLg = (int)Radius("lg", 8);
    public static readonly float Hair = Stroke("hair", 1), FrameW = Stroke("frame", 2), FocusW = Stroke("focus", 3);
    public static readonly int TMin = Theme.Px("min"), TBody = Theme.Px("body"), TLabel = Theme.Px("label"), TNum = Theme.Px("num"), TTitle = Theme.Px("title"), TDisplay = Theme.Px("display");
    public static readonly float IconMin = Theme.Size("icon.min", 22), IconCard = Theme.Size("icon.card", 26), IconWave = Theme.Size("icon.wave", 36);
    private static readonly Color Stripe = Theme.C("stripe"), Gain = Theme.C(UiTokens.Text1);

    /// <summary>A line height for a design text size at the current text scale.</summary>
    public static float Line(int px) => Ui.LineH(px);

    // ------------------------------------------------------------------ supporting pieces

    /// <summary>The full-screen backdrop (design-system §4): surface.0 with a faint 1 px grid.</summary>
    public static void Backdrop(CanvasItem c, Vector2 size)
    {
        c.DrawRect(new Rect2(-3000, -3000, size.X + 6000, size.Y + 6000), Ui.Surface0);
        Color grid = Ui.LineSep with { A = 0.18f };
        for (float x = 0; x <= size.X; x += 32) c.DrawLine(new Vector2(x, 0), new Vector2(x, size.Y), grid, 1);
        for (float y = 0; y <= size.Y; y += 32) c.DrawLine(new Vector2(0, y), new Vector2(size.X, y), grid, 1);
    }

    /// <summary>A panel frame: 1 px line.frame with 8 px corner ticks drawn outside the rounded corner (instrument marks, §4).</summary>
    public static void PanelFrame(CanvasItem c, Rect2 r, Color? owner = null)
    {
        Ui.Box(c, r, Ui.Panel, owner ?? Ui.LineFrame, owner != null ? FrameW : Hair, RMd);
        Color tick = owner ?? Ui.Txt2;
        float k = 8, o = 3;
        Vector2[] corners = [r.Position + new Vector2(-o, -o), new Vector2(r.End.X + o, r.Position.Y - o), new Vector2(r.Position.X - o, r.End.Y + o), r.End + new Vector2(o, o)];
        int[] sx = [1, -1, 1, -1], sy = [1, 1, -1, -1];
        for (int i = 0; i < 4; i++)
        {
            c.DrawLine(corners[i], corners[i] + new Vector2(k * sx[i], 0), tick, 1);
            c.DrawLine(corners[i], corners[i] + new Vector2(0, k * sy[i]), tick, 1);
        }
    }

    /// <summary>The 3 px white focus frame (white = focus, everywhere).</summary>
    public static void FocusFrame(CanvasItem c, Rect2 r, int radius = 6) => Ui.Frame(c, r.Grow(2), Ui.Focus, FocusW, radius + 2);

    /// <summary>A caps section label (§4): Bold, type.min, text.2. Returns its height.</summary>
    public static float Caps(CanvasItem c, Vector2 pos, string s, float maxW, Color? col = null)
    {
        Ui.Text(c, pos, s.ToUpperInvariant(), TMin, col ?? Ui.Txt2, Ui.Bold, maxW);
        return Line(TMin);
    }

    /// <summary>Wrapped text in a box (TextBlock: wrap, then step down to the floor, then the narrow face). Returns the height used.</summary>
    public static float TextBlock(CanvasItem c, Rect2 r, string s, int size, Color col, Font? f = null) =>
        Ui.Para(c, r.Position, s, size, col, r.Size.X, r.Size.Y, f);

    /// <summary>A meter (HP, XP, progress): track + fill; <paramref name="hatched"/> marks the part that's pending (shape, not colour alone).</summary>
    public static void Meter(CanvasItem c, Rect2 r, float share, Color fill, float pending = 0f, bool hatched = false)
    {
        Ui.Bar(c, r, share, fill);
        if (pending <= 0f) return;
        float x0 = r.Position.X + r.Size.X * Math.Clamp(share, 0, 1), x1 = r.Position.X + r.Size.X * Math.Clamp(share + pending, 0, 1);
        if (!hatched) { c.DrawRect(new Rect2(x0, r.Position.Y, x1 - x0, r.Size.Y), fill with { A = 0.45f }); return; }
        for (float x = x0 - r.Size.Y; x < x1; x += 5)
        {
            float a = MathF.Max(x, x0), b = MathF.Min(x + r.Size.Y, x1);
            if (b > a) c.DrawLine(new Vector2(a, r.End.Y - (a - x)), new Vector2(b, r.End.Y - (b - x)), fill, 1.5f);
        }
    }

    /// <summary>Hazard stripes (§4): 45° bands in <c>stripe</c> on a transparent ground; only on the edge band of caution chrome.</summary>
    public static void Hazard(CanvasItem c, Rect2 band, Color? col = null)
    {
        float w = 8;
        for (float x = band.Position.X - band.Size.Y; x < band.End.X; x += w * 2)
        {
            var pts = new Vector2[4];
            float a = MathF.Max(x, band.Position.X), b = MathF.Min(x + w, band.End.X);
            if (b <= band.Position.X) continue;
            pts[0] = new Vector2(a, band.End.Y);
            pts[1] = new Vector2(b, band.End.Y);
            pts[2] = new Vector2(MathF.Min(b + band.Size.Y, band.End.X), band.Position.Y);
            pts[3] = new Vector2(MathF.Min(a + band.Size.Y, band.End.X), band.Position.Y);
            c.DrawColoredPolygon(pts, col ?? Stripe);
        }
    }

    /// <summary>Page dots (modal pages, gallery sub-pages): filled = current. Returns the width.</summary>
    public static float PageDots(CanvasItem c, Vector2 pos, int page, int pages, Color? col = null)
    {
        if (pages <= 1) return 0;
        for (int i = 0; i < pages; i++)
        {
            Vector2 m = pos + new Vector2(6 + i * 16, 6);
            if (i == page) c.DrawCircle(m, 5, col ?? Ui.Txt);
            else c.DrawArc(m, 5, 0, Mathf.Tau, 16, Ui.Txt2, 1.5f, true);
        }
        return pages * 16;
    }

    /// <summary>A player's bracket on a shared board (§13): corner marks in the owner colour, offset per slot so four can share a card.</summary>
    public static void Bracket(CanvasItem c, Rect2 r, int slot)
    {
        Color col = Ui.PlayerColor(slot);
        float g = 3 + slot * 3, k = 10;
        Rect2 o = r.Grow(g);
        Vector2[] corners = [o.Position, new Vector2(o.End.X, o.Position.Y), new Vector2(o.Position.X, o.End.Y), o.End];
        int[] sx = [1, -1, 1, -1], sy = [1, 1, -1, -1];
        for (int i = 0; i < 4; i++)
        {
            c.DrawLine(corners[i], corners[i] + new Vector2(k * sx[i], 0), col, 2);
            c.DrawLine(corners[i], corners[i] + new Vector2(0, k * sy[i]), col, 2);
        }
        Ui.Draw(c, Ui.Shape(slot), corners[slot] + new Vector2(sx[slot] > 0 ? -16 : 2, sy[slot] > 0 ? -16 : 2), 14, col);
    }

    /// <summary>A button / list row: label, optional value on the right, focus frame, disabled with its reason in text.2.</summary>
    public static void ListRow(CanvasItem c, Rect2 r, string label, string value = "", bool focus = false, bool disabled = false, string reason = "")
    {
        Ui.Box(c, r, Ui.ButtonBg, focus ? Ui.Focus : Ui.LineIdle, focus ? FocusW : Hair, RMd);
        float vw = value.Length > 0 ? MathF.Min(Ui.Width(value, TLabel, Ui.Bold), r.Size.X * 0.4f) + S3 : 0;
        string text = disabled && reason.Length > 0 ? $"{label} · {reason}" : label;
        Ui.TextMid(c, r.Position + new Vector2(S3, 0), r.Size.Y, text, TLabel, disabled ? Ui.Off : Ui.Txt, Ui.Bold, r.Size.X - 2 * S3 - vw);
        if (vw > 0) Ui.TextMid(c, new Vector2(r.End.X - vw, r.Position.Y), r.Size.Y, value, TLabel, disabled ? Ui.Off : Ui.Txt2, Ui.Bold, vw - S3, HorizontalAlignment.Right);
    }

    /// <summary>A banner: a strip with a glyph and words (shared notices, the nudge line).</summary>
    public static void Banner(CanvasItem c, Rect2 r, string text, Color line, string glyph = G.Ring)
    {
        Ui.Box(c, r, Ui.SlotBg, line, FrameW, RSm);
        float g = MathF.Min(IconMin, r.Size.Y - 8);
        Ui.Draw(c, glyph, r.Position + new Vector2(S2, (r.Size.Y - g) / 2), g, line);
        Ui.TextMid(c, r.Position + new Vector2(S2 * 2 + g, 0), r.Size.Y, text, TMin, Ui.Txt, Ui.Bold, r.Size.X - S2 * 3 - g);
    }

    // ------------------------------------------------------------------ PlayerFrame

    /// <summary>The header height of a <see cref="PlayerFrame"/> at the current text size.</summary>
    public static float FrameHeader => MathF.Max(36, Line(TLabel) + 8);

    /// <summary>
    /// A player's panel (design-system §7): owner frame and line, shape + "Pn" + name in the header, and the state shown
    /// with a glyph or words, never colour alone. Returns the body rectangle under the header.
    /// <paramref name="header"/>: a taller header than <see cref="FrameHeader"/> (the 1P break); <paramref name="words"/>:
    /// what the Empty / Disconnected / Out body says in place of its default (nothing free to join, a paused build, a slot that left). <paramref name="reserve"/>: room at the header's right end for something of the caller's.
    /// </summary>
    public static Rect2 PlayerFrame(CanvasItem c, Rect2 r, int slot, FrameState state, string name, double time, bool keyboard = false, float header = 0f, string? words = null, float reserve = 0f)
    {
        Color pc = Ui.PlayerColor(slot);
        bool dim = state is FrameState.Out or FrameState.Disconnected or FrameState.Empty;
        Ui.Box(c, r, Ui.Panel, dim ? Ui.LineIdle : pc, FrameW, RMd);
        if (state == FrameState.Nudged)
        {
            if (A11y.ReducedMotion) Ui.Frame(c, r, pc, FocusW, RMd); // static 3 px
            else Ui.Frame(c, r, pc.Lerp(Ui.White, 1f - A11y.Pulse(time, 0.4f)), FocusW, RMd);
        }
        float hh = MathF.Max(FrameHeader, header);
        var head = new Rect2(r.Position, new Vector2(r.Size.X, hh));
        c.DrawRect(new Rect2(r.Position + new Vector2(0, hh), new Vector2(r.Size.X, Hair)), Ui.Rule);
        float x = r.Position.X + S3;
        Ui.Draw(c, Ui.Shape(slot), new Vector2(x, r.Position.Y + (hh - IconMin) / 2), IconMin, dim ? Ui.Txt2 : pc);
        x += IconMin + S2;
        string tag = $"P{slot + 1}";
        x += Ui.TextMid(c, new Vector2(x, r.Position.Y), hh, tag, TLabel, Ui.Txt, Ui.Bold) + S2;
        // The header's right end: READY with its check, or the state's glyph (its words are in the body).
        (string right, string glyph) = state switch
        {
            FrameState.Ready => ("READY", G.Check),
            FrameState.Disconnected or FrameState.Out => ("", G.Ban),
            _ => ("", G.None),
        };
        float rw = (right.Length > 0 ? Ui.Width(right, TMin, Ui.Bold) + S2 : 0) + (glyph.Length > 0 ? IconMin : 0);
        if (right.Length > 0 && x + rw + S3 > r.End.X - S3) { right = ""; rw = IconMin; } // tight: the check alone
        float rx = r.End.X - S3 - rw;
        // Reflow (§3.1): the full name, else its first word, else none (never "…"): Pn and the shape still say who.
        float room = rx - x - S2 - reserve;
        string shown = state == FrameState.Empty ? "" : Ui.Fits(name, TLabel, room) ? name : name.Split(' ')[0] is string first && Ui.Fits(first, TLabel, room) ? first : "";
        if (shown.Length > 0) Ui.TextMid(c, new Vector2(x, r.Position.Y), hh, shown, TLabel, dim ? Ui.Txt2 : Ui.Txt, null, room);
        if (glyph.Length > 0)
        {
            Ui.Draw(c, glyph, new Vector2(rx, r.Position.Y + (hh - IconMin) / 2), IconMin, state == FrameState.Ready ? Ui.Txt : Ui.Txt2);
            if (right.Length > 0) Ui.TextMid(c, new Vector2(rx + IconMin + S2, r.Position.Y), hh, right, TMin, Ui.Txt, Ui.Bold);
        }
        var body = new Rect2(r.Position + new Vector2(S3, hh + S2), new Vector2(r.Size.X - 2 * S3, r.Size.Y - hh - S2 - S2));
        switch (state)
        {
            case FrameState.Empty when words != null:
                TextBlock(c, new Rect2(body.Position + new Vector2(0, S2), new Vector2(body.Size.X, Line(TBody) * 2)), words, TBody, Ui.Txt2);
                break;
            case FrameState.Empty:
            {
                float bx = body.Position.X;
                float y = body.Position.Y + S2;
                bx += Ui.Button(c, new Vector2(bx, y + (Line(TBody) - 26) / 2), "A", keyboard) + S2;
                Ui.Text(c, new Vector2(bx, y), "Press to join", TBody, Ui.Txt, null, body.End.X - bx);
                break;
            }
            case FrameState.Disconnected:
                TextBlock(c, new Rect2(body.Position, new Vector2(body.Size.X, Line(TBody) * 2)), words ?? "Controller disconnected · reconnect to continue", TBody, Ui.Txt2);
                break;
            case FrameState.Out:
                TextBlock(c, new Rect2(body.Position, new Vector2(body.Size.X, Line(TBody) * 2)), words ?? "Spectating until the wave ends", TBody, Ui.Txt2);
                break;
        }
        _ = head;
        return body;
    }

    // ------------------------------------------------------------------ Card

    /// <summary>The card outline for a kind: auto rounded, aimed notched (chamfered corners: aimed only, §2.2), hybrid one notch, serum pill, implant square.</summary>
    private const float SerumRadius = 24; // round enough to tell from a weapon, small enough to keep the corners' text

    private static void CardShape(CanvasItem c, Rect2 r, CardKind kind, Color fill, Color line, float lw)
    {
        switch (kind)
        {
            case CardKind.Aimed:
            case CardKind.Hybrid:
            {
                float n = 10;
                bool all = kind == CardKind.Aimed;
                Vector2 p = r.Position, e = r.End;
                Vector2[] pts = all
                    ? [new(p.X + n, p.Y), new(e.X - n, p.Y), new(e.X, p.Y + n), new(e.X, e.Y - n), new(e.X - n, e.Y), new(p.X + n, e.Y), new(p.X, e.Y - n), new(p.X, p.Y + n)]
                    : [new(p.X, p.Y), new(e.X - n, p.Y), new(e.X, p.Y + n), new(e.X, e.Y), new(p.X, e.Y)];
                c.DrawColoredPolygon(pts, fill);
                if (Ui.Probe != null && fill.A >= 0.9f) Ui.Probe.Cover(c, r);
                var loop = new Vector2[pts.Length + 1];
                pts.CopyTo(loop, 0);
                loop[^1] = pts[0];
                c.DrawPolyline(loop, line, lw, true);
                break;
            }
            case CardKind.Serum:
                Ui.Box(c, r, fill, line, lw, (int)MathF.Min(SerumRadius, MathF.Min(r.Size.X, r.Size.Y) / 4));
                break;
            case CardKind.Implant:
                Ui.Box(c, r, fill, line, lw, 0);
                c.DrawRect(new Rect2(r.Position + new Vector2(lw, lw), new Vector2(r.Size.X - 2 * lw, 6)), line);
                break;
            default:
                Ui.Box(c, r, fill, line, lw, RMd);
                break;
        }
    }

    private static string KindGlyph(CardKind k) => k switch
    {
        CardKind.Auto => G.Auto, CardKind.Aimed => G.Aimed, CardKind.Hybrid => G.Hybrid, CardKind.Serum => G.Serum,
        CardKind.Implant => G.Implant, CardKind.Item => G.Item, _ => G.Stat,
    };

    private static string KindWord(CardKind k) => k.ToString().ToUpperInvariant();

    /// <summary>The smallest card that shows its parts at the current text size (gallery cells use it).</summary>
    public static Vector2 CardMin(float w, int nameLines = 2) => new(w, Line(TMin) * 2 + Line(TLabel) * nameLines + Line(TNum) + S2 * 2 + S1 * 2 + 4);

    /// <summary>
    /// An offer card (design-system §7): kind word + glyph, name, price; states shown by shape and words —
    /// focus = white frame, can't afford = grey price + ⊘ reason chip, locked = lock glyph, NEW chip, chosen = check, dimmed under a modal.
    /// <paramref name="ribbon"/>: the one ribbon (ui-ux §19.8) along the bottom; <paramref name="hoveredBy"/>: other players' brackets.
    /// <paramref name="value"/>: words in place of the price (a stat pick's "+12%", an implant's slot; no coin).
    /// <paramref name="detail"/>: what it does, wrapped to at most <paramref name="detailLines"/> <c>type.min</c> lines under the name; a second line after "\n"
    /// (a trade-off) is kept apart and Bold. When it doesn't all fit, <paramref name="detailShort"/> is tried, else nothing is drawn
    /// (the screen's focus line has the full text). <paramref name="element"/>: the weapon's element mark at the right of the kind
    /// row, never its word. <paramref name="strain"/>: a mutation's strain (tag and name), its mark in the same place, with the name where the row has room. <paramref name="need"/>: how much money is missing (the chip's number; the price when not given).
    /// Returns whether the card shows all of <paramref name="detail"/>.
    /// </summary>
    /// <summary>What stands before a price: the money icon, or a down / up arrow when this player's price is below or above the normal one (The Gambler).</summary>
    public static void PriceMark(CanvasItem c, Vector2 at, int price, int normal, Color coin, Color arrow)
    {
        if (normal == 0 || normal == price) { Ui.Draw(c, G.Money, at, IconMin, coin); return; }
        Ui.Draw(c, price > normal ? G.Up : G.Down, at, IconMin, arrow);
    }

    public static bool Card(CanvasItem c, Rect2 r, CardKind kind, CardState state, string name, int price, string ribbon = "", int[]? hoveredBy = null, int nameLines = 2, string? shortName = null,
        string? value = null, string? detail = null, string? detailShort = null, string? element = null, int need = -1, int tier = 0, int detailLines = 3, (string Tag, string Name)? strain = null, string? picture = null, int normal = 0)
    {
        bool dim = state.HasFlag(CardState.Dimmed), focus = state.HasFlag(CardState.Focus);
        // Shorter than its parts (a 3–4P quadrant card, N1 Issue 22): the bottom row then holds the ribbon and the price side by side.
        bool compact = r.Size.Y < CardMin(r.Size.X, nameLines).Y - 0.5f;
        if (tier > 0 && compact) (name, shortName) = ($"{name} T{tier}", $"{shortName ?? name} T{tier}"); // no room for the tier's own mark
        float gap = compact ? 0 : S1;
        Color fill = kind is CardKind.Item or CardKind.Stat ? Ui.CardItem : Ui.Card;
        CardShape(c, r, kind, fill, focus ? Ui.Focus : Ui.CardLine, focus ? FocusW : Hair);
        Color tx = dim ? Ui.Txt2 with { A = 0.55f } : Ui.Txt, tx2 = dim ? Ui.Off : Ui.Txt2;
        float inset = kind == CardKind.Serum ? S4 : S3; // a serum's round corners cut into the text's corners
        float x = r.Position.X + inset, w = r.Size.X - 2 * inset, y = r.Position.Y + S2 + (kind == CardKind.Implant ? 4 : 0);
        // Two lines of name on a compact card at 115%: the price steps down and the padding tightens, the name is never cut.
        int num = TNum;
        if (compact && NameBlock(y + Line(TMin)) is { Fits: false }) { num = TMin; y -= S1; }
        Ui.Block NameBlock(float top)
        {
            float h = compact ? MathF.Max(Line(TMin), MathF.Min(Line(TLabel) * nameLines + 1, r.End.Y - S1 - Line(num) - top)) : Line(TLabel) * nameLines + 1;
            Ui.Block b = Ui.Layout(name, TLabel, w, h, Ui.Bold, nameLines);
            return b.Fits || shortName == null ? b : Ui.Layout(shortName, TLabel, w, h, Ui.Bold, nameLines);
        }
        // Kind row: glyph + word, and the state marks on the right.
        float mx = r.End.X - inset, my = y + (Line(TMin) - IconMin) / 2;
        void Mark(string glyph) { mx -= IconMin; Ui.Draw(c, glyph, new Vector2(mx, my), IconMin, tx); mx -= S1; }
        if (state.HasFlag(CardState.Locked) || state.HasFlag(CardState.Unlocked)) Mark(state.HasFlag(CardState.Locked) ? G.Lock : G.Unlock);
        if (state.HasFlag(CardState.Chosen)) Mark(G.Check);
        if (element != null) { mx -= IconMin; Ui.Element(c, element, new Vector2(mx, my), IconMin); mx -= S1; }
        if (strain is var (tag, family))
        {
            mx -= IconMin;
            Ui.TagMark(c, tag, new Vector2(mx, my), IconMin, tx);
            mx -= S1;
            float nw = Ui.Width(family, TMin, Ui.Bold);
            if (mx - nw - S3 >= x + IconMin + S1 + Ui.Width(KindWord(kind), TMin, Ui.Bold))
            {
                mx -= nw;
                Ui.Text(c, new Vector2(mx, y), family, TMin, tx, Ui.Bold, nw + 1);
                mx -= S1;
            }
        }
        Ui.Draw(c, KindGlyph(kind), new Vector2(x, my), IconMin, tx2);
        float kindY = y, kindRoom = MathF.Max(8, mx - x - IconMin - S1);
        y += Line(TMin) + gap;
        // Reflow (§3.1): wrap and step down in the lines the card has, then the short form (never "…").
        Ui.Block nb = NameBlock(y);
        Ui.Draw(c, new Vector2(x, y), nb, tx, w);
        y += (compact ? MathF.Min(nb.Pitch, Line(TLabel)) : Line(TLabel)) * (detail != null ? nb.Lines.Count : nameLines) + gap; // what it does follows the name's last line
        // The bottom row: the price ends space.4 above the ribbon's band where the card has the room (BUG-0013: nothing touches it).
        bool band = ribbon.Length > 0 && !compact;
        float bandTop = r.End.Y - Line(TMin) - S1 - 2;
        float py = value == "" && !band ? r.End.Y - (compact ? S1 : S2) : compact ? r.End.Y - S1 - Line(num) : !band ? r.End.Y - S2 - Line(num) : bandTop - Line(num) - Math.Clamp(bandTop - Line(num) - y, S1, S4);
        // Chips row: NEW / can't afford (reason chip, words), when the card has a row for it.
        bool poor = state.HasFlag(CardState.CantAfford), chips = y + ChipH <= py + 1, said = false;
        float cx = x;
        if (chips && state.HasFlag(CardState.New)) { cx += Chip(c, new Vector2(cx, y), ChipKind.Status, "NEW", maxW: r.End.X - S3 - cx) + S1; said = true; }
        if (chips && poor)
        {
            string words = $"need {(need >= 0 ? need : price)}";
            if (!compact && ChipWidth(words, G.Ban) <= r.End.X - S3 - cx) Chip(c, new Vector2(cx, y), ChipKind.Status, words, G.Ban, maxW: r.End.X - S3 - cx);
            else // a narrow card has no room for the chip's plate: the same glyph and words without it
            {
                Ui.Draw(c, G.Ban, new Vector2(cx, y + (Line(TMin) - IconMin) / 2), IconMin, tx);
                Ui.Text(c, new Vector2(cx + IconMin + S1, y), words, TMin, tx, Ui.Bold, r.End.X - S2 - cx - IconMin - S1);
            }
            said = true;
        }
        if (said) y += ChipH + S1;
        bool shown = string.IsNullOrEmpty(detail) || Details(c, new Rect2(x, y, w, py - y), detail, tx, detailLines);
        if (!shown && !string.IsNullOrEmpty(detailShort)) Details(c, new Rect2(x, y, w, py - y), detailShort, tx, detailLines);
        // An item's or serum's own pictogram, in the free corner under what it does (Q-169).
        if (picture != null && !compact)
        {
            float foot = band ? bandTop - S2 : r.End.Y - S3, used = string.IsNullOrEmpty(detail) ? 0 : detail.Split('\n').Sum(t => Ui.Layout(t, TMin, w, py - y, Ui.Bold, detailLines).Height);
            // Beside a price it stops short of the coin.
            float beside = value != null ? w : w - Ui.Width(price.ToString(CultureInfo.InvariantCulture), num, Ui.Bold) - IconMin - 2 * S1;
            float side = MathF.Min(MathF.Min(64, beside), foot - y - used - S2);
            if (side >= IconMin * 1.4f) Ui.Draw(c, picture, new Vector2(x, foot - side), side, tx2);
        }
        // Price, bottom right, tabular (or the value words in its place).
        float right = r.End.X - inset;
        // A stat pick is its number: as big as the free part of the card takes, in the middle (playtest 2026-12-24).
        int big = kind == CardKind.Stat && !string.IsNullOrEmpty(value)
            ? new[] { 72, 60, 49, TTitle }.FirstOrDefault(s => Line(s) <= r.End.Y - S1 - y && Ui.FitsAt(value, Ui.Scaled(s), w, Ui.Bold)) : 0;
        // A weapon's tier, as big as its price, at the other end of the row.
        if (tier > 0 && !compact) Ui.Text(c, new Vector2(x, py), $"T{tier}", num, tx, Ui.Bold);
        if (big > 0) Ui.TextMid(c, new Vector2(x + (w - Ui.Width(value!, big, Ui.Bold)) / 2, y), r.End.Y - S1 - y, value!, big, tx, Ui.Bold);
        else if (value != null) right -= Ui.Text(c, new Vector2(x, py), value, num, tx, Ui.Bold, w, HorizontalAlignment.Right);
        else
        {
            string p = price.ToString(CultureInfo.InvariantCulture);
            float pw = Ui.Width(p, num, Ui.Bold);
            Ui.Text(c, new Vector2(right - pw, py), p, num, poor ? tx2 : tx, Ui.Bold);
            // No row for the "need" chip on a full-height card: ⊘ takes the coin's place by the grey price.
            var coin = new Vector2(right - pw - IconMin - S1, py + (Line(num) - IconMin) / 2);
            if (poor && !said && !compact) Ui.Draw(c, G.Ban, coin, IconMin, tx);
            else PriceMark(c, coin, price, normal, tx2, tx);
            right -= pw + IconMin + S1;
        }
        string kindRow = "";
        if (compact)
        {
            float room = right - S1 - x;
            if (poor && !said) { Ui.Draw(c, G.Ban, new Vector2(x, py + (Line(num) - IconMin) / 2), IconMin, tx); room -= IconMin + S1; x += IconMin + S1; } // no row for the chip: ⊘ by the price
            if (!said && state.HasFlag(CardState.New)) { if (ChipWidth("NEW") <= room) Chip(c, new Vector2(x, py + (Line(num) - ChipH) / 2), ChipKind.Status, "NEW"); }
            else if (ribbon.Length > 0)
            {
                // On the free row above the price, else beside it, else its short form (the first part); on a card with no room
                // for either it takes the place of the kind's word (the kind's glyph stays): what it completes matters more.
                string rib = Ui.FirstAt(room, Ui.Scaled(TMin), Ui.Bold, ribbon, ribbon.Split(" · ")[0]);
                if (!said && string.IsNullOrEmpty(detail) && y + Line(TMin) <= py + 1 && Ui.Fits(ribbon, TMin, w, Ui.Bold)) Ui.Text(c, new Vector2(r.Position.X + S3, y), ribbon, TMin, tx, Ui.Bold, w);
                else if (rib.Length > 0) Ui.TextMid(c, new Vector2(x, py), Line(num), rib, TMin, tx, Ui.Bold, room);
                else kindRow = Ui.FirstAt(kindRoom, Ui.Scaled(TMin), Ui.Bold, ribbon, ribbon.Split(" · ")[0], ribbon.Split(':')[0]);
            }
        }
        else if (band)
        {
            float side = kind == CardKind.Serum ? S4 : 2; // inside a serum's round corners
            var rr = new Rect2(r.Position.X + side, bandTop, r.Size.X - 2 * side, Line(TMin) + S1);
            Ui.Box(c, rr, Ui.Header, null, 0, RSm);
            string rib = Ui.First(rr.Size.X - 2 * S2, TMin, Ui.Bold, ribbon, ribbon.Split(" · ")[0], ribbon.Split(':')[0]); // the ribbon's short form: its first part
            Ui.TextMid(c, rr.Position + new Vector2(S2, 0), rr.Size.Y, rib, TMin, tx, Ui.Bold, rr.Size.X - 2 * S2);
        }
        Ui.Text(c, new Vector2(r.Position.X + inset + IconMin + S1, kindY), kindRow.Length > 0 ? kindRow : KindWord(kind), TMin, kindRow.Length > 0 ? tx : tx2, Ui.Bold, kindRoom);
        if (dim) c.DrawRect(r, Ui.ScrimLight);
        if (hoveredBy != null) foreach (int s in hoveredBy) Bracket(c, r, s);
        return shown;
    }

    /// <summary>A card's "what it does" (≤ 3 lines) and its trade-off line; false (nothing drawn) when they don't all fit.</summary>
    private static bool Details(CanvasItem c, Rect2 r, string detail, Color col, int lines)
    {
        string[] parts = detail.Split('\n');
        var blocks = new List<Ui.Block>();
        float h = 0;
        for (int i = 0; i < parts.Length; i++)
        {
            float room = MathF.Max(0, r.Size.Y - h);
            Ui.Block b = Ui.Layout(parts[i], TMin, r.Size.X, room, i > 0 ? Ui.Bold : null, parts.Length > 1 ? Math.Max(1, lines - 2) : lines);
            if (!b.Fits && i == 0) b = Ui.Layout(parts[0], TMin, r.Size.X, room, null, lines); // over a trade-off: one line when the narrow face allows it
            if (!b.Fits) return false;
            blocks.Add(b);
            h += b.Height;
        }
        float y = r.Position.Y;
        foreach (Ui.Block b in blocks) y += Ui.Draw(c, new Vector2(r.Position.X, y), b, col, r.Size.X);
        return true;
    }

    // ------------------------------------------------------------------ Tile

    public static Vector2 TileMin(float w) => new(w, Line(TLabel) + Line(TMin) + S2 * 3);

    /// <summary>An owned weapon or slot (design-system §7): filled (mode glyph, tier or E-tier, element), empty (dashed, words), target outline, focus.</summary>
    public static void Tile(CanvasItem c, Rect2 r, TileState state, string name = "", CardKind mode = CardKind.Auto, int tier = 1, bool evolved = false, string? element = null)
    {
        bool empty = state == TileState.Empty;
        Ui.Box(c, r, empty ? Colors.Transparent : Ui.Tile, state == TileState.Focus ? Ui.Focus : Ui.LineIdle, state == TileState.Focus ? FocusW : Hair, RSm);
        if (state == TileState.Target)
            for (int i = 0; i < 2; i++) Ui.Frame(c, r.Grow(3 + i * 3), Ui.Txt2, 1, RSm + 2 + i * 3);
        float x = r.Position.X + S2, y = r.Position.Y + S2, w = r.Size.X - 2 * S2;
        if (empty)
        {
            Ui.TextMid(c, r.Position, r.Size.Y, "EMPTY SLOT", TMin, Ui.Txt2, Ui.Bold, r.Size.X, HorizontalAlignment.Center);
            return;
        }
        Ui.Draw(c, KindGlyph(mode), new Vector2(x, y + (Line(TLabel) - IconMin) / 2), IconMin, Ui.Txt2);
        float ex = element != null ? IconMin + S1 : 0;
        Ui.Text(c, new Vector2(x + IconMin + S1, y), name, TLabel, Ui.Txt, Ui.Bold, MathF.Max(8, w - IconMin - S1 - ex));
        if (element != null) Ui.Element(c, element, new Vector2(r.End.X - S2 - IconMin, y + (Line(TLabel) - IconMin) / 2), IconMin);
        y += Line(TLabel) + S1;
        string t = $"{(evolved ? "E" : "T")}{tier}";
        if (evolved) Ui.Draw(c, G.Evolved, new Vector2(x, y + (Line(TMin) - IconMin) / 2), IconMin, Ui.Txt);
        // The tier is what you compare weapons by: label size where the tile has the row, never grey (playtest 2026-12-24).
        Ui.Text(c, new Vector2(x + (evolved ? IconMin + S1 : 0), y), t, y + Line(TLabel) <= r.End.Y - 2 ? TLabel : TMin, Ui.Txt, Ui.Bold, w - (evolved ? IconMin + S1 : 0));
    }

    // ------------------------------------------------------------------ Chip

    public static float ChipH => Line(TMin) + 2;

    /// <summary>The width a chip will take.</summary>
    public static float ChipWidth(string text, string glyph = G.None) => Ui.Width(text, TMin, Ui.Bold) + 2 * S2 + (glyph.Length > 0 ? IconMin + S1 : 0);

    /// <summary>
    /// A small label (design-system §7): strain (fill + ink glyph), family tag (outline), status (NEW, ★ SET, ⊘ cost),
    /// difficulty ◈, research, count. Returns the width drawn (shrinks text to <paramref name="maxW"/> if needed).
    /// </summary>
    public static float Chip(CanvasItem c, Vector2 pos, ChipKind kind, string text, string glyph = G.None, Color? fill = null, float maxW = float.MaxValue)
    {
        float h = ChipH;
        float w = MathF.Min(ChipWidth(text, glyph), maxW);
        var r = new Rect2(pos, new Vector2(w, h));
        Color ink = Theme.C(UiTokens.Ink), fg;
        switch (kind)
        {
            case ChipKind.Strain:
                Ui.Box(c, r, fill ?? Ui.Txt2, null, 0, (int)(h / 2));
                fg = ink;
                break;
            case ChipKind.Family:
                Ui.Box(c, r, Colors.Transparent, Ui.Txt2, Hair, 0);
                fg = Ui.Txt;
                break;
            case ChipKind.Count:
                Ui.Box(c, r, Ui.Header, null, 0, (int)(h / 2));
                fg = Ui.Txt;
                break;
            default:
                Ui.Box(c, r, Ui.SlotBg, Ui.LineFrame, Hair, RSm);
                fg = Ui.Txt;
                break;
        }
        float x = pos.X + S2;
        if (glyph.Length > 0)
        {
            Ui.Draw(c, glyph, new Vector2(x, pos.Y + (h - IconMin) / 2), IconMin, fg);
            x += IconMin + S1;
        }
        Ui.TextMid(c, new Vector2(x, pos.Y), h, text, TMin, fg, Ui.Bold, MathF.Max(4, pos.X + w - S2 - x + 0.5f));
        return w;
    }

    // ------------------------------------------------------------------ StatDelta

    public static float DeltaH(DeltaVariant v) => v == DeltaVariant.Row ? Line(TMin) + S1 : Line(TMin);

    /// <summary>A row's height at width <paramref name="w"/>: one line, or two when the name and the values don't fit side by side.</summary>
    public static float DeltaRowH(float w, string name, string before, string after) =>
        Ui.Fits($"⬆ {name}", TMin, w - Ui.Width($"{before} → {after}", TMin, Ui.Bold) - S2) ? DeltaH(DeltaVariant.Row) : Line(TMin) * 2 + S1;

    /// <summary>
    /// Before → after (design-system §7): ⬆ / ⬇ always in front, losses never hidden, numbers right-aligned in a tabular
    /// column. Row: name left, values right. Inline: "⬆ name before → after". Compact: "⬆ +3".
    /// </summary>
    public static void StatDelta(CanvasItem c, Rect2 r, DeltaVariant v, string name, string before, string after, string delta, int sign)
    {
        Color col = sign < 0 ? Theme.C(UiTokens.Text2) : Gain;
        string arrow = sign > 0 ? "⬆" : sign < 0 ? "⬇" : "=";
        float y = r.Position.Y;
        switch (v)
        {
            case DeltaVariant.Compact:
                Ui.Text(c, r.Position, $"{arrow} {delta}", TMin, col, Ui.Bold, r.Size.X);
                break;
            case DeltaVariant.Inline:
                Ui.Text(c, r.Position, $"{arrow} {name} {before} → {after}", TMin, col, sign < 0 ? Ui.Bold : null, r.Size.X);
                break;
            default:
            {
                string vals = $"{before} → {after}";
                name = $"{arrow} {name}";
                float vw = Ui.Width(vals, TMin, Ui.Bold);
                float nw = r.Size.X - vw - S2;
                bool two = !Ui.Fits(name, TMin, nw) && r.Size.Y >= Line(TMin) * 2; // the values move to a second line
                Ui.Text(c, new Vector2(r.Position.X, y), name, TMin, Ui.Txt2, null, two ? r.Size.X : MathF.Max(8, nw));
                Ui.Text(c, new Vector2(r.End.X - vw, two ? y + Line(TMin) : y), vals, TMin, col, Ui.Bold, vw + 1, HorizontalAlignment.Right);
                c.DrawLine(new Vector2(r.Position.X, r.End.Y - 1), new Vector2(r.End.X, r.End.Y - 1), Ui.LineSep, 1);
                break;
            }
        }
    }

    // ------------------------------------------------------------------ HintBar

    /// <summary>Button hints for one device (design-system §7), with the drop order of <see cref="HintBarLayout"/>.</summary>
    public static float HintBar(CanvasItem c, Rect2 r, IEnumerable<(string Key, string Label)> hints, bool keyboard) =>
        Ui.Hints(c, r.Position, r.Size.Y, hints, keyboard, TMin, r.End.X);

    // ------------------------------------------------------------------ Stepper

    public static float StepperH => MathF.Max(40, Line(TLabel) + 12);

    /// <summary>◀ value ▶ (design-system §7): a label, the value between arrows; an end that can't step is dimmed (or both live when it wraps).</summary>
    public static void Stepper(CanvasItem c, Rect2 r, string label, string value, StepperState state, bool glass = false)
    {
        bool focus = state != StepperState.Normal;
        if (glass) TankBody(c, r, focus);
        else Ui.Box(c, r, Ui.ButtonBg, focus ? Ui.Focus : Ui.LineIdle, focus ? FocusW : Hair, RMd);
        Color words = glass && focus ? GlassInk : Ui.Txt, off = glass && focus ? GlassInk with { A = 0.3f } : Ui.Off;
        float pad = glass ? TankCap(r.Size.Y) + S2 : S3;
        float vw = MathF.Min(r.Size.X * 0.5f, MathF.Max(120, Ui.Width(value, TLabel, Ui.Bold) + 64));
        Ui.TextMid(c, r.Position + new Vector2(pad, 0), r.Size.Y, label, TLabel, words, null, r.Size.X - vw - 2 * pad);
        float vx = r.End.X - vw - StepperInset(r.Size.Y, glass);
        Color left = state == StepperState.AtMin ? off : words, right = state == StepperState.AtMax ? off : words;
        float ay = r.Position.Y + r.Size.Y / 2;
        c.DrawColoredPolygon([new(vx + 4, ay), new(vx + 16, ay - 8), new(vx + 16, ay + 8)], left);
        c.DrawColoredPolygon([new(vx + vw - 4, ay), new(vx + vw - 16, ay - 8), new(vx + vw - 16, ay + 8)], right);
        Ui.TextMid(c, new Vector2(vx + 22, r.Position.Y), r.Size.Y, value, TLabel, words, Ui.Bold, vw - 44, HorizontalAlignment.Center);
    }

    /// <summary>From a stepper's right edge to its ▶ part.</summary>
    public static float StepperInset(float rowH, bool glass) => glass ? TankCap(rowH) + S1 : S2;

    // ------------------------------------------------------------------ Tabs

    public static float TabsH => MathF.Max(32, Line(TMin) + 10);

    /// <summary>Sections on LB/RB (design-system §7): current (owner underline), available, disabled (dimmed; LB/RB skip it), count badge.</summary>
    public static void Tabs(CanvasItem c, Rect2 r, IReadOnlyList<TabItem> tabs, Color owner)
    {
        if (tabs.Count == 0) return;
        float tw = r.Size.X / tabs.Count;
        c.DrawLine(new Vector2(r.Position.X, r.End.Y), new Vector2(r.End.X, r.End.Y), Ui.Rule, 1);
        for (int i = 0; i < tabs.Count; i++)
        {
            TabItem t = tabs[i];
            var tr = new Rect2(r.Position.X + i * tw, r.Position.Y, tw, r.Size.Y);
            string s = t.Badge.Length > 0 ? $"{t.Label} {t.Badge}" : t.Label;
            Color col = t.State switch { TabState.Current => Ui.Txt, TabState.Disabled => Ui.Off, _ => Ui.Txt2 };
            Ui.TextMid(c, tr.Position + new Vector2(2, 0), tr.Size.Y, s, TMin, col, Ui.Bold, tr.Size.X - 4, HorizontalAlignment.Center);
            if (t.State == TabState.Current) c.DrawRect(new Rect2(tr.Position.X + 6, tr.End.Y - 3, tr.Size.X - 12, 3), owner);
        }
    }

    // ------------------------------------------------------------------ Modal

    /// <summary>
    /// A detail / confirm modal (design-system §7): in-panel (inside one player's panel, never over another's) or centred
    /// (shared screens, over a scrim). Pages with dots, never scrolling. Returns the body rectangle.
    /// </summary>
    public static Rect2 Modal(CanvasItem c, Rect2 r, string title, int page, int pages, bool centred, Rect2? scrim = null)
    {
        if (centred && scrim is Rect2 s) c.DrawRect(s, Ui.ScrimBreak);
        Ui.Box(c, r, Ui.ModalBg, Ui.Txt2, FrameW, RLg);
        float th = Line(TLabel) + S2;
        float dots = pages > 1 ? pages * 16 + S2 : 0;
        Ui.Text(c, r.Position + new Vector2(S4, S2), title, TLabel, Ui.Txt, Ui.Bold, r.Size.X - 2 * S4 - dots);
        PageDots(c, new Vector2(r.End.X - S4 - dots + S2, r.Position.Y + S2 + (Line(TLabel) - 12) / 2), page, pages);
        c.DrawLine(r.Position + new Vector2(S4, th + S2), new Vector2(r.End.X - S4, r.Position.Y + th + S2), Ui.Rule, 1);
        return new Rect2(r.Position + new Vector2(S4, th + S3), new Vector2(r.Size.X - 2 * S4, r.Size.Y - th - S3 - S2));
    }

    // ------------------------------------------------------------------ Toast

    public static float ToastH => Line(TBody) + S3;

    /// <summary>A short notice (design-system §7): always words; per-player toasts carry the owner's shape.</summary>
    public static void Toast(CanvasItem c, Rect2 r, string text, int owner = -1)
    {
        Ui.Box(c, r, Ui.Tooltip, owner >= 0 ? Ui.PlayerColor(owner) : Ui.Txt2, owner >= 0 ? FrameW : Hair, RSm);
        float x = r.Position.X + S3;
        if (owner >= 0)
        {
            Ui.Draw(c, Ui.Shape(owner), new Vector2(x, r.Position.Y + (r.Size.Y - IconMin) / 2), IconMin, Ui.PlayerColor(owner));
            x += IconMin + S2;
        }
        Ui.TextMid(c, new Vector2(x, r.Position.Y), r.Size.Y, text, TBody, Ui.Txt, null, r.End.X - S3 - x);
    }

    // ------------------------------------------------------------------ HoldConfirm

    public static float HoldH => MathF.Max(48, Line(TLabel) + 20);

    /// <summary>
    /// An irreversible action (design-system §7): the hold fill grows left to right; after a first tap it shows half and
    /// says "press again"; the irreversible variant has a hazard-stripe edge (§4). Focus = white frame.
    /// </summary>
    public static void HoldButton(CanvasItem c, Rect2 r, string label, float fill, bool armed, bool irreversible, bool focus, bool keyboard, bool glass = false)
    {
        if (glass) TankBody(c, r, focus);
        else Ui.Box(c, r, Ui.ButtonBg, focus ? Ui.Focus : Ui.LineIdle, focus ? FocusW : Hair, RMd);
        float edge = glass ? TankCap(r.Size.Y) + 1 : FocusW, pad = glass ? edge + S2 : S3;
        Color words = glass && focus ? GlassInk : Ui.Txt, soft = glass && focus ? GlassInk : Ui.Txt2;
        if (irreversible) Hazard(c, new Rect2(r.Position + new Vector2(edge, glass ? 1 : FocusW), new Vector2(r.Size.X - 2 * edge, 8)), glass && focus ? GlassInk with { A = 0.45f } : null);
        float f = MathF.Max(fill, armed ? 0.5f : 0f);
        if (f > 0) c.DrawRect(new Rect2(r.Position + new Vector2(edge, r.Size.Y - 8), new Vector2((r.Size.X - 2 * edge) * f, 5)), words);
        float x = r.Position.X + pad, h = r.Size.Y - (irreversible ? 8 : 0), y = r.Position.Y + (irreversible ? 8 : 0);
        string verb = armed ? "press again" : "hold";
        x += Ui.TextMid(c, new Vector2(x, y), h, verb, TMin, soft) + S1;
        x += Ui.Button(c, new Vector2(x, y + (h - 26) / 2), "A", keyboard) + S2;
        Ui.TextMid(c, new Vector2(x, y), h, label, TLabel, words, Ui.Bold, r.End.X - pad - x);
    }

    // ------------------------------------------------------------------ ReadyBar

    public static float ReadyBarH => MathF.Max(36, Line(TMin) + 12);

    /// <summary>
    /// Team readiness (design-system §7): each joined player's shape + ✔ or a hollow box, the countdown naming the
    /// difficulty, and who the team waits on (the nudge). Shape + colour per player, never colour alone.
    /// </summary>
    public static void ReadyBar(CanvasItem c, Rect2 r, bool[] ready, int joined, string difficulty, int countdown = -1)
    {
        Ui.Box(c, r, Ui.Strip, Ui.LineFrame, Hair, RSm);
        float x = r.Position.X + S3, mid = r.Position.Y + r.Size.Y / 2;
        string lead = countdown >= 0 ? $"Starting on {difficulty} in {countdown}" : difficulty;
        float marks = joined * (IconMin * 2 + S3);
        float lw = r.Size.X - 2 * S3 - marks - S3;
        Ui.TextMid(c, new Vector2(x, r.Position.Y), r.Size.Y, lead, TMin, Ui.Txt, Ui.Bold, MathF.Max(8, lw));
        float mx = r.End.X - S3 - marks;
        for (int i = 0; i < joined; i++)
        {
            Color pc = Ui.PlayerColor(i);
            Ui.Draw(c, Ui.Shape(i), new Vector2(mx, mid - IconMin / 2), IconMin, pc);
            var box = new Rect2(mx + IconMin + 2, mid - IconMin / 2 + 2, IconMin - 4, IconMin - 4);
            if (ready[i]) Ui.Draw(c, G.Check, box.Position - new Vector2(2, 2), IconMin, Ui.Txt);
            else Ui.Frame(c, box, Ui.Txt2, 1.5f, 2);
            mx += IconMin * 2 + S3;
        }
    }
}
