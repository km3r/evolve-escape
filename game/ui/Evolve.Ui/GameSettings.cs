using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json.Nodes;

namespace Evolve.Ui;

public enum SettingKind { Choice, Percent }

/// <summary>
/// One global setting (ui-ux §18.5): a key in the profile's <see cref="ProfileData.Settings"/>, the values it may take
/// (stored as strings), their labels, the group heading it sits under, and a one-line help.
/// </summary>
public sealed record SettingDef(string Key, string Group, string Label, SettingKind Kind, string[] Values, string[] Labels, string Default, string Help)
{
    public int DefaultIndex => Math.Max(0, Array.IndexOf(Values, Default));

    /// <summary>The Settings page it sits on (ui-ux §20.7.1: GENERAL or ACCESSIBILITY).</summary>
    public string Page { get; init; } = GameSettings.General;
}

/// <summary>
/// The settings rows from <c>presentation/settings.json</c> (ADR-0006 §6 rows as data, N1 Issue 20): pages, rows and the
/// "Coming later" line. Rows whose ID the client doesn't apply are skipped and reported in <see cref="Issues"/>.
/// </summary>
public sealed class SettingsBook
{
    public required string[] Pages { get; init; }
    public required IReadOnlyList<SettingDef> Rows { get; init; }
    public required string[] ComingLater { get; init; }
    /// <summary>Errors (a known setting with no row, a bad row) and warnings (unknown IDs, skipped) found while loading.</summary>
    public List<string> Errors { get; } = [];
    public List<string> Warnings { get; } = [];

    /// <summary>Load and check <c>presentation/settings.json</c> from the packs under <paramref name="contentRoot"/>.</summary>
    public static SettingsBook Load(string contentRoot)
    {
        var merged = UiData.Merged(contentRoot, "settings.json");
        var book = new SettingsBook { Pages = merged is { } m0 ? UiData.Strs(m0.Json["pages"]) : [], Rows = Parse(merged?.Json, out var errors, out var warnings), ComingLater = merged is { } m1 ? UiData.Strs(m1.Json["comingLater"]) : [] };
        if (merged == null) book.Errors.Add("presentation/settings.json: missing (no settings rows)");
        book.Errors.AddRange(errors);
        book.Warnings.AddRange(warnings);
        foreach (string key in GameSettings.Known)
            if (!book.Rows.Any(r => r.Key == key)) book.Errors.Add($"presentation/settings.json: no row for the setting '{key}' (the client reads it)");
        foreach (SettingDef r in book.Rows)
            if (r.Page != GameSettings.FileOnly && Array.IndexOf(book.Pages, r.Page) < 0) book.Errors.Add($"presentation/settings.json [{r.Key}.page]: '{r.Page}' is not in pages");
        return book;
    }

    private static List<SettingDef> Parse(JsonObject? json, out List<string> errors, out List<string> warnings)
    {
        errors = [];
        warnings = [];
        var rows = new List<SettingDef>();
        if (json?["rows"] is not JsonArray arr) return rows;
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (JsonNode? n in arr)
        {
            if (n is not JsonObject o) continue;
            string id = UiData.Str(o["id"]);
            string where = $"presentation/settings.json [{id}]";
            if (id.Length == 0) { errors.Add("presentation/settings.json: a row has no id"); continue; }
            if (!seen.Add(id)) { errors.Add($"{where}: duplicate row"); continue; }
            if (Array.IndexOf(GameSettings.Known, id) < 0) { warnings.Add($"{where}: no setting with this ID in this build; the row is skipped"); continue; }
            string kind = UiData.Str(o["kind"], "choice");
            string[] values, labels;
            SettingKind k;
            if (kind == "percent")
            {
                int step = (int)UiData.Num(o["step"], 10);
                if (step <= 0 || 100 % step != 0) { errors.Add($"{where}.step: must divide 100"); continue; }
                values = [.. Enumerable.Range(0, 100 / step + 1).Select(i => (i * step).ToString(CultureInfo.InvariantCulture))];
                labels = [.. values.Select(v => v + "%")];
                k = SettingKind.Percent;
            }
            else if (kind == "choice")
            {
                values = UiData.Strs(o["values"]);
                labels = UiData.Strs(o["labels"]);
                k = SettingKind.Choice;
                if (values.Length == 0 || values.Length != labels.Length) { errors.Add($"{where}: values and labels must be non-empty and the same length"); continue; }
            }
            else { errors.Add($"{where}.kind: '{kind}' is not choice or percent"); continue; }
            string def = UiData.Str(o["default"]);
            if (Array.IndexOf(values, def) < 0) { errors.Add($"{where}.default: '{def}' is not one of its values"); continue; }
            rows.Add(new SettingDef(id, UiData.Str(o["group"]), UiData.Str(o["label"], id), k, values, labels, def, UiData.Str(o["help"])) { Page = UiData.Str(o["page"], GameSettings.General) });
        }
        return rows;
    }
}

