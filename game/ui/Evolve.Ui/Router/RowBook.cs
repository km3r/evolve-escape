using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using Evolve.Ui.Break;

namespace Evolve.Ui.Router;

/// <summary>
/// One list row (design-system §9 "lists as data"): the main menu's items (<c>presentation/menu.json</c>) and the pause
/// menu's (<c>presentation/pause.json</c>). Its ID is what choosing it does: a screen (<c>screen/help</c>) or an action
/// (<c>action/quit</c>). <see cref="Hold"/>: the row confirms with a HoldConfirm; <see cref="Badge"/>: a small outlined tag.
/// </summary>
public sealed record RowDef(string Id, int Order, string Label, string Help, string ShownWhen, string Badge, bool Hold);

/// <summary>A list of rows from one presentation file, merged across packs; rows whose ID nothing answers are skipped and reported.</summary>
public sealed class RowBook
{
    private readonly List<RowDef> _rows = [];

    public string File { get; }
    public IReadOnlyList<RowDef> All => _rows;
    public List<string> Errors { get; } = [];
    public List<string> Warnings { get; } = [];

    private RowBook(string file) => File = file;

    public RowDef? Get(string? id) => _rows.FirstOrDefault(r => r.Id == id);

    /// <summary>
    /// Load <c>presentation/<paramref name="file"/></c>. <paramref name="answers"/>: whether this build has a screen or
    /// action with the row's ID (else the row is skipped with a warning); <paramref name="conditions"/>: known condition IDs.
    /// </summary>
    public static RowBook Load(string contentRoot, string file, Func<string, bool>? answers = null, Conditions<IRowView>? conditions = null)
    {
        var book = new RowBook(file);
        var merged = UiData.Merged(contentRoot, file);
        if (merged == null) { book.Errors.Add($"presentation/{file}: missing"); return book; }
        if (merged.Value.Json["rows"] is not JsonObject rows) { book.Errors.Add($"presentation/{file}: no 'rows' object"); return book; }
        foreach ((string id, JsonNode? node) in rows)
        {
            string where = $"presentation/{file} [{id}]";
            if (node is not JsonObject o) { book.Errors.Add($"{where}: must be an object"); continue; }
            if (!(id.StartsWith("screen/", StringComparison.Ordinal) || id.StartsWith("action/", StringComparison.Ordinal)))
                book.Errors.Add($"{where}: a row ID is a screen (screen/…) or an action (action/…)");
            foreach ((string key, _) in o)
                if (key is not ("order" or "label" or "help" or "shownWhen" or "badge" or "hold" or "notes"))
                    book.Errors.Add($"{where}.{key}: unknown field");
            var row = new RowDef(id, (int)UiData.Num(o["order"]), UiData.Str(o["label"]), UiData.Str(o["help"]),
                UiData.Str(o["shownWhen"], Conditions<IRowView>.Always), UiData.Str(o["badge"]), o["hold"] is JsonValue v && v.TryGetValue(out bool h) && h);
            if (row.Label.Length == 0) book.Errors.Add($"{where}.label: missing");
            if (conditions != null && !conditions.Has(row.ShownWhen)) book.Errors.Add($"{where}.shownWhen: no condition '{row.ShownWhen}' is registered");
            if (answers != null && !answers(id)) { book.Warnings.Add($"{where}: no screen or action with this ID in this build; the row is skipped"); continue; }
            book._rows.Add(row);
        }
        book._rows.Sort((a, b) => a.Order != b.Order ? a.Order.CompareTo(b.Order) : string.CompareOrdinal(a.Id, b.Id));
        return book;
    }

    /// <summary>The rows shown now, in order.</summary>
    public List<RowDef> Shown(Conditions<IRowView> conditions, IRowView view) => [.. _rows.Where(r => conditions.Eval(r.ShownWhen, view))];
}

/// <summary>
/// The core row conditions (main menu, pause): each reads the host's flag of the same name, so a host sets
/// <c>view.Set(RowConds.LabHost, lab != null)</c> and data says <c>"shownWhen": "cond/lab-host"</c>.
/// </summary>
public static class RowConds
{
    public const string LabHost = "cond/lab-host", CodexHost = "cond/codex-host", PlaytestScenarios = "cond/playtest-scenarios", InWave = "cond/in-wave", Multiplayer = "cond/multiplayer",
        NotesEnabled = "cond/notes-enabled"; // playtest tools: the pause NOTE row (docs/tech/playtest-tools.md)

    public static Conditions<IRowView> Core()
    {
        var c = new Conditions<IRowView>();
        foreach (string id in new[] { LabHost, CodexHost, PlaytestScenarios, InWave, Multiplayer, NotesEnabled }) c.Register(id, v => v.Flag(id));
        return c;
    }
}

/// <summary>A row view backed by a set of flags (the host sets them; tests too).</summary>
public sealed class FlagView : IRowView
{
    private readonly HashSet<string> _on = new(StringComparer.Ordinal);

    public FlagView Set(string name, bool on)
    {
        if (on) _on.Add(name);
        else _on.Remove(name);
        return this;
    }

    public bool Flag(string name) => _on.Contains(name);
}

/// <summary>
/// What the core client answers (its <c>IUiModule</c> registers exactly these; the self-test checks it), so
/// <c>validate</c> can report data rows and sections nothing in the core build answers without starting Godot.
/// </summary>
public static class CoreUi
{
    public const string Play = "action/play", Quit = "action/quit", Resume = "action/resume", Builds = "action/builds",
        Wave = "action/wave", Players = "action/players", Restart = "action/restart", Abandon = "action/abandon",
        Note = "action/note"; // playtest tools: leave a note (docs/tech/playtest-tools.md)

    public static readonly string[] Actions = [Play, Quit, Resume, Builds, Wave, Players, Restart, Abandon, Note];

    public static readonly string[] Screens = [ScreenIds.Title, ScreenIds.Menu, ScreenIds.Help, ScreenIds.Settings, ScreenIds.Lab, ScreenIds.Codex, ScreenIds.Playtest, ScreenIds.Gallery];

    public static readonly string[] Sections = [Break.SectionIds.Picks, Break.SectionIds.Shop, Break.SectionIds.Loadout, Break.SectionIds.Trade, Break.SectionIds.Ready];

    public static bool Answers(string id) => Array.IndexOf(Actions, id) >= 0 || Array.IndexOf(Screens, id) >= 0;

    /// <summary>Every load problem in the router data (screens, break sections, menu and pause rows), as (errors, warnings).</summary>
    public static (List<string> Errors, List<string> Warnings) Validate(string contentRoot, UiTheme theme, GlyphIndex glyphs)
    {
        var errors = new List<string>();
        var warnings = new List<string>();
        ScreenBook screens = ScreenBook.Load(contentRoot, theme);
        errors.AddRange(screens.Errors);
        BreakSectionBook sections = BreakSectionBook.Load(contentRoot, null, id => Array.IndexOf(Sections, id) >= 0, glyphs);
        errors.AddRange(sections.Errors);
        warnings.AddRange(sections.Warnings);
        foreach (string file in new[] { "menu.json", "pause.json" })
        {
            RowBook rows = RowBook.Load(contentRoot, file, Answers, RowConds.Core());
            errors.AddRange(rows.Errors);
            warnings.AddRange(rows.Warnings);
        }
        errors.AddRange(RunBook.Load(contentRoot).Errors);
        errors.AddRange(CodexBook.Load(contentRoot).Errors);
        return (errors, warnings);
    }
}
