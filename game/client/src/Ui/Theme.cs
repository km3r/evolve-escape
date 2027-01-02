using System;
using System.Collections.Generic;
using System.Linq;
using Evolve.Ui;
using Godot;

namespace Evolve.Client.Ui;

/// <summary>
/// The token loader (ADR-0006 §2, N1 Issue 20): <c>presentation/ui-theme.json</c> resolved once into Godot colours, the
/// bundled font (Barlow per Q-178 (a), OFL, <c>assets/fonts/</c>) and the glyph index. The only file under
/// <c>client/src/Ui/</c> allowed to build colours from strings (the source lint in <c>Evolve.Ui.Tests</c>).
/// </summary>
public static class Theme
{
    /// <summary>The resolved tokens (pure C#; validate and the tests lint the same data).</summary>
    public static readonly UiTheme Data = LoadTheme();

    /// <summary>The glyph atlas index (glyphs.json).</summary>
    public static readonly GlyphIndex Glyphs = LoadGlyphs();

    private static readonly Dictionary<string, Color> Colors_ = BuildColors();

    private static UiTheme LoadTheme()
    {
        UiTheme t = UiTheme.Load(ContentPaths.ContentRoot());
        foreach (string e in t.Errors) GD.PrintErr(e);
        return t;
    }

    private static GlyphIndex LoadGlyphs()
    {
        GlyphIndex g = GlyphIndex.Load(ContentPaths.ContentRoot(), Data);
        foreach (string e in g.Errors) GD.PrintErr(e);
        return g;
    }

    private static Dictionary<string, Color> BuildColors()
    {
        var map = new Dictionary<string, Color>(StringComparer.Ordinal);
        foreach ((string k, Rgba c) in Data.Colors) map[k] = new Color(c.R, c.G, c.B, c.A);
        return map;
    }

    /// <summary>A colour token; magenta (and an error once) when the theme lacks it, so a gap shows instead of crashing.</summary>
    public static Color C(string token)
    {
        if (Colors_.TryGetValue(token, out Color c)) return c;
        GD.PrintErr($"ui-theme.json: no colour token '{token}'");
        return Colors_[token] = new Color(1, 0, 1);
    }

    /// <summary>A colour written in content data (element and strain colours), or <paramref name="fallback"/> when it isn't one.</summary>
    public static Color Hex(string? hex, Color fallback) => hex != null && Color.HtmlIsValid(hex) ? new Color(hex) : fallback;

    /// <summary>A colour written in content data as [r, g, b, a] floats (feature looks), or <paramref name="fallback"/>.</summary>
    public static Color Rgba(float[]? v, Color fallback) => v is { Length: >= 4 } ? new Color(v[0], v[1], v[2], v[3]) : v is { Length: 3 } ? new Color(v[0], v[1], v[2]) : fallback;

    /// <summary>Every colour token name, sorted (the gallery's swatches).</summary>
    public static IEnumerable<string> ColorNames => Data.Colors.Keys.OrderBy(k => k, StringComparer.Ordinal);

    /// <summary>
    /// The gallery's contrast readout (WCAG ratio, normal vision): a surface token against text.1 drawn on it, any other
    /// token against surface.card when drawn over it.
    /// </summary>
    public static double ContrastOnCard(string token, bool surface)
    {
        Rgba card = Data.Colors.TryGetValue(UiTokens.SurfaceCard, out Rgba cc) ? cc : default;
        Rgba text = Data.Colors.TryGetValue(UiTokens.Text1, out Rgba tt) ? tt : default;
        Rgba col = Data.Colors.TryGetValue(token, out Rgba c) ? c : default;
        return surface ? UiThemeLint.Contrast(text, col.Over(card), "normal") : UiThemeLint.Contrast(col.Over(card), card, "normal");
    }

    /// <summary>The design-pixel size of a type token at 100% text (e.g. <c>Px("body")</c> = 24).</summary>
    public static int Px(string type) => Data.Type.TryGetValue(type, out TypeToken? t) ? t.Px : Data.FloorPx;

    /// <summary>A size token (<c>size.*</c>): icon sizes, safe areas, row heights.</summary>
    public static float Size(string name, float fallback) => Data.Size.TryGetValue(name, out double v) ? (float)v : fallback;

    // ------------------------------------------------------------------ font

    /// <summary>
    /// Our own symbols (◎ ✓ ★ → …) as a font, built from the glyph SVGs (tools/symbol-font.py): what Barlow lacks comes from
    /// here, so a symbol in a line of text is the same picture as the icon beside it, on every computer.
    /// </summary>
    private static readonly FontFile? Symbols = LoadFile("symbols/EvolveSymbols.ttf");

