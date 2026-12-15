using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json.Nodes;
using Evolve.Core.Feedback;

namespace Evolve.Ui;

/// <summary>An sRGB colour with alpha, 0–1 per channel (a resolved colour token).</summary>
public readonly record struct Rgba(float R, float G, float B, float A)
{
    /// <summary>"#RRGGBB" or "#RRGGBBAA" → colour; false for anything else.</summary>
    public static bool TryParse(string? hex, out Rgba c)
    {
        c = default;
        if (hex == null || hex.Length is not (7 or 9) || hex[0] != '#') return false;
        if (!uint.TryParse(hex.AsSpan(1), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out uint v)) return false;
        if (hex.Length == 7) v = (v << 8) | 0xFF;
        c = new Rgba(((v >> 24) & 255) / 255f, ((v >> 16) & 255) / 255f, ((v >> 8) & 255) / 255f, (v & 255) / 255f);
        return true;
    }

    /// <summary>"#RRGGBB" (alpha dropped).</summary>
    public string Hex6 => $"#{B8(R):X2}{B8(G):X2}{B8(B):X2}";

    /// <summary>This colour drawn over an opaque <paramref name="under"/> (straight alpha, in sRGB as the canvas blends).</summary>
    public Rgba Over(Rgba under) => new(R * A + under.R * (1 - A), G * A + under.G * (1 - A), B * A + under.B * (1 - A), 1f);

    private static int B8(float x) => (int)MathF.Round(Math.Clamp(x, 0f, 1f) * 255f);
}

/// <summary>One type style (design-system §3.1): size as % of screen height, weight, OpenType features.</summary>
public sealed record TypeToken(string Name, double Pct, int Weight, string[] Features)
{
    /// <summary>The size in design pixels at 800p and 100% text (24 px for 3%).</summary>
    public int Px => (int)Math.Round(Pct * UiTheme.DesignHeight / 100.0);
}

/// <summary>
/// One motion token (design-system §2.4) and its reduced-motion twin: <c>cut</c>, <c>fade:&lt;s&gt;</c>, <c>static</c>
/// or <c>unchanged</c>. <see cref="FlashSwing"/> is the flash-reduction cap for pulses.
/// </summary>
public sealed record MotionToken(string Name, double Seconds, string Ease, double Hz, double Swing, string Reduced, double? FlashSwing)
{
    /// <summary>The duration with reduced motion on: 0 for cut/static, the fade time for fade:s, else unchanged.</summary>
    public double SecondsFor(bool reduced) =>
        !reduced || Reduced == "unchanged" ? Seconds
        : Reduced.StartsWith("fade:", StringComparison.Ordinal) && double.TryParse(Reduced.AsSpan(5), NumberStyles.Float, CultureInfo.InvariantCulture, out double f) ? f
        : 0;
}

/// <summary>Font files (relative to the client's <c>assets/fonts/</c>) and system fallbacks for missing glyphs.</summary>
public sealed record FontTokens(string Regular, string Bold, string Narrow, string NarrowBold, string[] Fallback);

/// <summary>The theme's lint settings (design-system §2.1 "Colour lint").</summary>
public sealed record ThemeLintDef(IReadOnlyList<(string Fg, string Bg, double Ratio)> ContrastPairs, double DeltaEMin, string[] DeltaETokens, string[] DeltaEAgainst, string Gold, IReadOnlyList<ThemeWaiver> Waivers);

/// <summary>A known ΔE conflict kept on purpose until its owner rules (token vs hostile / gold / Pn), with the reason.</summary>
public sealed record ThemeWaiver(string Token, string Against, string Why);

/// <summary>
/// <c>presentation/ui-theme.json</c> resolved (ADR-0006 §2, design-system §2, N1 Issue 20): every colour alias followed
/// (<c>@token</c>, <c>@players[n]</c>, <c>@hostile</c> into <c>palette.json</c>), type sizes in design pixels, motion with
/// reduced twins. Immutable; built once at start. <see cref="Errors"/> lists unknown tokens, bad colours and broken
/// aliases (validate fails on any).
/// </summary>
public sealed class UiTheme
{
    public const double DesignHeight = 800;

    public IReadOnlyDictionary<string, Rgba> Colors { get; }
    /// <summary>The colour values as written (before aliases are followed).</summary>
    public IReadOnlyDictionary<string, string> RawColors { get; }
    public IReadOnlyDictionary<string, double> Space { get; }
    public IReadOnlyDictionary<string, double> Radius { get; }
    public IReadOnlyDictionary<string, double> Stroke { get; }
    public IReadOnlyDictionary<string, double> Size { get; }
    public IReadOnlyDictionary<string, TypeToken> Type { get; }
    public IReadOnlyDictionary<string, MotionToken> Motion { get; }
    /// <summary>The text floor as % of height (2.75 = 22 px) and the line pitch factor.</summary>
    public double FloorPct { get; }
    public double LinePitch { get; }
    public FontTokens Font { get; }
    public ThemeLintDef Lint { get; }
    public PaletteDef Palette { get; }
    public List<string> Errors { get; } = [];

