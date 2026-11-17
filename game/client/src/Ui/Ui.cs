using System;
using System.Collections.Generic;
using System.Linq;
using Evolve.Core.Content;
using Evolve.Core.Input;
using Godot;

namespace Evolve.Client.Ui;

/// <summary>Vector icons drawn with primitives, so no screen depends on a font having the glyph (Deck fonts differ).</summary>
public enum Icon
{
    None, Circle, Triangle, Square, Diamond,      // player shapes (ui-ux §2)
    Auto, Aimed, Hybrid, Item, Stat, Serum, Implant, // badges
    Cryo, Shock, Thermal, Toxic,                  // element glyphs
    Coin, Star, Chain, Lock, Check, Ban, Reroll, Evolved,
    Unlock, Flag, Chip,                           // M4: open shackle (affordable), challenge ⚑, research data {rd} (ui-ux §20.1)
    Bullet, Blade, Leaf, Gear,                    // F14 family pictograms (ui-ux §21.2; drawn in a tag outline)
    Shard, Coil, Fiber, Neuron,                   // F14 strain pictograms (drawn dark on the strain chip)
    Link,                                         // F14 pairing mark ○–○
}

/// <summary>
/// The code-built UI kit (ui-ux.md §1–§2): design space is 1280×800 (Steam Deck); <see cref="UiCanvas"/> scales it to
/// the window by height. Colours are tokens here; player colours come from <see cref="WorldView.PlayerColors"/>.
/// </summary>
public static partial class Ui
{
    public const float W = 1280f, H = 800f;

    public static readonly Color Txt = new("#F2F2F2");
    public static readonly Color Txt2 = new("#A8ADB8");
    public static readonly Color Off = new("#6B7080");
    public static readonly Color Panel = new(0.055f, 0.059f, 0.078f, 0.92f);
    public static readonly Color ModalBg = new(0.067f, 0.082f, 0.106f, 0.96f);
    public static readonly Color Card = new("#1b2029");
    public static readonly Color CardItem = new("#1e1f27");
    public static readonly Color CardLine = new("#2e3644");
    public static readonly Color Tile = new("#161b23");
    public static readonly Color Rule = new("#2c333e");
    public static readonly Color Strip = new(0.055f, 0.059f, 0.078f, 0.92f);

    private static readonly Color PadA = new("#5fbf6e"), PadB = new("#e0705f"), PadX = new("#4f9de0"), PadY = new("#e6c84a");

    // System fonts only (no font files to license or download); Godot falls back per glyph when one is missing.
    public static readonly Font Body = new SystemFont { FontNames = ["Bahnschrift", "Segoe UI", "DejaVu Sans", "Noto Sans"], FontWeight = 400 };
    public static readonly Font Bold = new SystemFont { FontNames = ["Bahnschrift", "Segoe UI", "DejaVu Sans", "Noto Sans"], FontWeight = 700 };

    private static readonly StyleBoxFlat Box_ = new();

    public static Color PlayerColor(int slot) => WorldView.PlayerColors[slot];

    /// <summary>The loaded content (set once at startup): element glyphs and colours, body slots come from its registries.</summary>
    public static ContentSet? Content { get; set; }
    /// <summary>A weapon's short tile name (break tiles, results). TBD: a <c>short</c> field on weapons (content as data).</summary>
    public static string ShortName(string display) => display.Replace("Security ", "").Replace("Cryo Mine Layer", "Mine Layer");

    public static Icon Shape(int slot) => slot switch { 0 => Icon.Circle, 1 => Icon.Triangle, 2 => Icon.Square, _ => Icon.Diamond };

    // ------------------------------------------------------------------ text

    /// <summary>The text size setting (ui-ux §20.7.4, Q-117: 1.0 / 1.15 / 1.3): every size passed to the text calls is scaled by it.</summary>
    public static float TextScale { get; set; } = 1f;

