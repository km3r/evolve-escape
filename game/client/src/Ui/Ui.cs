using System;
using System.Collections.Generic;
using System.Linq;
using Evolve.Core.Content;
using Evolve.Core.Input;
using Evolve.Ui;
using Godot;

namespace Evolve.Client.Ui;

/// <summary>
/// The code-built UI kit (ui-ux.md §1–§2): design space is 1280×800 (Steam Deck); <see cref="UiCanvas"/> scales it to
/// the window by height. Colours are tokens here; player colours come from <see cref="WorldView.PlayerColors"/>.
/// </summary>
public static partial class Ui
{
    public const float W = 1280f, H = 800f;

    // Colour tokens (presentation/ui-theme.json, resolved once by Theme; ADR-0006 §2). The short names are the
    // ones every screen already used; each is a semantic token.
    public static readonly Color Txt = Theme.C(UiTokens.Text1);
    public static readonly Color Txt2 = Theme.C(UiTokens.Text2);
    public static readonly Color Off = Theme.C(UiTokens.TextOff);
    public static readonly Color TxtCaps = Theme.C(UiTokens.TextCaps);
    public static readonly Color Alert = Theme.C(UiTokens.TextAlert);
    public static readonly Color Panel = Theme.C(UiTokens.SurfacePanel);
    public static readonly Color ModalBg = Theme.C(UiTokens.SurfaceModal);
    public static readonly Color Card = Theme.C(UiTokens.SurfaceCard);
    public static readonly Color CardItem = Theme.C(UiTokens.SurfaceCardItem);
    public static readonly Color CardLine = Theme.C(UiTokens.LineCard);
    public static readonly Color Tile = Theme.C(UiTokens.SurfaceTile);
    public static readonly Color Rule = Theme.C(UiTokens.LineRule);
    public static readonly Color Strip = Theme.C(UiTokens.SurfaceStrip);
    public static readonly Color Surface0 = Theme.C(UiTokens.Surface0);
    public static readonly Color ButtonBg = Theme.C(UiTokens.SurfaceButton);
    public static readonly Color SlotBg = Theme.C(UiTokens.SurfaceSlot);
    public static readonly Color Tooltip = Theme.C(UiTokens.SurfaceTooltip);
    public static readonly Color Sheet = Theme.C(UiTokens.SurfaceSheet);
    public static readonly Color Header = Theme.C(UiTokens.SurfaceHeader);
    public static readonly Color Notch = Theme.C(UiTokens.SurfaceNotch);
    public static readonly Color Dim = Theme.C(UiTokens.SurfaceDim);
    public static readonly Color Glow = Theme.C(UiTokens.BackdropGlow);
    public static readonly Color LineFrame = Theme.C(UiTokens.LineFrame);
    public static readonly Color LineIdle = Theme.C(UiTokens.LineIdle);
    public static readonly Color LineOff = Theme.C(UiTokens.LineOff);
    public static readonly Color LineSep = Theme.C(UiTokens.LineSep);
    public static readonly Color Focus = Theme.C(UiTokens.Focus);
    public static readonly Color White = Theme.C(UiTokens.White);
    public static readonly Color Black = Theme.C(UiTokens.Black);
    public static readonly Color GlyphDim = Theme.C(UiTokens.GlyphDim);
    public static readonly Color ScrimBreak = Theme.C(UiTokens.ScrimBreak);
    public static readonly Color ScrimModal = Theme.C(UiTokens.ScrimModal);
    public static readonly Color ScrimBar = Theme.C(UiTokens.ScrimBar);
    public static readonly Color ScrimHud = Theme.C(UiTokens.ScrimHud);
    public static readonly Color ScrimLight = Theme.C(UiTokens.ScrimLight);
    public static readonly Color ScrimFaint = Theme.C(UiTokens.ScrimFaint);
    public static readonly Color Shadow = Theme.C(UiTokens.Shadow);
    public static readonly Color BarTrack = Theme.C(UiTokens.BarTrack);
    /// <summary>Crafts (combine, fuse, feed) in build screens: brackets, READY NOW, ready rows (build legibility round 3).</summary>
    public static readonly Color ChainBlue = Theme.C(UiTokens.Craft);
    /// <summary>A preview's gain / loss (always with ▲ / ▼ or + / −, never colour alone; round 3).</summary>
    public static readonly Color Gain = Theme.C(UiTokens.DeltaGain), Loss = Theme.C(UiTokens.DeltaLoss);
    /// <summary>The inside of a filled (striped) element hex (round 3, review U6).</summary>
    public static readonly Color HexHollow = Theme.C(UiTokens.SurfacePreview);

    private static readonly Color PadA = Theme.C(UiTokens.PadA), PadB = Theme.C(UiTokens.PadB), PadX = Theme.C(UiTokens.PadX), PadY = Theme.C(UiTokens.PadY), PadCap = Theme.C(UiTokens.PadCap);

    /// <summary>The bundled font (Barlow, Q-178 (a); tabular figures on), with system faces for symbols it lacks.</summary>
    public static readonly Font Body = Theme.Regular;
    public static readonly Font Bold = Theme.Bold;

    private static readonly StyleBoxFlat Box_ = new();

    public static Color PlayerColor(int slot) => WorldView.PlayerColors[slot];

    /// <summary>The loaded content (set once at startup): element glyphs and colours, body slots come from its registries.</summary>
    public static ContentSet? Content { get; set; }
    /// <summary>A player's shape glyph (glyphs.json <c>players</c>; ui-ux §2).</summary>
    public static string Shape(int slot) => Theme.Glyphs.Player(slot);
    /// <summary>A player's shape inside a line of text. ● ▲ ■ ◆ mean players and nothing else (docs/design/ui/rules.md).</summary>
    public static string ShapeMark(int slot) => slot switch { 0 => "●", 1 => "▲", 2 => "■", _ => "◆" };