/// <summary>
/// The global settings model (ui-ux §18.5), engine-free so it is testable; the client applies the values. The rows are
/// data (<see cref="SettingsBook"/>, <c>presentation/settings.json</c>); the IDs here are the ones the client applies.
/// Reading is forgiving: a missing or invalid value means the default, and keys this build doesn't know are kept and
/// written back (like dormant profile IDs, Q-102), so an older build never wipes a newer build's settings.
/// </summary>
public sealed class GameSettings
{
    public const string Fullscreen = "video.fullscreen", WindowSize = "video.windowSize", Master = "audio.master", Mute = "audio.mute",
        Effects = "audio.effects", Interface = "audio.interface", Music = "audio.music",
        Shake = "fx.shake", BuildStrip = "hud.buildStrip", BossHp = "hud.bossHpPercent", PauseOnFocusLoss = "ui.pauseOnFocusLoss", OpenAllSteps = "game.openAllSteps",
        FlashReduction = "fx.flashReduction", ReducedMotion = "fx.reducedMotion", TextScale = "ui.textScale",
        ReplaysKept = "data.replaysKept";

    /// <summary>Every setting ID the client applies (a row for each must exist in the data).</summary>
    public static readonly string[] Known = [Fullscreen, WindowSize, Master, Effects, Interface, Music, Mute, Shake, BuildStrip, BossHp, PauseOnFocusLoss, OpenAllSteps, FlashReduction, ReducedMotion, TextScale, ReplaysKept];

    /// <summary>The Settings pages the client lays out specially (ui-ux §20.7.1).</summary>
    public const string General = "GENERAL", Sound = "SOUND", Accessibility = "ACCESSIBILITY";
    /// <summary>Settings kept in the profile file with no row on any page yet (the General page is full until the N2 UI redesign).</summary>
    public const string FileOnly = "FILE";

    private static SettingsBook? _book;

    /// <summary>The loaded rows (set once at startup with <see cref="Use"/>).</summary>
    public static SettingsBook Book => _book ?? throw new InvalidOperationException("settings rows not loaded: call GameSettings.Use(SettingsBook.Load(contentRoot)) first");

    public static void Use(SettingsBook book) => _book = book;

    /// <summary>The Settings pages in tab order (data).</summary>
    public static string[] Pages => Book.Pages;

    /// <summary>Text size steps in percent (Q-117: 100 / 115 / 130; the text-size row's values).</summary>
    public static string[] TextScales => Def(TextScale).Values;

    /// <summary>The largest text scale the shared-quadrant layouts (3–4P) draw at (Q-182: no 130% at 3–4P).</summary>
    public const float QuadrantMaxTextScale = 1.15f;

    /// <summary>
    /// The text scale screens draw at for a chosen scale and player count (Q-182): 1–2P use the setting as is; 3–4P cap it
    /// at <see cref="QuadrantMaxTextScale"/>. The stored setting never changes, so 130% comes back when the count drops.
    /// </summary>
    public static float EffectiveTextScale(float chosen, int players) => players >= 3 ? Math.Min(chosen, QuadrantMaxTextScale) : chosen;

    /// <summary>Every setting in page order (data).</summary>
    public static IReadOnlyList<SettingDef> All => Book.Rows;

    /// <summary>The settings on one page, in order.</summary>
    public static IReadOnlyList<SettingDef> OnPage(string page) => [.. All.Where(d => d.Page == page)];

    /// <summary>Settings the HUD can't honour yet: no rows, one "Coming later" line (§18.5, Q-106; data).</summary>
    public static string[] ComingLater => Book.ComingLater;