    /// <summary>The text floor in design pixels (22).</summary>
    public int FloorPx => (int)Math.Round(FloorPct * DesignHeight / 100.0);

    /// <summary>A colour token (throws for an unknown name: the client's required list is checked by tests and the self-test).</summary>
    public Rgba Color(string name) => Colors.TryGetValue(name, out Rgba c) ? c : throw new KeyNotFoundException($"ui-theme.json: no colour token '{name}'");

    /// <summary>Load and resolve the theme from every pack under <paramref name="contentRoot"/>; problems go to <see cref="Errors"/>.</summary>
    public static UiTheme Load(string contentRoot)
    {
        PaletteDef palette = PaletteDef.Load(System.IO.Path.Combine(contentRoot, "base", "presentation", "palette.json"));
        var merged = UiData.Merged(contentRoot, "ui-theme.json");
        var theme = new UiTheme(merged?.Json ?? [], palette);
        if (merged == null) theme.Errors.Insert(0, "presentation/ui-theme.json: missing");
        return theme;
    }

    public UiTheme(JsonObject json, PaletteDef palette)
    {
        Palette = palette;
        var raw = new Dictionary<string, string>(StringComparer.Ordinal);
        if (json["color"] is JsonObject colors)
            foreach ((string k, JsonNode? v) in colors) raw[k] = UiData.Str(v);
        RawColors = raw;
        var resolved = new Dictionary<string, Rgba>(StringComparer.Ordinal);
        foreach (string k in raw.Keys)
            if (Resolve(k, raw, palette, resolved, [], out string? err) is Rgba c) resolved[k] = c;
            else Errors.Add($"presentation/ui-theme.json [color.{k}]: {err}");
        Colors = resolved;
        Space = Nums(json["space"], "space");
        Radius = Nums(json["radius"], "radius");
        Stroke = Nums(json["stroke"], "stroke");
        Size = Nums(json["size"], "size");

        var type = new Dictionary<string, TypeToken>(StringComparer.Ordinal);
        FloorPct = 2.75;
        LinePitch = 1.18;
        if (json["type"] is JsonObject t)
            foreach ((string k, JsonNode? v) in t)
            {
                if (k == "floor") { FloorPct = UiData.Num(v, 2.75); continue; }
                if (k == "linePitch") { LinePitch = UiData.Num(v, 1.18); continue; }
                if (v is not JsonObject o) { Errors.Add($"presentation/ui-theme.json [type.{k}]: not an object"); continue; }
                double pct = UiData.Num(o["pct"], -1);
                if (pct <= 0) { Errors.Add($"presentation/ui-theme.json [type.{k}.pct]: needs a size in % of screen height"); continue; }
                type[k] = new TypeToken(k, pct, (int)UiData.Num(o["weight"], 400), UiData.Strs(o["features"]));
            }
        Type = type;

        var motion = new Dictionary<string, MotionToken>(StringComparer.Ordinal);
        if (json["motion"] is JsonObject m)
            foreach ((string k, JsonNode? v) in m)
            {
                if (v is not JsonObject o) { Errors.Add($"presentation/ui-theme.json [motion.{k}]: not an object"); continue; }
                string reduced = UiData.Str(o["reduced"]);
                if (!IsTwin(reduced)) Errors.Add($"presentation/ui-theme.json [motion.{k}.reduced]: '{reduced}' is not a reduced-motion twin (cut, fade:<s>, static, unchanged)");
                double? flash = o["flashSwing"] == null ? null : UiData.Num(o["flashSwing"]);
                motion[k] = new MotionToken(k, UiData.Num(o["s"]), UiData.Str(o["ease"], "linear"), UiData.Num(o["hz"]), UiData.Num(o["swing"]), reduced, flash);
            }
        Motion = motion;

        JsonObject f = json["font"] as JsonObject ?? [];
        Font = new FontTokens(UiData.Str(f["regular"]), UiData.Str(f["bold"]), UiData.Str(f["narrow"], UiData.Str(f["regular"])), UiData.Str(f["narrowBold"], UiData.Str(f["bold"])), UiData.Strs(f["fallback"]));
        if (Font.Regular.Length == 0 || Font.Bold.Length == 0) Errors.Add("presentation/ui-theme.json [font]: needs regular and bold font files");

        JsonObject l = json["lint"] as JsonObject ?? [];
        var pairs = new List<(string, string, double)>();
        if (l["contrastPairs"] is JsonArray pa)
            foreach (JsonNode? p in pa)
                if (p is JsonArray x && x.Count == 3) pairs.Add((UiData.Str(x[0]), UiData.Str(x[1]), UiData.Num(x[2])));
                else Errors.Add("presentation/ui-theme.json [lint.contrastPairs]: each entry is [fg, bg, ratio]");
        JsonObject de = l["deltaE"] as JsonObject ?? [];
        var waivers = new List<ThemeWaiver>();
        if (de["waivers"] is JsonArray wa)
            foreach (JsonNode? w in wa)
                if (w is JsonObject wo && UiData.Str(wo["why"]).Length > 0) waivers.Add(new ThemeWaiver(UiData.Str(wo["token"]), UiData.Str(wo["against"]), UiData.Str(wo["why"])));
                else Errors.Add("presentation/ui-theme.json [lint.deltaE.waivers]: each waiver needs token, against and why");
        Lint = new ThemeLintDef(pairs, UiData.Num(de["min"], 15), UiData.Strs(de["tokens"]), UiData.Strs(de["against"]), UiData.Str(l["gold"], "#FFC83D"), waivers);
        foreach ((string fg, string bg, _) in pairs)
            foreach (string n in new[] { fg, bg })
                if (!raw.ContainsKey(n)) Errors.Add($"presentation/ui-theme.json [lint.contrastPairs]: unknown token '{n}'");
        foreach (string n in Lint.DeltaETokens)
            if (!raw.ContainsKey(n)) Errors.Add($"presentation/ui-theme.json [lint.deltaE.tokens]: unknown token '{n}'");
    }