    /// <summary>The last resort: letters a player types that neither font has. Our own text never needs it (SymbolFontTests).</summary>
    private static readonly SystemFont Fallback = new() { FontNames = Data.Font.Fallback.Length > 0 ? Data.Font.Fallback : ["Segoe UI Symbol", "DejaVu Sans"] };

    public static readonly Font Regular = LoadFont(Data.Font.Regular, 400);
    public static readonly Font Bold = LoadFont(Data.Font.Bold, 700);
    /// <summary>Barlow Semi Condensed: for tight 4P places (not used by today's screens; Issue 22 decides).</summary>
    public static readonly Font Narrow = LoadFont(Data.Font.Narrow, 400);
    public static readonly Font NarrowBold = LoadFont(Data.Font.NarrowBold, 700);

    /// <summary>Whether the bundled font files loaded (the self-test fails when they didn't).</summary>
    public static bool FontsLoaded { get; private set; } = true;

    /// <summary>
    /// A bundled font file with tabular figures on (design-system §3.1: columns of prices, HP and timers don't jitter;
    /// Barlow's default figures are proportional, its <c>tnum</c> feature is checked in the font files) and the system
    /// faces as fallback. Imported fonts load as resources; an unimported checkout reads the file directly.
    /// </summary>
    private static Font LoadFont(string file, int weight)
    {
        FontFile? f = LoadFile(file);
        if (f == null || Symbols == null)
        {
            FontsLoaded = false;
            GD.PrintErr($"ui-theme.json font '{(f == null ? file : "symbols/EvolveSymbols.ttf")}' not found under res://assets/fonts/; using system fonts");
            return new SystemFont { FontNames = Fallback.FontNames, FontWeight = weight };
        }
        f.Fallbacks = [Symbols, Fallback];
        var v = new FontVariation { BaseFont = f };
        TextServer ts = TextServerManager.GetPrimaryInterface();
        v.OpentypeFeatures = new Godot.Collections.Dictionary { { ts.NameToTag("tnum"), 1 } };
        return v;
    }

    private static FontFile? LoadFile(string file)
    {
        string path = "res://assets/fonts/" + file;
        if (file.Length == 0) return null;
        FontFile? f = ResourceLoader.Exists(path) ? GD.Load<FontFile>(path) : new FontFile();
        if (f is { Data.Length: 0 } && (!FileAccess.FileExists(path) || f.LoadDynamicFont(path) != Error.Ok)) return null;
        if (f != null) f.ModulateColorGlyphs = true; // the gold in a price dims with a greyed-out button
        return f;
    }
}

/// <summary>
/// Glyph names the UI itself draws (content names its own glyphs in data). Names, not pictures: each is an entry in
/// <c>presentation/glyphs.json</c> (the self-test checks they all exist), so redrawing one is a data edit.
/// </summary>
public static class G
{
    public const string None = "", Circle = "circle", Triangle = "triangle", Square = "square", Diamond = "diamond",
        Auto = "auto", Aimed = "aimed", Hybrid = "hybrid", Item = "item", Stat = "stat", Serum = "serum", Implant = "implant",
        Cryo = "snowflake", Shock = "bolt", Thermal = "flame", Toxic = "bubbles",
        Money = "money", Star = "star", Chain = "chain", Lock = "lock", Check = "check", Ban = "ban", Reroll = "reroll", Evolved = "evolved",
        Unlock = "unlock", Revive = "revive", Up = "gain", Down = "loss", LevelUp = "level-up", Ring = "ring", Boss = "boss", Chip = "chip", Link = "link";

    /// <summary>Every name above (the self-test checks each is in glyphs.json).</summary>
    public static readonly string[] All = [Circle, Triangle, Square, Diamond, Auto, Aimed, Hybrid, Item, Stat, Serum, Implant, Cryo, Shock, Thermal, Toxic,
        Money, Star, Chain, Lock, Check, Ban, Reroll, Evolved, Unlock, Revive, Up, Down, LevelUp, Ring, Boss, Chip, Link];
}

/// <summary>
/// The glyph atlas (ADR-0006 §5): SVGs from the content pack rasterized at runtime (<see cref="Image.LoadSvgFromString"/>)
/// at the size drawn × the canvas scale, shelf-packed into one texture and tinted per draw. Rebuilt when it fills up.
/// </summary>
public static class GlyphAtlas
{
    private const int Pad = 1, MaxSide = 2048;
    private static int _side = 1024;
    private static Image? _image;
    private static ImageTexture? _texture;
    private static bool _dirty;
    private static int _x = Pad, _y = Pad, _rowH;
    private static readonly Dictionary<(string File, int Px), Rect2> Regions = [];
    private static readonly Dictionary<string, string> Svg = new(StringComparer.Ordinal);