    // ------------------------------------------------------------------ text

    /// <summary>The text size setting (ui-ux §20.7.4, Q-117: 1.0 / 1.15 / 1.3): every size passed to the text calls is scaled by it.</summary>
    public static float TextScale { get; set; } = 1f;

    /// <summary>A design font size at the current text size.</summary>
    public static int Scaled(int size) => Math.Max(MinPx, TextScale == 1f ? size : (int)MathF.Round(size * TextScale));

    /// <summary>A design distance that follows the text (a line pitch, a row offset), scaled by the text size; exact at 100%.</summary>
    public static float Pitch(float px) => TextScale == 1f ? px : MathF.Round(px * TextScale);

    /// <summary>
    /// How many lines of pitch <paramref name="pitch"/> fit between <paramref name="top"/> and <paramref name="bottom"/>
    /// (at least 1, at most <paramref name="max"/>): longer text then ends in "…" (ui-ux §20.7.4 reflow rule 3).
    /// </summary>
    public static int LinesIn(float top, float bottom, float pitch, int max) => Math.Clamp((int)((bottom - top + 0.5f) / MathF.Max(1f, pitch)), 1, max);

    /// <summary>The line pitch for a font size at the current text size (24 px text → 28 px at 100%).</summary>
    public static float LineH(int size) => MathF.Ceiling(Scaled(size) * 1.17f);

    /// <summary>The width of <paramref name="s"/> at a design size without the text size (what a box was laid out for).</summary>
    public static float BaseWidth(string s, int size, Font? f = null) => (f ?? Body).GetStringSize(s, HorizontalAlignment.Left, -1, size).X;

    /// <summary>The width of <paramref name="s"/> at a design size (scaled by <see cref="TextScale"/>).</summary>
    public static float Width(string s, int size, Font? f = null) => (f ?? Body).GetStringSize(s, HorizontalAlignment.Left, -1, Scaled(size)).X;

    /// <summary>
    /// The text floor (design-system §3.1, ui-theme.json <c>type.floor</c>: 20 px at every text size and player count):
    /// text steps down to it before it wraps, pages or moves to a modal (playtest 2026-11-16 F5: no "…"), and nothing is
    /// drawn smaller (the self-test's fit probe fails on it). Was 18 px before N1 Issue 20.
    /// </summary>
    public static readonly int MinPx = Theme.Data.FloorPx;

    /// <summary>Whether <paramref name="s"/> fits <paramref name="maxW"/> on one line at the smallest size <see cref="Text"/> steps down to (in the narrow face if it needs it).</summary>
    public static bool Fits(string s, int size, float maxW, Font? f = null)
    {
        f ??= Body;
        if (f.GetStringSize(s, HorizontalAlignment.Left, -1, FloorPx(size)).X <= maxW) return true;
        return NarrowOf(f) is Font n && n.GetStringSize(s, HorizontalAlignment.Left, -1, FloorPx(size)).X <= maxW;
    }

    /// <summary>
    /// The semi-condensed face of a UI font (Barlow Semi Condensed; design-system §3.2 "eases 4P quadrants"), or null.
    /// Reflow step 2b (N1 Issue 20): text that still doesn't fit at the 20 px floor switches to it before anything is
    /// shortened, so the floor costs no "…".
    /// </summary>
    public static Font? NarrowOf(Font f) => ReferenceEquals(f, Body) ? Theme.Narrow : ReferenceEquals(f, Bold) ? Theme.NarrowBold : null;

    /// <summary>Whether <paramref name="s"/> fits at exactly <paramref name="size"/> (scaled by the text size setting), for text drawn without stepping down.</summary>
    public static bool FitsAt(string s, int size, float maxW, Font? f = null) => Width(s, size, f) <= maxW;

    /// <summary>The first of <paramref name="options"/> that fits at exactly <paramref name="size"/>; "" when none does (nothing drawn, never trimmed).</summary>
    public static string FirstAt(float maxW, int size, Font? f, params string[] options) => options.FirstOrDefault(o => FitsAt(o, size, maxW, f)) ?? "";

    /// <summary>The first of <paramref name="options"/> (longest first) that fits on one line; the last one otherwise.</summary>
    public static string First(float maxW, int size, Font? f, params string[] options) => options.FirstOrDefault(o => Fits(o, size, maxW, f)) ?? options[^1];

    /// <summary>The floor text steps down to: <see cref="MinPx"/> (sizes below it are raised to it by <see cref="Scaled"/>).</summary>
    public static int FloorPx(int size) => MinPx;

    /// <summary>
    /// Draw text with its top-left at <paramref name="pos"/>, at the design <paramref name="size"/> scaled by the text
    /// size setting. With <paramref name="maxW"/>: a string that doesn't fit steps down (through the design size) to
    /// <see cref="MinPx"/>, and only then trims with "…" (the probe fails on that). Returns the drawn width.
    /// </summary>
    public static float Text(CanvasItem c, Vector2 pos, string s, int size, Color color, Font? f = null, float maxW = -1f, HorizontalAlignment align = HorizontalAlignment.Left)
    {
        f ??= Body;
        if (string.IsNullOrEmpty(s)) return 0f;
        int px = Scaled(size);
        if (maxW > 0f)
            while (px > FloorPx(size) && f.GetStringSize(s, HorizontalAlignment.Left, -1, px).X > maxW) px--;
        return TextPx(c, pos, s, px, color, f, maxW, align);
    }

    /// <summary>
    /// One pixel size for a set of labels that sit side by side (role words in select): the largest, from the scaled
    /// <paramref name="size"/> down to <see cref="MinPx"/>, at which every one fits <paramref name="maxW"/>, so they match.
    /// </summary>
    public static int CommonPx(IEnumerable<string> labels, int size, float maxW, Font? f = null)
    {
        f ??= Body;
        var list = labels.ToList();
        int px = Scaled(size);
        while (px > FloorPx(size) && list.Any(s => f.GetStringSize(s, HorizontalAlignment.Left, -1, px).X > maxW)) px--;
        return px;
    }