    private static bool IsTwin(string r) =>
        r is "cut" or "static" or "unchanged"
        || (r.StartsWith("fade:", StringComparison.Ordinal) && double.TryParse(r.AsSpan(5), NumberStyles.Float, CultureInfo.InvariantCulture, out double s) && s > 0);

    private Dictionary<string, double> Nums(JsonNode? n, string group)
    {
        var d = new Dictionary<string, double>(StringComparer.Ordinal);
        if (n is JsonObject o)
            foreach ((string k, JsonNode? v) in o)
            {
                double x = UiData.Num(v, double.NaN);
                if (double.IsNaN(x)) Errors.Add($"presentation/ui-theme.json [{group}.{k}]: not a number");
                else d[k] = x;
            }
        return d;
    }

    /// <summary>Follow a colour value through its aliases (cycle-safe).</summary>
    private static Rgba? Resolve(string key, Dictionary<string, string> raw, PaletteDef palette, Dictionary<string, Rgba> done, HashSet<string> path, out string? error)
    {
        error = null;
        if (done.TryGetValue(key, out Rgba known)) return known;
        if (!path.Add(key)) { error = $"alias cycle through '{key}'"; return null; }
        string v = raw[key];
        Rgba? result = ResolveValue(v, raw, palette, done, path, out error);
        path.Remove(key);
        return result;
    }

    /// <summary>A colour value or alias (<c>@token</c>, <c>@players[n]</c>, <c>@hostile</c>, <c>@gold</c> = the lint's gold) → colour.</summary>
    internal static Rgba? ResolveValue(string v, Dictionary<string, string> raw, PaletteDef palette, Dictionary<string, Rgba> done, HashSet<string> path, out string? error)
    {
        error = null;
        if (!v.StartsWith('@'))
        {
            if (Rgba.TryParse(v, out Rgba c)) return c;
            error = $"'{v}' is not #RRGGBB, #RRGGBBAA or an @alias";
            return null;
        }
        string a = v[1..];
        if (a == "hostile") return Rgba.TryParse(palette.Hostile, out Rgba h) ? h : Fail($"palette.json hostile '{palette.Hostile}' is not a colour", out error);
        if (a.StartsWith("players[", StringComparison.Ordinal) && a.EndsWith(']'))
        {
            if (!int.TryParse(a.AsSpan(8, a.Length - 9), NumberStyles.None, CultureInfo.InvariantCulture, out int i) || i < 0 || i >= palette.Players.Length)
                return Fail($"'{v}': palette.json has {palette.Players.Length} player colours", out error);
            return Rgba.TryParse(palette.Players[i], out Rgba p) ? p : Fail($"palette.json players[{i}] is not a colour", out error);
        }
        if (!raw.ContainsKey(a)) return Fail($"'{v}': unknown token", out error);
        Rgba? r = Resolve(a, raw, palette, done, path, out error);
        if (r is Rgba ok) done[a] = ok;
        return r;
    }

    private static Rgba? Fail(string message, out string? error)
    {
        error = message;
        return null;
    }

    /// <summary>The colours an <c>against</c> entry names: <c>@hostile</c>, <c>@gold</c>, <c>@players</c> (all four) or a token.</summary>
    public IEnumerable<(string Name, Rgba Color)> Against(string entry)
    {
        switch (entry)
        {
            case "@hostile":
                if (Rgba.TryParse(Palette.Hostile, out Rgba h)) yield return ("hostile", h);
                break;
            case "@gold":
                if (Rgba.TryParse(Lint.Gold, out Rgba g)) yield return ("gold", g);
                break;
            case "@players":
                for (int i = 0; i < Palette.Players.Length; i++)
                    if (Rgba.TryParse(Palette.Players[i], out Rgba p)) yield return ($"P{i + 1}", p);
                break;
            default:
                if (Colors.TryGetValue(entry.TrimStart('@'), out Rgba c)) yield return (entry, c);
                break;
        }
    }

    /// <summary>Every type token's pixel size at a text scale (1.0 / 1.15 / 1.3).</summary>
    public IEnumerable<(string Name, int Px)> TypePx(double scale) => Type.Values.Select(t => (t.Name, (int)Math.Round(t.Px * scale)));
}