    private readonly Dictionary<string, string> _values = new(StringComparer.Ordinal);

    public GameSettings(IReadOnlyDictionary<string, string>? saved = null)
    {
        if (saved != null)
            foreach ((string k, string v) in saved) _values[k] = v; // unknown keys stay (written back on save)
    }

    public static SettingDef Def(string key) => All.First(d => d.Key == key);

    /// <summary>The stored value, or the default when it is missing or not one of the allowed values.</summary>
    public string Get(string key)
    {
        SettingDef d = Def(key);
        return _values.TryGetValue(key, out string? v) && Array.IndexOf(d.Values, v) >= 0 ? v : d.Default;
    }

    public int Index(string key) => Array.IndexOf(Def(key).Values, Get(key));
    public string Label(string key) => Def(key).Labels[Index(key)];
    public bool On(string key) => Get(key) == "true";
    /// <summary>A percent setting as 0–1.</summary>
    public float Fraction(string key) => int.Parse(Get(key), CultureInfo.InvariantCulture) / 100f;
    public bool IsDefault(string key) => Get(key) == Def(key).Default;
    /// <summary>How many play sessions' replays to keep (0 = all).</summary>
    public int ReplayKeep => int.Parse(Get(ReplaysKept), CultureInfo.InvariantCulture);

    public void Set(string key, string value)
    {
        if (Array.IndexOf(Def(key).Values, value) < 0) throw new ArgumentException($"'{value}' is not a value of {key}");
        _values[key] = value;
    }

    /// <summary>
    /// ◀ / ▶: the previous or next value that <paramref name="allowed"/> accepts (all by default), clamped at the ends
    /// (no wrap). Returns true when it changed.
    /// </summary>
    public bool Step(string key, int dir, Func<string, bool>? allowed = null)
    {
        SettingDef d = Def(key);
        for (int i = Index(key) + Math.Sign(dir); i >= 0 && i < d.Values.Length && dir != 0; i += Math.Sign(dir))
        {
            if (allowed != null && !allowed(d.Values[i])) continue;
            _values[key] = d.Values[i];
            return true;
        }
        return false;
    }

    /// <summary>Whether a step that way would change the value (◀ / ▶ dim at a range end).</summary>
    public bool CanStep(string key, int dir, Func<string, bool>? allowed = null)
    {
        SettingDef d = Def(key);
        for (int i = Index(key) + Math.Sign(dir); i >= 0 && i < d.Values.Length && dir != 0; i += Math.Sign(dir))
            if (allowed == null || allowed(d.Values[i])) return true;
        return false;
    }

    /// <summary>Per-device Tips keys (build legibility round 3): <c>tips.&lt;device&gt;</c> = "on" / "off". Not a row: set at character select and from the pause menu.</summary>
    public const string TipsPrefix = "tips.";

    /// <summary>
    /// Whether a device's player sees break-screen tips. No stored value means off (choice S-b): hold View
    /// explains the screen, and one press at character select or on the pause card turns tips on for that device from then on.
    /// </summary>
    public bool TipsFor(string deviceKey) => _values.TryGetValue(TipsPrefix + deviceKey, out string? v) && v == "on";

    public void SetTips(string deviceKey, bool on) => _values[TipsPrefix + deviceKey] = on ? "on" : "off";

    /// <summary>Every known setting back to its default (unknown keys are kept).</summary>
    public void ResetAll()
    {
        foreach (SettingDef d in All) _values[d.Key] = d.Default;
    }

    /// <summary>For <see cref="ProfileData.Settings"/>: every known setting's current value, plus unknown keys as loaded.</summary>
    public Dictionary<string, string> ToDictionary()
    {
        var all = new Dictionary<string, string>(_values, StringComparer.Ordinal);
        foreach (SettingDef d in All) all[d.Key] = Get(d.Key);
        return all;
    }

    /// <summary>"1280x800" → (1280, 800); null when it doesn't parse.</summary>
    public static (int W, int H)? ParseResolution(string s)
    {
        string[] p = s.Split('x');
        return p.Length == 2 && int.TryParse(p[0], NumberStyles.None, CultureInfo.InvariantCulture, out int w) && int.TryParse(p[1], NumberStyles.None, CultureInfo.InvariantCulture, out int h) && w > 0 && h > 0
            ? (w, h) : null;
    }
}