    /// <summary>Draw text at an exact pixel size from <see cref="CommonPx"/> (no further scaling).</summary>
    public static float TextAt(CanvasItem c, Vector2 pos, string s, int px, Color color, Font? f = null, float maxW = -1f, HorizontalAlignment align = HorizontalAlignment.Left)
        => string.IsNullOrEmpty(s) ? 0f : TextPx(c, pos, s, px, color, f ?? Body, maxW, align);

    /// <summary>Draw text at an exact pixel size (already scaled); with <paramref name="maxW"/> it trims with "…" as a last resort.</summary>
    private static float TextPx(CanvasItem c, Vector2 pos, string s, int px, Color color, Font f, float maxW, HorizontalAlignment align)
    {
        bool trimmed = false;
        if (maxW > 0f && px <= MinPx && f.GetStringSize(s, HorizontalAlignment.Left, -1, px).X > maxW && NarrowOf(f) is Font narrow)
            f = narrow; // at the floor and still too wide: the semi-condensed face (reflow step 2b)
        if (maxW > 0f)
        {
            string fit = FitAt(s, px, f, maxW);
            trimmed = fit != s;
            s = fit;
        }
        float w = f.GetStringSize(s, HorizontalAlignment.Left, -1, px).X;
        float x = align switch
        {
            HorizontalAlignment.Center when maxW > 0f => pos.X + (maxW - w) * 0.5f,
            HorizontalAlignment.Right when maxW > 0f => pos.X + maxW - w,
            _ => pos.X,
        };
        // Letters are made at the size they have in the window (not at the 800-tall layout's and then stretched), and stand on
        // a whole pixel: either way round they'd be soft (playtest 2026-12-30).
        float k = c is UiCanvas u ? u.DesignScale : 1f, off = c is UiCanvas v ? v.Offset.Y : 0f, y = pos.Y + f.GetAscent(px);
        c.DrawString(f, new Vector2(x, (MathF.Round(off + y * k) - off) / k), s, HorizontalAlignment.Left, -1, px, color, oversampling: k);
        if (Probe != null && color.A > 0.05f) Probe.Text(c, new Rect2(x, pos.Y, w, f.GetHeight(px)), s, trimmed, _glyphText ? 0 : px);
        return w;
    }

    [ThreadStatic] private static bool _glyphText;

    /// <summary>
    /// A letter or digit that is part of a pictogram (a pad button's letter, a key cap, a mode badge's tier): drawn at
    /// <paramref name="size"/> scaled by the text size but not raised to the floor, which covers text, not glyphs
    /// (design-system §3.1 vs §2.3 <c>icon.min</c>). Centred in a box <paramref name="w"/> × <paramref name="h"/>.
    /// </summary>
    public static float GlyphLabel(CanvasItem c, Vector2 pos, float w, float h, string s, int size, Color color, Font? f = null)
    {
        f ??= Bold;
        int px = TextScale == 1f ? size : (int)MathF.Round(size * TextScale);
        _glyphText = true;
        try { return TextPx(c, new Vector2(pos.X, pos.Y + (h - f.GetHeight(px)) * 0.5f), s, px, color, f, w, HorizontalAlignment.Center); }
        finally { _glyphText = false; }
    }

    /// <summary>The width of a <see cref="GlyphLabel"/>.</summary>
    public static float GlyphLabelWidth(string s, int size, Font? f = null) =>
        (f ?? Bold).GetStringSize(s, HorizontalAlignment.Left, -1, TextScale == 1f ? size : (int)MathF.Round(size * TextScale)).X;

    /// <summary>
    /// Text laid out in a box: wrapped <see cref="Lines"/> at pixel size <see cref="Px"/> with line pitch <see cref="Pitch"/>.
    /// <see cref="Fits"/> is false when even <see cref="MinPx"/> needs more lines than the box holds (the last line is then
    /// trimmed: callers move the text to a modal or a page instead, ui-ux §20.7.4 rule 2).
    /// </summary>
    public sealed record Block(List<string> Lines, int Px, float Pitch, bool Fits, Font Font)
    {
        public float Height => Lines.Count * Pitch;
    }

    /// <summary>The line pitch for an exact pixel size (22 px → 26).</summary>
    public static float PitchPx(int px) => MathF.Ceiling(px * 1.18f);

    /// <summary>
    /// Lay <paramref name="s"/> out in a box <paramref name="maxW"/> wide and <paramref name="maxH"/> tall (and at most
    /// <paramref name="maxLines"/> lines): the scaled size first, then smaller sizes down to <see cref="MinPx"/>, wrapping
    /// at word breaks; a word wider than the box counts as not fitting at that size (ui-ux §20.7.4 reflow rule 1).
    /// </summary>
    public static Block Layout(string s, int size, float maxW, float maxH, Font? f = null, int maxLines = 99, float restW = -1f, float lineK = 1.18f)
    {
        f ??= Body;
        Block? fitted = LayoutIn(s, size, maxW, maxH, f, maxLines, restW, lineK, out Block cut);
        if (fitted != null) return fitted;
        // Reflow step 2b: nothing fits down to the floor; try the semi-condensed face before cutting.
        if (NarrowOf(f) is Font n && LayoutIn(s, size, maxW, maxH, n, maxLines, restW, lineK, out _) is Block narrow) return narrow;
        return cut;
    }

