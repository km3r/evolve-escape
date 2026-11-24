using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Evolve.Core.Profile;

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
/// The global settings model (ui-ux §18.5), engine-free so it is testable; the client applies the values. A new setting
/// is one entry in <see cref="All"/> (rule 9). Reading is forgiving: a missing or invalid value means the default, and
/// keys this build doesn't know are kept and written back (like dormant profile IDs, Q-102), so an older build never
/// wipes a newer build's settings.
/// </summary>
public sealed class GameSettings
{
    public const string Fullscreen = "video.fullscreen", WindowSize = "video.windowSize", Master = "audio.master", Mute = "audio.mute",
        Shake = "fx.shake", BuildStrip = "hud.buildStrip", BossHp = "hud.bossHpPercent", PauseOnFocusLoss = "ui.pauseOnFocusLoss",
        FlashReduction = "fx.flashReduction", ReducedMotion = "fx.reducedMotion", TextScale = "ui.textScale",
        ReplaysKept = "data.replaysKept";

    /// <summary>The Settings pages in tab order (ui-ux §20.7.1).</summary>
    public const string General = "GENERAL", Accessibility = "ACCESSIBILITY";
    public static readonly string[] Pages = [General, Accessibility];
    /// <summary>Settings kept in the profile file with no row on any page yet (the General page is full until the N2 UI redesign).</summary>
    public const string FileOnly = "FILE";

    /// <summary>Text size steps in percent (Q-117: 100 / 115 / 130).</summary>
    public static readonly string[] TextScales = ["100", "115", "130"];

    private static string[] Percents(int step) => Enumerable.Range(0, 100 / step + 1).Select(i => (i * step).ToString(CultureInfo.InvariantCulture)).ToArray();
    private static string[] PercentLabels(int step) => Percents(step).Select(v => v + "%").ToArray();
    private static readonly string[] Bool = ["false", "true"];

    /// <summary>Replays kept (N1 Issue 2): the newest N play sessions' replays and summaries; "0" keeps all.</summary>
    public static readonly string[] ReplayCaps = ["20", "50", "100", "0"];

    /// <summary>Window sizes offered when not fullscreen (the client offers only those that fit the screen).</summary>
    public static readonly string[] WindowSizes = ["1280x720", "1280x800", "1600x900", "1920x1080", "2560x1440"];

    /// <summary>Every setting in page order (§18.5; the ACCESSIBILITY page §20.7.1: screen shake moved there).</summary>
    public static readonly IReadOnlyList<SettingDef> All =
    [
        new(Fullscreen, "DISPLAY", "Display mode", SettingKind.Choice, Bool, ["Windowed", "Fullscreen"], "true", "Fullscreen uses your screen's own resolution."),
        new(WindowSize, "DISPLAY", "Window size", SettingKind.Choice, WindowSizes, WindowSizes.Select(r => r.Replace("x", " × ")).ToArray(), "1280x800", "Size of the window when not fullscreen."),
        new(Master, "SOUND", "Master volume", SettingKind.Percent, Percents(10), PercentLabels(10), "100", "Everything you hear."),
        new(Mute, "SOUND", "Mute", SettingKind.Choice, Bool, ["Off", "On"], "false", "Silence all sound."),
        new(BuildStrip, "SCREEN & HUD", "Build strip (in waves)", SettingKind.Choice, ["auto", "on", "off"], ["Auto", "On", "Off"], "auto", "Your weapons and implants under your corner panel. Auto: solo only."),
        new(BossHp, "SCREEN & HUD", "Boss HP %", SettingKind.Choice, Bool, ["Off", "On"], "false", "Show the boss's health as a number."),
        new(PauseOnFocusLoss, "SCREEN & HUD", "Pause when unfocused", SettingKind.Choice, Bool, ["Off", "On"], "true", "Pause the run when the game window loses focus."),
        new(ReplaysKept, "REPLAYS", "Replays kept", SettingKind.Choice, ReplayCaps, ["20", "50", "100", "All"], "100", "Runs whose replay and summary stay on this PC. The oldest go first.") { Page = FileOnly },
        new(Shake, "COMFORT", "Screen shake", SettingKind.Percent, Percents(10), PercentLabels(10), "100", "0% turns screen shake off.") { Page = Accessibility },
        new(FlashReduction, "COMFORT", "Flash reduction", SettingKind.Choice, Bool, ["Off", "On"], "false", "Softens hit flashes, strobes and bright bursts.") { Page = Accessibility },
        new(ReducedMotion, "COMFORT", "Reduced motion", SettingKind.Choice, Bool, ["Off", "On"], "false", "Removes decorative motion. Gameplay motion stays.") { Page = Accessibility },
        new(TextScale, "TEXT", "Text size", SettingKind.Choice, TextScales, [.. TextScales.Select(v => v + "%")], "100", "Bigger text in menus, HUD and damage numbers.") { Page = Accessibility },
    ];

    /// <summary>The settings on one page, in order.</summary>
    public static IReadOnlyList<SettingDef> OnPage(string page) => [.. All.Where(d => d.Page == page)];

    /// <summary>Settings the HUD can't honour yet: no rows, one "Coming later" line (§18.5, Q-106; §20.7 built the rest).</summary>
    public static readonly string[] ComingLater = ["colorblind modes", "screen margin"];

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