    /// <summary>How many glyph rasters are in the atlas (the self-test checks it builds).</summary>
    public static int Count => Regions.Count;
    public static int Side => _side;
    /// <summary>SVG rasterizing failures (runtime SVG missing from an export would show up here).</summary>
    public static int Failures { get; private set; }

    /// <summary>
    /// Draw <paramref name="name"/> in a <paramref name="s"/>-wide square: each layer tinted by its role (<c>main</c> =
    /// <paramref name="main"/>, <c>a</c>/<c>b</c> = <paramref name="a"/>/<paramref name="b"/>, <c>@token</c> = a theme colour).
    /// False when the glyph is unknown or failed to rasterize.
    /// </summary>
    public static bool Draw(CanvasItem c, string name, Vector2 pos, float s, Color main, Color? a = null, Color? b = null)
    {
        GlyphDef? g = Theme.Glyphs.Get(name);
        if (g == null || s <= 0f) return false;
        float scale = c is UiCanvas u ? u.DesignScale : 1f;
        int px = Math.Clamp((int)MathF.Ceiling(s * scale), 4, 512);
        bool any = false;
        foreach (GlyphLayer layer in g.Layers)
        {
            if (Region(layer.File, px, g.Size) is not Rect2 region) continue;
            Color tint = layer.Tint switch
            {
                "main" => main,
                "a" => a ?? main,
                "b" => b ?? main,
                _ => Theme.C(layer.Tint.TrimStart('@')),
            };
            if (layer.Tint.StartsWith('@')) tint.A *= main.A; // a fading glyph fades all its layers
            if (_dirty) { _texture!.Update(_image); _dirty = false; }
            c.DrawTextureRectRegion(_texture, new Rect2(pos, new Vector2(s, s)), region, tint);
            any = true;
        }
        return any;
    }

    /// <summary>Rasterize every layer of <paramref name="name"/> at <paramref name="px"/> pixels without drawing (the self-test's atlas check).</summary>
    public static bool Warm(string name, int px)
    {
        GlyphDef? g = Theme.Glyphs.Get(name);
        if (g == null) return false;
        bool ok = true;
        foreach (GlyphLayer layer in g.Layers) ok &= Region(layer.File, px, g.Size) != null;
        if (_dirty && _texture != null) { _texture.Update(_image); _dirty = false; }
        return ok;
    }

    private static Rect2? Region(string file, int px, double units)
    {
        if (Regions.TryGetValue((file, px), out Rect2 r)) return r;
        if (!Svg.TryGetValue(file, out string? text))
        {
            try { text = System.IO.File.ReadAllText(file); }
            catch (Exception e) when (e is System.IO.IOException or UnauthorizedAccessException) { GD.PrintErr($"glyph {file}: {e.Message}"); text = ""; }
            Svg[file] = text;
        }
        if (text.Length == 0) return null;
        var img = new Image();
        if (img.LoadSvgFromString(text, (float)(px / units)) != Error.Ok || img.IsEmpty())
        {
            Failures++;
            return null;
        }
        img.Convert(Image.Format.Rgba8);
        int w = img.GetWidth(), h = img.GetHeight();
        if (_image == null) Reset(_side);
        if (_x + w + Pad > _side) { _x = Pad; _y += _rowH + Pad; _rowH = 0; }
        if (_y + h + Pad > _side)
        {
            Reset(Math.Min(MaxSide, _side * 2)); // full: start over (bigger if allowed); glyphs re-rasterize as they're drawn
            return Region(file, px, units);
        }
        _image!.BlitRect(img, new Rect2I(0, 0, w, h), new Vector2I(_x, _y));
        r = new Rect2(_x, _y, w, h);
        Regions[(file, px)] = r;
        _x += w + Pad;
        _rowH = Math.Max(_rowH, h);
        _dirty = true;
        return r;
    }

    private static void Reset(int side)
    {
        _side = side;
        _image = Image.CreateEmpty(side, side, false, Image.Format.Rgba8);
        _texture = ImageTexture.CreateFromImage(_image);
        Regions.Clear();
        _x = Pad;
        _y = Pad;
        _rowH = 0;
        _dirty = false;
    }
}