    private static Block? LayoutIn(string s, int size, float maxW, float maxH, Font f, int maxLines, float restW, float lineK, out Block cut)
    {
        cut = null!;
        for (int px = Scaled(size); px >= FloorPx(size); px--)
        {
            float pitch = MathF.Ceiling(px * lineK);
            int lines = Math.Min((int)((maxH + 0.5f) / pitch), maxLines); // 0 when even one line is taller than the box
            List<string>? wrapped = WrapPx(s, px, maxW, f, restW: restW);
            if (wrapped != null && wrapped.Count <= lines) return new Block(wrapped, px, pitch, true, f);
            if (px == FloorPx(size))
            {
                lines = Math.Max(1, lines);
                List<string> forced = WrapPx(s, px, maxW, f, force: true, restW: restW)!;
                if (forced.Count > lines) { forced[lines - 1] = FitAt(string.Join(" ", forced.Skip(lines - 1)), px, f, lines > 1 && restW > 0 ? restW : maxW); forced.RemoveRange(lines, forced.Count - lines); }
                cut = new Block(forced, px, pitch, false, f);
            }
        }
        return null;
    }

    /// <summary>Draw a laid-out block (line by line from <paramref name="pos"/>); returns its height. <paramref name="restW"/>: the width of lines after the first.</summary>
    public static float Draw(CanvasItem c, Vector2 pos, Block b, Color color, float maxW, HorizontalAlignment align = HorizontalAlignment.Left, float restW = -1f)
    {
        float y = pos.Y;
        for (int i = 0; i < b.Lines.Count; i++) { TextPx(c, new Vector2(pos.X, y), b.Lines[i], b.Px, color, b.Font, i > 0 && restW > 0 ? restW : maxW, align); y += b.Pitch; }
        return b.Height;
    }

    /// <summary>Lay out and draw in one step (see <see cref="Layout"/>); returns the height used.</summary>
    public static float Para(CanvasItem c, Vector2 pos, string s, int size, Color color, float maxW, float maxH, Font? f = null, int maxLines = 99, HorizontalAlignment align = HorizontalAlignment.Left)
        => Draw(c, pos, Layout(s, size, maxW, maxH, f, maxLines), color, maxW, align);

    /// <summary>Word-wrap at an exact pixel size; null when one word alone is wider than the box (unless <paramref name="force"/>).</summary>
    private static List<string>? WrapPx(string s, int px, float maxW, Font f, bool force = false, float restW = -1f)
    {
        var lines = new List<string>();
        string line = "";
        foreach (string word in s.Split(' '))
        {
            float w = lines.Count > 0 && restW > 0 ? restW : maxW;
            if (!force && f.GetStringSize(word, HorizontalAlignment.Left, -1, px).X > (restW > 0 ? MathF.Min(maxW, restW) : maxW)) return null;
            string next = line.Length == 0 ? word : line + " " + word;
            if (line.Length > 0 && f.GetStringSize(next, HorizontalAlignment.Left, -1, px).X > w) { lines.Add(line); line = word; }
            else line = next;
        }
        if (line.Length > 0) lines.Add(line);
        return lines;
    }

    /// <summary>The self-test's text-fit probe (Issue 9 AC, QA G14): set it and every text and opaque box drawn is recorded.</summary>
    public static FitProbe? Probe { get; set; }

    /// <summary>Text centred vertically in a row of height <paramref name="h"/>.</summary>
    public static float TextMid(CanvasItem c, Vector2 pos, float h, string s, int size, Color color, Font? f = null, float maxW = -1f, HorizontalAlignment align = HorizontalAlignment.Left)
    {
        f ??= Body;
        float lineH = f.GetHeight(Scaled(size));
        return Text(c, new Vector2(pos.X, pos.Y + (h - lineH) * 0.5f), s, size, color, f, maxW, align);
    }

    /// <summary>Trim <paramref name="s"/> with "…" to fit <paramref name="maxW"/> at a design size (scaled).</summary>
    public static string Fit(string s, int size, Font f, float maxW) => FitAt(s, Scaled(size), f, maxW);

    private static string FitAt(string s, int size, Font f, float maxW)
    {
        if (f.GetStringSize(s, HorizontalAlignment.Left, -1, size).X <= maxW) return s;
        for (int n = s.Length - 1; n > 0; n--)
        {
            string t = s[..n].TrimEnd() + "…";
            if (f.GetStringSize(t, HorizontalAlignment.Left, -1, size).X <= maxW) return t;
        }
        return "…";
    }

    /// <summary>Word-wrap into at most <paramref name="maxLines"/> lines (the last one trimmed with "…").</summary>
    public static List<string> Wrap(string s, int size, float maxW, int maxLines = 99, Font? f = null)
    {
        f ??= Body;
        var lines = new List<string>();
        string line = "";
        foreach (string word in s.Split(' '))
        {
            string next = line.Length == 0 ? word : line + " " + word;
            if (line.Length > 0 && Width(next, size, f) > maxW)
            {
                lines.Add(line);
                line = word;
                if (lines.Count == maxLines) break;
            }
            else line = next;
        }
        if (lines.Count < maxLines && line.Length > 0) lines.Add(line);
        else if (lines.Count == maxLines && line.Length > 0) lines[^1] = Fit(lines[^1] + " " + line, size, f, maxW);
        return lines;
    }

    // ------------------------------------------------------------------ shapes

    public static void Box(CanvasItem c, Rect2 r, Color fill, Color? border = null, float bw = 0f, int radius = 6)
    {
        Box_.BgColor = fill;
        Box_.SetBorderWidthAll((int)MathF.Round(bw));
        Box_.BorderColor = border ?? Colors.Transparent;
        Box_.SetCornerRadiusAll(radius);
        Box_.AntiAliasing = true;
        Box_.DrawCenter = fill.A > 0f;
        c.DrawStyleBox(Box_, r);
        if (Probe != null && fill.A >= 0.9f) Probe.Cover(c, r);
    }

    public static void Frame(CanvasItem c, Rect2 r, Color border, float bw, int radius = 6) => Box(c, r, Colors.Transparent, border, bw, radius);