    /// <summary>A design font size at the current text size.</summary>
    public static int Scaled(int size) => TextScale == 1f ? size : (int)MathF.Round(size * TextScale);

    /// <summary>A design distance that follows the text (a line pitch, a row offset), scaled by the text size; exact at 100%.</summary>
    public static float Pitch(float px) => TextScale == 1f ? px : MathF.Round(px * TextScale);

    /// <summary>
    /// How many lines of pitch <paramref name="pitch"/> fit between <paramref name="top"/> and <paramref name="bottom"/>
    /// (at least 1, at most <paramref name="max"/>): longer text then ends in "…" (ui-ux §20.7.4 reflow rule 3).
    /// </summary>
    public static int LinesIn(float top, float bottom, float pitch, int max) => Math.Clamp((int)((bottom - top + 0.5f) / MathF.Max(1f, pitch)), 1, max);

    /// <summary>The line pitch for a font size at the current text size (24 px text → 28 px at 100%).</summary>
    public static float LineH(int size) => MathF.Ceiling(size * 1.17f * TextScale);

    /// <summary>The width of <paramref name="s"/> at a design size without the text size (what a box was laid out for).</summary>
    public static float BaseWidth(string s, int size, Font? f = null) => (f ?? Body).GetStringSize(s, HorizontalAlignment.Left, -1, size).X;

    /// <summary>The width of <paramref name="s"/> at a design size (scaled by <see cref="TextScale"/>).</summary>
    public static float Width(string s, int size, Font? f = null) => (f ?? Body).GetStringSize(s, HorizontalAlignment.Left, -1, Scaled(size)).X;