    /// <summary>A thin progress bar: dark track, filled share.</summary>
    public static void Bar(CanvasItem c, Rect2 r, float share, Color fill, Color? track = null)
    {
        c.DrawRect(r, track ?? BarTrack);
        c.DrawRect(new Rect2(r.Position, new Vector2(r.Size.X * Math.Clamp(share, 0f, 1f), r.Size.Y)), fill);
    }

    // ------------------------------------------------------------------ glyphs

    /// <summary>A controller button glyph (Xbox layout colours, ui-theme.json <c>pad.*</c>) or a keyboard key cap. Returns its width.</summary>
    public static float Button(CanvasItem c, Vector2 pos, string key, bool keyboard, int size = 26)
    {
        Color ink = Theme.C(UiTokens.Ink);
        if (Picture(key, keyboard)) return ButtonPicture(c, pos, key, size, ink);
        if (keyboard)
        {
            string k = KeyName(key);
            float w = MathF.Max(size, GlyphLabelWidth(k, size - 10) + 12);
            Box(c, new Rect2(pos, new Vector2(w, size)), PadCap, null, 0, 5);
            GlyphLabel(c, pos, w, size, k, size - 10, ink);
            return w;
        }
        Color col = key switch { "A" => PadA, "B" => PadB, "X" => PadX, "Y" => PadY, _ => PadCap };
        if (key.Length == 1)
        {
            c.DrawCircle(pos + new Vector2(size, size) * 0.5f, size * 0.5f, col);
            GlyphLabel(c, pos, size, size, key, size - 10, ink);
            return size;
        }
        float pw = GlyphLabelWidth(key, size - 12) + 14;
        Box(c, new Rect2(pos, new Vector2(pw, size)), col, null, 0, size / 2);
        GlyphLabel(c, pos, pw, size, key, size - 12, ink);
        return pw;
    }

    /// <summary>Buttons with a picture instead of a name: the pad's View and Menu (as printed on them), its sticks, and the mouse.</summary>
    private static bool Picture(string key, bool keyboard) => keyboard ? key is "LMB" or "RMB" or "Mouse" : key is "View" or "Start" or "LS" or "RS";

    private static float ButtonPicture(CanvasItem c, Vector2 pos, string key, int size, Color ink)
    {
        float u = size / 26f;
        Vector2 mid = pos + new Vector2(size, size) * 0.5f;
        switch (key)
        {
            case "LMB": case "RMB": case "Mouse":
                var body = new Rect2(mid.X - 7.5f * u, pos.Y + 2 * u, 15 * u, 22 * u);
                Box(c, body, PadCap, null, 0, (int)(7 * u));
                if (key != "Mouse") Box(c, new Rect2(key == "LMB" ? body.Position.X + 1.5f * u : mid.X + 0.75f * u, body.Position.Y + 1.5f * u, 5.25f * u, 8 * u), PadB, null, 0, (int)(3 * u));
                c.DrawLine(new Vector2(mid.X, body.Position.Y), new Vector2(mid.X, body.Position.Y + 10 * u), ink, 1.5f * u);
                c.DrawLine(new Vector2(body.Position.X, body.Position.Y + 10 * u), new Vector2(body.End.X, body.Position.Y + 10 * u), ink, 1.5f * u);
                return size;
            case "LS": case "RS": // a stick from above: its rim, its cap with the side's letter
                c.DrawArc(mid, size * 0.46f, 0, Mathf.Tau, 28, PadCap, 2f * u, true);
                c.DrawCircle(mid, size * 0.36f, PadCap);
                GlyphLabel(c, pos, size, size, key[..1], size - 12, ink);
                return size;
        }
        c.DrawCircle(mid, size * 0.5f, PadCap);
        if (key == "Start") // ≡
            for (int i = -1; i <= 1; i++) c.DrawLine(mid + new Vector2(-6 * u, i * 4 * u), mid + new Vector2(6 * u, i * 4 * u), ink, 2f * u);
        else // View: two windows
        {
            Frame(c, new Rect2(mid + new Vector2(-6.5f, -5.5f) * u, new Vector2(9, 7.5f) * u), ink, 1.7f * u, 1);
            var front = new Rect2(mid + new Vector2(-2.5f, -1.5f) * u, new Vector2(9, 7.5f) * u);
            c.DrawRect(front, PadCap);
            Frame(c, front, ink, 1.7f * u, 1);
        }
        return size;
    }

    /// <summary>The keyboard key for a break/select role (ui-ux §7, §6.6).</summary>
    public static string KeyName(string padKey) => padKey switch
    {
        "A" => "Enter", "B" => "Bksp", "X" => "L", "Y" => "Tab", "LB" => "Q", "RB" => "E", "View" => "C", "Start" => "Esc", _ => padKey,
    };

    /// <summary>Whether to show keys rather than pad buttons. No device in particular (a menu the game opened itself, a demo): whatever was used last.</summary>
    public static bool IsKeyboard(DeviceId? d) => (d ?? LastUsed) is DeviceId known ? known.Kind == DeviceKind.KeyboardMouse : Input.GetConnectedJoypads().Count == 0;

    /// <summary>The device someone pressed a button on last, or null before the first press.</summary>
    public static DeviceId? LastUsed { get; private set; }

    /// <summary>Per frame: notes which device is in use. A stick counts only when pushed (drift never switches the button pictures).</summary>
    public static void WatchDevices()
    {
        foreach (int p in Input.GetConnectedJoypads())
        {
            bool used = MathF.Abs(Input.GetJoyAxis(p, JoyAxis.LeftX)) > 0.6f || MathF.Abs(Input.GetJoyAxis(p, JoyAxis.LeftY)) > 0.6f;
            for (var b = JoyButton.A; b <= JoyButton.DpadRight && !used; b++) used = Input.IsJoyButtonPressed(p, b);
            if (used) { LastUsed = DeviceId.Pad(p); return; }
        }
        if (Input.IsMouseButtonPressed(MouseButton.Left) || Input.IsMouseButtonPressed(MouseButton.Right) || Input.IsAnythingPressed()) LastUsed = DeviceId.KeyboardMouse;
    }

    /// <summary>Help text that names pad buttons ("Hold View", "LB and RB"), with their keys for a keyboard player.</summary>
    public static string ForDevice(string text, bool keyboard) => !keyboard ? text
        : System.Text.RegularExpressions.Regex.Replace(text, @"\b(LB|RB|View|Start)\b", m => KeyName(m.Value));

    /// <summary>
    /// A device's key for per-device settings (Tips, round 3): "kbm", or a pad's index plus its model GUID (identical
    /// pads share a GUID, so the index tells them apart within a session); "none" for no device (demo, scripted runs).
    /// </summary>
    public static string DeviceKey(DeviceId? d) => d switch
    {
        { Kind: DeviceKind.KeyboardMouse } => "kbm",
        { Kind: DeviceKind.Pad } p => Input.GetJoyGuid(p.Index) is { Length: > 0 } g ? $"pad{p.Index}-{g}" : $"pad{p.Index}",
        _ => "none",
    };

    /// <summary>
    /// A hint bar: [glyph label] pairs left to right, fitted to <paramref name="maxX"/>: gaps tighten first, then the
    /// least important hints go (View/Build, then the LB/RB pair), then trailing ones. Never cut mid-label. Returns the end x.
    /// </summary>
    public static float Hints(CanvasItem c, Vector2 pos, float h, IEnumerable<(string Key, string Label)> items, bool keyboard, int size = 20, float maxX = float.MaxValue)
    {
        int glyph = Math.Min(26, (int)h - 4);
        items = InOrder(items);
        // The drop order is pure layout maths (Evolve.Ui.Kit.HintBarLayout, N1 Issue 21); widths come from the font here.
        float HintWidth(Evolve.Ui.Kit.Hint i)
        {
            float w = 0;
            if (i.IsHold) w += Width("hold", size - 4) + 4;
            if (i.Button.Length > 0) w += ButtonWidth(i.Button, keyboard, glyph) + 6;
            return w + (i.Label.Length > 0 ? Width(i.Label, size) : 0);
        }
        (List<Evolve.Ui.Kit.Hint> kept, float gap) = Evolve.Ui.Kit.HintBarLayout.Fit(items.Select(i => new Evolve.Ui.Kit.Hint(i.Key, i.Label)), HintWidth, maxX - pos.X);
        var list = kept.Select(i => (i.Key, i.Label)).ToList();
        float x = pos.X;
        foreach ((string key, string label) in list)
        {
            float y = pos.Y + (h - glyph) * 0.5f, from = x;
            if (key.StartsWith("hold ", StringComparison.Ordinal))
            {
                x += TextMid(c, new Vector2(x, pos.Y), h, "hold", size - 4, Txt2) + 4;
                x += Button(c, new Vector2(x, y), key[5..], keyboard, glyph) + 6;
            }
            else if (key.Length > 0) x += Button(c, new Vector2(x, y), key, keyboard, glyph) + 6;
            if (label.Length > 0) x += TextMid(c, new Vector2(x, pos.Y), h, label, size, Txt2);
            if (keyboard && MenuMouse.Painting is MenuMouse mouse)
            {
                var all = new Rect2(from - 4, pos.Y, x - from + 8, h);
                if (key.Length > 0) mouse.Key(all, key);
                else if (label.StartsWith("◀▶", StringComparison.Ordinal)) mouse.Arrows(all, 4 + Width("◀", size));
                else if (label.StartsWith('↓')) mouse.Key(all, "Down");
            }
            x += Paired(key, label) ? Evolve.Ui.Kit.HintBarLayout.PairGap : gap; // LB sits against RB: one pair, one label (review U17)
        }
        return x;
    }

    /// <summary>Buttons always come in one order: A, B, X, Y, moving around, LB RB, View, Start.</summary>
    public static IEnumerable<(string Key, string Label)> InOrder(IEnumerable<(string Key, string Label)> hints) => hints.OrderBy(i => (i.Key.StartsWith("hold ", StringComparison.Ordinal) ? i.Key[5..] : i.Key) switch
    {
        "A" => 0, "B" => 1, "X" => 2, "Y" => 3, "LB" or "RB" => 5, "View" => 6, "Start" => 7, _ => 4,
    });

    /// <summary>An unlabelled LB drawn tight against the RB after it, so the two read as one control (Evolve.Ui.Kit.HintBarLayout.PairGap).</summary>
    private static bool Paired(string key, string label) => Evolve.Ui.Kit.HintBarLayout.Paired(new Evolve.Ui.Kit.Hint(key, label));

    public static float ButtonWidth(string key, bool keyboard, int size)
    {
        if (Picture(key, keyboard)) return size;
        if (keyboard) return MathF.Max(size, GlyphLabelWidth(KeyName(key), size - 10) + 12);
        return key.Length == 1 ? size : GlyphLabelWidth(key, size - 12) + 14;
    }

    /// <summary>
    /// Draw the glyph <paramref name="name"/> (glyphs.json) in a square of side <paramref name="s"/> at <paramref name="pos"/>
    /// (top-left), tinted <paramref name="col"/>; two-tone reaction glyphs take their element colours as <paramref name="a"/>, <paramref name="b"/>.
    /// </summary>
    public static void Draw(CanvasItem c, string name, Vector2 pos, float s, Color col, Color? a = null, Color? b = null)
    {
        if (string.IsNullOrEmpty(name)) return;
        if (Probe != null && col.A > 0.05f) Probe.Text(c, new Rect2(pos + new Vector2(s, s) * 0.15f, new Vector2(s, s) * 0.7f), $"[{name}]", false);
        GlyphAtlas.Draw(c, name, pos, s, col, a, b);
    }