    /// <summary>
    /// Draw text with its top-left at <paramref name="pos"/>, at the design <paramref name="size"/> scaled by the text
    /// size setting. With <paramref name="maxW"/>: a scaled string that doesn't fit first steps back toward the design
    /// size (the box has the budget for that), and only then trims with "…" (ui-ux §20.7.4 reflow). Returns the drawn width.
    /// </summary>
    public static float Text(CanvasItem c, Vector2 pos, string s, int size, Color color, Font? f = null, float maxW = -1f, HorizontalAlignment align = HorizontalAlignment.Left)
    {
        f ??= Body;
        if (string.IsNullOrEmpty(s)) return 0f;
        int px = Scaled(size);
        bool trimmed = false;
        if (maxW > 0f)
        {
            while (px > size && f.GetStringSize(s, HorizontalAlignment.Left, -1, px).X > maxW) px--;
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
        c.DrawString(f, new Vector2(x, pos.Y + f.GetAscent(px)), s, HorizontalAlignment.Left, -1, px, color);
        if (Probe != null && color.A > 0.05f) Probe.Text(c, new Rect2(x, pos.Y, w, f.GetHeight(px)), s, trimmed);
        return w;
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
        c.DrawRect(r, track ?? new Color(0.17f, 0.19f, 0.23f));
        c.DrawRect(new Rect2(r.Position, new Vector2(r.Size.X * Math.Clamp(share, 0f, 1f), r.Size.Y)), fill);
    }

    // ------------------------------------------------------------------ glyphs

    /// <summary>A controller button glyph (Xbox layout colours) or a keyboard key cap. Returns its width.</summary>
    public static float Button(CanvasItem c, Vector2 pos, string key, bool keyboard, int size = 26)
    {
        if (keyboard)
        {
            string k = KeyName(key);
            float w = MathF.Max(size, Width(k, size - 10, Bold) + 12);
            Box(c, new Rect2(pos, new Vector2(w, size)), new Color("#c9ced6"), null, 0, 5);
            TextMid(c, pos, size, k, size - 10, new Color("#0e0f14"), Bold, w, HorizontalAlignment.Center);
            return w;
        }
        Color col = key switch { "A" => PadA, "B" => PadB, "X" => PadX, "Y" => PadY, _ => new Color("#c9ced6") };
        if (key.Length == 1)
        {
            c.DrawCircle(pos + new Vector2(size, size) * 0.5f, size * 0.5f, col);
            TextMid(c, pos, size, key, size - 10, new Color("#0e0f14"), Bold, size, HorizontalAlignment.Center);
            return size;
        }
        float pw = Width(key, size - 12, Bold) + 14;
        Box(c, new Rect2(pos, new Vector2(pw, size)), col, null, 0, size / 2);
        TextMid(c, pos, size, key, size - 12, new Color("#0e0f14"), Bold, pw, HorizontalAlignment.Center);
        return pw;
    }

    /// <summary>The keyboard key for a break/select role (ui-ux §7, §6.6).</summary>
    public static string KeyName(string padKey) => padKey switch
    {
        "A" => "Enter", "B" => "Bksp", "X" => "L", "Y" => "Tab", "LB" => "Q", "RB" => "E", "View" => "C", "Start" => "Esc", _ => padKey,
    };

    public static bool IsKeyboard(DeviceId? d) => d is { Kind: DeviceKind.KeyboardMouse };

    /// <summary>
    /// A hint bar: [glyph label] pairs left to right, fitted to <paramref name="maxX"/>: gaps tighten first, then the
    /// least important hints go (View/Build, then the LB/RB pair), then trailing ones. Never cut mid-label. Returns the end x.
    /// </summary>
    public static float Hints(CanvasItem c, Vector2 pos, float h, IEnumerable<(string Key, string Label)> items, bool keyboard, int size = 22, float maxX = float.MaxValue)
    {
        int glyph = Math.Min(26, (int)h - 4);
        var list = items.ToList();
        float gap = 18;
        float Measure()
        {
            float w = 0;
            foreach ((string key, string label) in list)
            {
                string k = key.StartsWith("hold ", StringComparison.Ordinal) ? key[5..] : key;
                if (key.StartsWith("hold ", StringComparison.Ordinal)) w += Width("hold", size - 4) + 4;
                if (k.Length > 0) w += ButtonWidth(k, keyboard, glyph) + 6;
                w += (label.Length > 0 ? Width(label, size) : 0) + gap;
            }
            return w - gap;
        }
        float room = maxX - pos.X;
        if (Measure() > room) gap = 10;
        while (Measure() > room && list.Count > 1)
        {
            int drop = list.FindIndex(i => i.Key == "View");
            if (drop < 0) drop = list.FindIndex(i => i.Key == "LB");
            if (drop >= 0 && list[drop].Key == "LB" && drop + 1 < list.Count && list[drop + 1].Key == "RB") { list.RemoveAt(drop + 1); list.RemoveAt(drop); continue; }
            list.RemoveAt(drop >= 0 ? drop : list.Count - 1);
        }
        float x = pos.X;
        foreach ((string key, string label) in list)
        {
            float y = pos.Y + (h - glyph) * 0.5f;
            if (key.StartsWith("hold ", StringComparison.Ordinal))
            {
                x += Text(c, new Vector2(x, pos.Y + (h - Body.GetHeight(size - 4)) * 0.5f), "hold", size - 4, Txt2) + 4;
                x += Button(c, new Vector2(x, y), key[5..], keyboard, glyph) + 6;
            }
            else if (key.Length > 0) x += Button(c, new Vector2(x, y), key, keyboard, glyph) + 6;
            if (label.Length > 0) x += TextMid(c, new Vector2(x, pos.Y), h, label, size, Txt2);
            x += gap;
        }
        return x;
    }

    public static float ButtonWidth(string key, bool keyboard, int size)
    {
        if (keyboard) return MathF.Max(size, Width(KeyName(key), size - 10, Bold) + 12);
        return key.Length == 1 ? size : Width(key, size - 12, Bold) + 14;
    }

    /// <summary>Draw an icon in a square of side <paramref name="s"/> at <paramref name="pos"/> (top-left).</summary>
    public static void Draw(CanvasItem c, Icon icon, Vector2 pos, float s, Color col)
    {
        if (Probe != null && icon != Icon.None && col.A > 0.05f && _drawDepth == 0) Probe.Text(c, new Rect2(pos + new Vector2(s, s) * 0.15f, new Vector2(s, s) * 0.7f), $"[{icon}]", false);
        _drawDepth++;
        try { DrawIcon(c, icon, pos, s, col); }
        finally { _drawDepth--; }
    }

    [ThreadStatic] private static int _drawDepth; // a composite icon (Hybrid) is one icon to the probe

    private static void DrawIcon(CanvasItem c, Icon icon, Vector2 pos, float s, Color col)
    {
        Vector2 m = pos + new Vector2(s, s) * 0.5f;
        float r = s * 0.5f, lw = MathF.Max(1.5f, s * 0.1f);
        switch (icon)
        {
            case Icon.Circle: c.DrawCircle(m, r * 0.8f, col); break;
            case Icon.Triangle: c.DrawColoredPolygon([m + new Vector2(0, -r * 0.85f), m + new Vector2(r * 0.85f, r * 0.7f), m + new Vector2(-r * 0.85f, r * 0.7f)], col); break;
            case Icon.Square: c.DrawRect(new Rect2(m - new Vector2(r, r) * 0.72f, new Vector2(r, r) * 1.44f), col); break;
            case Icon.Diamond: c.DrawColoredPolygon([m + new Vector2(0, -r * 0.9f), m + new Vector2(r * 0.8f, 0), m + new Vector2(0, r * 0.9f), m + new Vector2(-r * 0.8f, 0)], col); break;
            case Icon.Auto:
                c.DrawArc(m, r * 0.7f, -2.6f, 2.0f, 18, col, lw, true);
                Vector2 tip = m + new Vector2(MathF.Cos(2.0f), MathF.Sin(2.0f)) * r * 0.7f;
                c.DrawColoredPolygon([tip + new Vector2(-r * 0.35f, -r * 0.05f), tip + new Vector2(r * 0.2f, -r * 0.35f), tip + new Vector2(r * 0.15f, r * 0.3f)], col);
                break;
            case Icon.Aimed:
                c.DrawArc(m, r * 0.6f, 0, Mathf.Tau, 20, col, lw, true);
                c.DrawLine(m + new Vector2(0, -r), m + new Vector2(0, -r * 0.3f), col, lw);
                c.DrawLine(m + new Vector2(0, r), m + new Vector2(0, r * 0.3f), col, lw);
                c.DrawLine(m + new Vector2(-r, 0), m + new Vector2(-r * 0.3f, 0), col, lw);
                c.DrawLine(m + new Vector2(r, 0), m + new Vector2(r * 0.3f, 0), col, lw);
                break;
            case Icon.Hybrid:
                Draw(c, Icon.Auto, pos, s * 0.62f, col);
                Draw(c, Icon.Aimed, pos + new Vector2(s * 0.4f, s * 0.38f), s * 0.62f, col);
                break;
            case Icon.Item: c.DrawRect(new Rect2(m - new Vector2(r, r) * 0.65f, new Vector2(r, r) * 1.3f), col, false, lw); c.DrawRect(new Rect2(m - new Vector2(r, r) * 0.25f, new Vector2(r, r) * 0.5f), col); break;
            case Icon.Stat:
                c.DrawLine(m + new Vector2(0, -r * 0.7f), m + new Vector2(0, r * 0.7f), col, lw * 1.3f);
                c.DrawLine(m + new Vector2(-r * 0.7f, 0), m + new Vector2(r * 0.7f, 0), col, lw * 1.3f);
                break;
            case Icon.Serum:
                c.DrawPolyline([m + new Vector2(-r * 0.25f, -r * 0.8f), m + new Vector2(-r * 0.25f, -r * 0.2f), m + new Vector2(-r * 0.7f, r * 0.75f), m + new Vector2(r * 0.7f, r * 0.75f), m + new Vector2(r * 0.25f, -r * 0.2f), m + new Vector2(r * 0.25f, -r * 0.8f)], col, lw, true);
                c.DrawColoredPolygon([m + new Vector2(-r * 0.45f, r * 0.3f), m + new Vector2(-r * 0.62f, r * 0.68f), m + new Vector2(r * 0.62f, r * 0.68f), m + new Vector2(r * 0.45f, r * 0.3f)], col);
                break;
            case Icon.Implant:
                var hex = new Vector2[7];
                for (int i = 0; i < 7; i++) hex[i] = m + new Vector2(MathF.Cos(i * Mathf.Tau / 6 + 0.52f), MathF.Sin(i * Mathf.Tau / 6 + 0.52f)) * r * 0.8f;
                c.DrawPolyline(hex, col, lw, true);
                c.DrawCircle(m, r * 0.25f, col);
                break;
            case Icon.Cryo:
                for (int i = 0; i < 3; i++)
                {
                    Vector2 d = new Vector2(MathF.Cos(i * Mathf.Pi / 3 + Mathf.Pi / 2), MathF.Sin(i * Mathf.Pi / 3 + Mathf.Pi / 2)) * r * 0.85f;
                    c.DrawLine(m - d, m + d, col, lw);
                }
                break;
            case Icon.Shock: c.DrawPolyline([m + new Vector2(r * 0.3f, -r * 0.9f), m + new Vector2(-r * 0.35f, r * 0.05f), m + new Vector2(r * 0.25f, r * 0.05f), m + new Vector2(-r * 0.3f, r * 0.9f)], col, lw * 1.3f, true); break;
            case Icon.Thermal:
                // Teardrop, point up: an arc round the bottom (y is down: 0 = right, π/2 = bottom, π = left), then the tip.
                // The arc must not pass over the top, or the outline crosses the tip and won't triangulate.
                var flame = new Vector2[14];
                for (int i = 0; i < 13; i++)
                {
                    float a = -Mathf.Pi * 0.15f + i / 12f * Mathf.Pi * 1.3f;
                    flame[i] = m + new Vector2(MathF.Cos(a) * r * 0.55f, MathF.Sin(a) * r * 0.55f + r * 0.25f);
                }
                flame[13] = m + new Vector2(0, -r * 0.9f);
                c.DrawColoredPolygon(flame, col);
                break;
            case Icon.Toxic:
                c.DrawCircle(m + new Vector2(-r * 0.35f, r * 0.25f), r * 0.32f, col);
                c.DrawCircle(m + new Vector2(r * 0.38f, r * 0.3f), r * 0.26f, col);
                c.DrawCircle(m + new Vector2(0, -r * 0.35f), r * 0.28f, col);
                break;
            case Icon.Coin:
                c.DrawArc(m, r * 0.72f, 0, Mathf.Tau, 20, col, lw, true);
                c.DrawCircle(m, r * 0.3f, col);
                break;
            case Icon.Star:
                var star = new Vector2[10];
                for (int i = 0; i < 10; i++)
                {
                    float a = -Mathf.Pi / 2 + i * Mathf.Pi / 5;
                    star[i] = m + new Vector2(MathF.Cos(a), MathF.Sin(a)) * (i % 2 == 0 ? r * 0.9f : r * 0.38f);
                }
                c.DrawColoredPolygon(star, col);
                break;
            case Icon.Chain:
                c.DrawArc(m + new Vector2(-r * 0.3f, 0), r * 0.38f, 0, Mathf.Tau, 14, col, lw, true);
                c.DrawArc(m + new Vector2(r * 0.3f, 0), r * 0.38f, 0, Mathf.Tau, 14, col, lw, true);
                break;
            case Icon.Lock:
                c.DrawArc(m + new Vector2(0, -r * 0.15f), r * 0.38f, Mathf.Pi, Mathf.Tau, 10, col, lw, true);
                c.DrawRect(new Rect2(m + new Vector2(-r * 0.6f, -r * 0.15f), new Vector2(r * 1.2f, r * 0.95f)), col);
                break;
            case Icon.Check: c.DrawPolyline([m + new Vector2(-r * 0.7f, 0), m + new Vector2(-r * 0.2f, r * 0.55f), m + new Vector2(r * 0.75f, -r * 0.6f)], col, lw * 1.4f, true); break;
            case Icon.Ban:
                c.DrawArc(m, r * 0.75f, 0, Mathf.Tau, 20, col, lw, true);
                c.DrawLine(m + new Vector2(-r * 0.53f, r * 0.53f), m + new Vector2(r * 0.53f, -r * 0.53f), col, lw);
                break;
            case Icon.Reroll:
                c.DrawArc(m, r * 0.65f, -0.5f, 4.4f, 18, col, lw, true);
                Vector2 e = m + new Vector2(MathF.Cos(-0.5f), MathF.Sin(-0.5f)) * r * 0.65f;
                c.DrawColoredPolygon([e + new Vector2(-r * 0.05f, -r * 0.45f), e + new Vector2(r * 0.4f, r * 0.05f), e + new Vector2(-r * 0.35f, r * 0.15f)], col);
                break;
            case Icon.Unlock: // open shackle, outlined body: "you can afford this in the Lab" (§20.1)
                c.DrawArc(m + new Vector2(r * 0.38f, -r * 0.42f), r * 0.32f, Mathf.Pi, Mathf.Tau, 10, col, lw, true);
                c.DrawLine(m + new Vector2(r * 0.7f, -r * 0.42f), m + new Vector2(r * 0.7f, -r * 0.2f), col, lw);
                c.DrawRect(new Rect2(m + new Vector2(-r * 0.6f, -r * 0.15f), new Vector2(r * 1.2f, r * 0.95f)), col, false, lw);
                break;
            case Icon.Flag:
                c.DrawLine(m + new Vector2(-r * 0.55f, -r * 0.85f), m + new Vector2(-r * 0.55f, r * 0.85f), col, lw);
                c.DrawColoredPolygon([m + new Vector2(-r * 0.5f, -r * 0.85f), m + new Vector2(r * 0.7f, -r * 0.5f), m + new Vector2(-r * 0.5f, -r * 0.1f)], col);
                break;
            case Icon.Chip: // a square with 3 pins per side
                c.DrawRect(new Rect2(m - new Vector2(r, r) * 0.5f, new Vector2(r, r)), col, false, lw);
                c.DrawRect(new Rect2(m - new Vector2(r, r) * 0.2f, new Vector2(r, r) * 0.4f), col);
                for (int i = -1; i <= 1; i++)
                {
                    float o = i * r * 0.3f;
                    c.DrawLine(m + new Vector2(o, -r * 0.5f), m + new Vector2(o, -r * 0.8f), col, lw * 0.8f);
                    c.DrawLine(m + new Vector2(o, r * 0.5f), m + new Vector2(o, r * 0.8f), col, lw * 0.8f);
                    c.DrawLine(m + new Vector2(-r * 0.5f, o), m + new Vector2(-r * 0.8f, o), col, lw * 0.8f);
                    c.DrawLine(m + new Vector2(r * 0.5f, o), m + new Vector2(r * 0.8f, o), col, lw * 0.8f);
                }
                break;
            case Icon.Evolved:
                c.DrawRect(new Rect2(pos + new Vector2(lw, lw), new Vector2(s - 2 * lw, s - 2 * lw)), col, false, lw);
                c.DrawRect(new Rect2(pos + new Vector2(lw * 3, lw * 3), new Vector2(s - 6 * lw, s - 6 * lw)), col, false, lw);
                break;
            default: DrawBuildIcon(c, icon, m, r, lw, col); break;
        }
    }

    public static Icon ModeIcon(IReadOnlyCollection<string> tags) =>
        Has(tags, EngineTags.ModeHybrid) ? Icon.Hybrid : Has(tags, EngineTags.ModeAimed) ? Icon.Aimed : Icon.Auto;

    public static string ModeWord(IReadOnlyCollection<string> tags) =>
        Has(tags, EngineTags.ModeHybrid) ? "HYBRID" : Has(tags, EngineTags.ModeAimed) ? "AIMED" : "AUTO";

    public static bool IsEvolved(IReadOnlyCollection<string> tags) => Has(tags, EngineTags.TierEvolved);

    /// <summary>MELEE / RANGED / MELEE + RANGED from the weapon's delivery tags (registries/tags.json <c>reach</c>; C3, user 2026-11-13).</summary>
    public static string Reach(ContentSet c, IReadOnlyCollection<string> tags)
    {
        var reaches = tags.Where(t => t.StartsWith("delivery:", StringComparison.Ordinal)).Select(t => c.Tags.Def(t)?.Reach ?? "ranged").Distinct().OrderBy(r => r, StringComparer.Ordinal).ToList();
        return reaches.Count == 0 ? "RANGED" : string.Join(" + ", reaches).ToUpperInvariant();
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

    /// <summary>An element's pictogram (data: <c>elements.json</c> <c>glyph</c>) and core colour; a plain dot when it has no glyph.</summary>
    public static (Icon Icon, Color Color) ElementIcon(string? elementTag)
    {
        if (elementTag == null || Content?.ElementForTag(elementTag) is not ElementDef e) return (Icon.None, Txt);
        Icon icon = e.Glyph switch { "flame" => Icon.Thermal, "snowflake" => Icon.Cryo, "bolt" => Icon.Shock, "bubbles" => Icon.Toxic, _ => Icon.Circle };
        return (icon, new Color(e.Color));
    }

    /// <summary>An element glyph; a filled (not native) element sits in a dashed circle (ui-ux §2).</summary>
    public static void Element(CanvasItem c, string? elementTag, Vector2 pos, float s, bool filled = false)
    {
        (Icon icon, Color col) = ElementIcon(elementTag);
        if (icon == Icon.None) return;
        if (filled)
        {
            Vector2 m = pos + new Vector2(s, s) * 0.5f;
            for (int i = 0; i < 12; i += 2) c.DrawArc(m, s * 0.5f, i * Mathf.Tau / 12, (i + 1) * Mathf.Tau / 12, 3, col, 1.5f, true);
            Draw(c, icon, pos + new Vector2(s, s) * 0.2f, s * 0.6f, col);
            return;
        }
        Draw(c, icon, pos, s, col);
    }

    /// <summary>
    /// Body-slot icon (ui-ux §2, user 2026-11-06: icons, never H/A/T/L): a 24×32 silhouette, one region filled. With
    /// <paramref name="occupied"/> it is the body map: every occupied slot filled, empty ones dashed.
    /// </summary>
    public static float BodySlot(CanvasItem c, Vector2 pos, float h, string? slot, IReadOnlyCollection<string>? occupied = null)
    {
        float k = h / 32f;
        Color on = Txt, off = new(1f, 1f, 1f, 0.45f);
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
        Offset = Center ? new Vector2((size.X - Ui.W * DesignScale) * 0.5f, (size.Y - Ui.H * DesignScale) * 0.5f) : Vector2.Zero;
        DrawSetTransform(Offset, 0f, new Vector2(DesignScale, DesignScale));
        _paint(this);
    }

    /// <summary>A point in window pixels → design space (for in-world anchors such as HP bars).</summary>
    public Vector2 ToDesign(Vector2 window) => (window - Offset) / DesignScale;
}