    public static string ModeIcon(IReadOnlyCollection<string> tags) =>
        Has(tags, EngineTags.ModeHybrid) ? G.Hybrid : Has(tags, EngineTags.ModeAimed) ? G.Aimed : G.Auto;

    public static string ModeWord(IReadOnlyCollection<string> tags) =>
        Has(tags, EngineTags.ModeHybrid) ? "HYBRID" : Has(tags, EngineTags.ModeAimed) ? "AIMED" : "AUTO";

    public static bool IsEvolved(IReadOnlyCollection<string> tags) => Has(tags, EngineTags.TierEvolved);

    /// <summary>MELEE / RANGED / MELEE + RANGED from the weapon's delivery tags (registries/tags.json <c>reach</c>; C3, user 2026-11-13).</summary>
    public static string Reach(ContentSet c, IReadOnlyCollection<string> tags)
    {
        var reaches = tags.Where(t => t.StartsWith("delivery:", StringComparison.Ordinal)).Select(t => c.Tags.Def(t)?.Reach ?? "ranged").Distinct().OrderBy(r => r, StringComparer.Ordinal).ToList();
        return reaches.Count == 0 ? "RANGED" : string.Join(" + ", reaches).ToUpperInvariant();
    }

    /// <summary>How the weapon hits ("beam", "orbit"): its delivery tag.</summary>
    public static string Delivery(WeaponDef wd) =>
        wd.Tags.FirstOrDefault(x => x.StartsWith("delivery:", StringComparison.Ordinal))?[9..] ?? "projectile";

    /// <summary>"Ranged beam · 1.5 attacks/s · 15 m" (the shop's line for a weapon with no text, and the codex).</summary>
    public static string WeaponStats(ContentSet c, WeaponDef wd)
    {
        string reach = Reach(c, wd.Tags).ToLowerInvariant();
        return FormattableString.Invariant($"{char.ToUpperInvariant(reach[0])}{reach[1..]} {Delivery(wd)} · {wd.Stats.AttacksPerSecond:0.##} attacks/s · {wd.Stats.Range:0.#} m");
    }

    /// <summary>The weapon's family words ("Tech", "Bio + Melee").</summary>
    public static string FamilyWord(ContentSet c, IReadOnlyCollection<string> tags) =>
        string.Join(" + ", tags.Where(t => t.StartsWith("family:", StringComparison.Ordinal))
            .Select(t => c.Tags.Def(t)?.Display is { Length: > 0 } d ? d : char.ToUpperInvariant(t[7]) + t[8..]));

    /// <summary>"Tech: Drones and devices: coils, mines and turrets" (the first family with a blurb), or "".</summary>
    public static string FamilyLine(ContentSet c, IReadOnlyCollection<string> tags)
    {
        foreach (string t in tags.Where(t => t.StartsWith("family:", StringComparison.Ordinal)))
            if (c.Tags.Def(t) is TagValueDef d && d.Blurb.Length > 0) return $"{(d.Display.Length > 0 ? d.Display : d.Id)}: {d.Blurb}";
        return "";
    }

    /// <summary>An element's glyph (data: <c>elements.json</c> <c>glyph</c>, drawn from glyphs.json) and core colour; a plain dot when its glyph isn't in the atlas.</summary>
    public static (string Icon, Color Color) ElementIcon(string? elementTag)
    {
        if (elementTag == null || Content?.ElementForTag(elementTag) is not ElementDef e) return (G.None, Txt);
        return (Theme.Glyphs.Has(e.Glyph) ? e.Glyph! : G.Circle, Theme.Hex(e.Color, Txt));
    }

    /// <summary>An element's verb (interactions.md §16.2 F1: "Burn", "Freeze"), or "" (no element, or no verb in data).</summary>
    public static string ElementVerb(string? elementTag) =>
        elementTag != null && Content?.ElementForTag(elementTag) is ElementDef e ? e.Verb ?? "" : "";

    /// <summary>"Thermal · Burn" (the element's name and verb), or just the name when it has no verb.</summary>
    public static string ElementWords(ElementDef e) => string.IsNullOrWhiteSpace(e.Verb) ? e.Display : $"{e.Display} · {e.Verb}";

    /// <summary>
    /// An element mark (build legibility round 3, "colour means element"): a hexagon in the element's colour with its
    /// glyph in ink. Native = solid; <paramref name="filled"/> (given by a mutation or the character) = striped.
    /// Only things that hit carry a hex; strains are white rings (<see cref="TagMark"/>).
    /// </summary>
    public static void Element(CanvasItem c, string? elementTag, Vector2 pos, float s, bool filled = false)
    {
        (string icon, Color col) = ElementIcon(elementTag);
        if (icon.Length == 0) return;
        Vector2[] hex = Hex(pos, s);
        if (!filled)
        {
            c.DrawColoredPolygon(hex, col); // the weapon's own element: a solid hex, ink glyph
            Draw(c, icon, pos + new Vector2(s, s) * 0.2f, s * 0.6f, Ink);
            return;
        }
        // Filled by a mutation or character (review 2026-12-13 U6): a hollow hex — dark inside, coloured diagonal stripes,
        // a bold coloured rim — so it reads apart from a solid one at 16 px and in greyscale. The glyph is white.
        c.DrawColoredPolygon(hex, HexHollow);
        Color stripe = col with { A = 0.55f };
        float step = MathF.Max(3.5f, s * 0.26f), lw = MathF.Max(1.5f, s * 0.1f);
        for (float d = -s; d < s * 2; d += step)
            foreach (Vector2[] seg in Geometry2D.IntersectPolylineWithPolygon(new Vector2[] { pos + new Vector2(d, s), pos + new Vector2(d + s, 0) }, hex))
                if (seg.Length >= 2) c.DrawLine(seg[0], seg[^1], stripe, lw);
        c.DrawPolyline([.. hex, hex[0]], col, MathF.Max(1.5f, s * 0.11f), true);
        Draw(c, icon, pos + new Vector2(s, s) * 0.22f, s * 0.56f, Txt);
    }

    /// <summary>A pointy-top hexagon filling an <paramref name="s"/> × <paramref name="s"/> box.</summary>
    public static Vector2[] Hex(Vector2 pos, float s)
    {
        Vector2 m = pos + new Vector2(s, s) * 0.5f;
        float rx = s * 0.47f, ry = s * 0.5f;
        var v = new Vector2[6];
        for (int i = 0; i < 6; i++)
        {
            float a = i * Mathf.Tau / 6 - Mathf.Pi / 2;
            v[i] = m + new Vector2(MathF.Cos(a) * rx, MathF.Sin(a) * ry);
        }
        return v;
    }

    /// <summary>
    /// Body-slot icon (ui-ux §2, user 2026-11-06: icons, never H/A/T/L): a 24×32 silhouette, one region filled. With
    /// <paramref name="occupied"/> it is the body map: every occupied slot filled, empty ones dashed.
    /// </summary>
    public static float BodySlot(CanvasItem c, Vector2 pos, float h, string? slot, IReadOnlyCollection<string>? occupied = null)
    {
        float k = h / 32f;
        Color on = Txt, off = GlyphDim;
        void Region(string name, Rect2 r)
        {
            r = new Rect2(pos + r.Position * k, r.Size * k);
            bool filled = occupied != null ? occupied.Contains(name) : slot == name;
            if (filled) Box(c, r, on, null, 0, (int)(2 * k));
            else if (occupied != null) DashedRect(c, r, off);
            else Box(c, r, Colors.Transparent, off, MathF.Max(1f, 1.5f * k), (int)(2 * k));
        }
        // The silhouette's regions follow the registry's slot order: head, arms, torso, legs (tags.json "slot").
        IReadOnlyList<string> slots = BodySlots;
        string S(int i) => i < slots.Count ? slots[i] : "";
        Vector2 headC = pos + new Vector2(12, 5) * k;
        bool headOn = occupied != null ? occupied.Contains(S(0)) : slot == S(0);
        if (headOn) c.DrawCircle(headC, 4 * k, on);
        else c.DrawArc(headC, 4 * k, 0, Mathf.Tau, 16, off, MathF.Max(1f, 1.5f * k), true);
        Region(S(2), new Rect2(7, 10, 10, 11));
        Region(S(1), new Rect2(2, 10, 4, 11));
        Region(S(1), new Rect2(18, 10, 4, 11));
        Region(S(3), new Rect2(7, 22, 4.5f, 9));
        Region(S(3), new Rect2(12.5f, 22, 4.5f, 9));
        return 24 * k;
    }

    private static void DashedRect(CanvasItem c, Rect2 r, Color col)
    {
        Vector2 a = r.Position, b = r.Position + new Vector2(r.Size.X, 0), d = r.Position + new Vector2(0, r.Size.Y), e = r.End;
        foreach ((Vector2 from, Vector2 to) in new[] { (a, b), (b, e), (e, d), (d, a) })
            c.DrawDashedLine(from, to, col, 1f, 2f);
    }

    /// <summary>The width <see cref="BodySlot"/> draws at height <paramref name="h"/>.</summary>
    public static float BodySlotWidth(float h) => 24 * h / 32f;

    public static string SlotWord(string? slot) => slot != null && slot.IndexOf(':') is int i && i > 0 ? slot[(i + 1)..].ToUpperInvariant() : "";

    /// <summary>The implant body slots as tags, in registry order (the silhouette draws the first four).</summary>
    public static IReadOnlyList<string> BodySlots =>
        Content?.Tags.Values("slot").Select(v => "slot:" + v).ToList() ?? (IReadOnlyList<string>)[];

    private static bool Has(IReadOnlyCollection<string> tags, string t)
    {
        foreach (string x in tags) if (x == t) return true;
        return false;
    }
}

/// <summary>
/// A full-window Control that draws a screen in design pixels: 800 tall, scaled to the window height (or to 1280 wide
/// when the window is narrower than 16:10). <see cref="Center"/> screens (break, select) keep a 1280-wide layout centred
/// in the window; HUD screens use the whole window (<see cref="DesignSize"/>) and anchor to its edges.
/// </summary>
public sealed partial class UiCanvas : Control
{
    private readonly Action<UiCanvas> _paint;

    public UiCanvas(Action<UiCanvas> paint)
    {
        _paint = paint;
        MouseFilter = MouseFilterEnum.Ignore;
        SetAnchorsPreset(LayoutPreset.FullRect);
    }

    public float DesignScale { get; private set; } = 1f;
    public Vector2 Offset { get; private set; }

    /// <summary>True: a 1280×800 layout centred in the window. False: the whole window, see <see cref="DesignSize"/>.</summary>
    public bool Center { get; init; } = true;

    /// <summary>The window in design pixels (1280×800 at 16:10; about 1422×800 at 16:9).</summary>
    public Vector2 DesignSize { get; private set; } = new(Ui.W, Ui.H);

    public override void _Draw()
    {
        Vector2 size = GetViewportRect().Size;
        DesignScale = MathF.Min(size.X / Ui.W, size.Y / Ui.H);
        DesignSize = size / DesignScale;
        Offset = Center ? new Vector2((size.X - Ui.W * DesignScale) * 0.5f, (size.Y - Ui.H * DesignScale) * 0.5f).Round() : Vector2.Zero;
        DrawSetTransform(Offset, 0f, new Vector2(DesignScale, DesignScale));
        _paint(this);
    }

    /// <summary>A point in window pixels → design space (for in-world anchors such as HP bars).</summary>
    public Vector2 ToDesign(Vector2 window) => (window - Offset) / DesignScale;
}
