using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Evolve.Client.Playtest;
using Evolve.Core.Menus;
using Godot;

namespace Evolve.Client.Ui;

/// <summary>
/// SCENARIOS › TUNING &amp; TOOLS (docs/tech/playtest-tools.md): start-of-run tuning knobs (tuning.json), the pulse survey
/// mode and where the session folders are. A on the entry edits the pane: ↑↓ row, ◀▶ change, A on "Reset" or "Open
/// folder", B back to the list. Values are saved in the playtest prefs (never the profile) and apply from the next run.
/// </summary>
public sealed partial class MainMenu
{
    /// <summary>Start-of-run knobs, expanded over the content. Set by Main.</summary>
    public IReadOnlyList<TuningKnobDef> PtKnobs { get; set; } = [];

    /// <summary>The playtest prefs this page edits. Set by Main.</summary>
    public PlaytestPrefs PtPrefs { get; set; } = new();

    /// <summary>Called after every change (Main saves the prefs).</summary>
    public Action? PtPrefsChanged { get; set; }

    /// <summary>The playtest sessions folder (shown, and opened with A on its row).</summary>
    public string PtFolder { get; set; } = "";

    private bool _toolsEditing;
    private int _toolRow, _toolScroll;

    private enum ToolKind { Pulse, Knob, Reset, Folder }
    private sealed record ToolRow(ToolKind Kind, TuningKnobDef? Knob = null, string Group = "");

    private List<ToolRow> ToolRows
    {
        get
        {
            var rows = new List<ToolRow> { new(ToolKind.Pulse) };
            rows.AddRange(PtKnobs.Select(k => new ToolRow(ToolKind.Knob, k, k.Group)));
            rows.Add(new ToolRow(ToolKind.Reset));
            rows.Add(new ToolRow(ToolKind.Folder));
            return rows;
        }
    }

    private int ActiveKnobs => PtKnobs.Count(k => PtPrefs.Knobs.TryGetValue(k.Id, out double v) && v != k.Default);

    private string ToolsMeta() => ActiveKnobs > 0 ? $"{ActiveKnobs} knob(s) tuned" : "untuned · pulse " + PtPrefs.Pulse;

    private void ToolsInput(MenuEdges e, bool back)
    {
        List<ToolRow> rows = ToolRows;
        if (back) { _toolsEditing = false; return; }
        if (e.StepY != 0) _toolRow = Math.Clamp(_toolRow + e.StepY, 0, rows.Count - 1);
        else if (e.StepX != 0) StepTool(rows[_toolRow], e.StepX);
        else if (e.Pressed(Btn.A)) ActivateTool(rows[_toolRow]);
    }

    private void ToolsClick(int row, int dir)
    {
        List<ToolRow> rows = ToolRows;
        if (row < 0 || row >= rows.Count) return;
        _toolsEditing = true;
        _toolRow = row;
        if (dir != 0) StepTool(rows[row], dir);
        else ActivateTool(rows[row]);
    }

    private void StepTool(ToolRow r, int dir)
    {
        switch (r.Kind)
        {
            case ToolKind.Pulse:
                int i = Array.IndexOf(PlaytestPrefs.PulseModes, PtPrefs.Pulse);
                PtPrefs.Pulse = PlaytestPrefs.PulseModes[Math.Clamp((i < 0 ? 0 : i) + dir, 0, PlaytestPrefs.PulseModes.Length - 1)];
                break;
            case ToolKind.Knob:
                TuningKnobDef k = r.Knob!;
                double now = PtPrefs.Knobs.TryGetValue(k.Id, out double v) ? v : k.Default;
                int at = Array.IndexOf(k.Steps, now);
                if (at < 0) at = Array.IndexOf(k.Steps, k.Default);
                double next = k.Steps[Math.Clamp(at + dir, 0, k.Steps.Length - 1)];
                if (next == k.Default) PtPrefs.Knobs.Remove(k.Id);
                else PtPrefs.Knobs[k.Id] = next;
                break;
            default: return;
        }
        PtPrefsChanged?.Invoke();
    }

    private void ActivateTool(ToolRow r)
    {
        switch (r.Kind)
        {
            case ToolKind.Reset:
                PtPrefs.Knobs.Clear();
                PtPrefsChanged?.Invoke();
                Toast("Every knob back to its default");
                break;
            case ToolKind.Folder:
                if (PtFolder.Length > 0) { System.IO.Directory.CreateDirectory(PtFolder); OS.ShellOpen(PtFolder); }
                break;
            default:
                StepTool(r, +1);
                break;
        }
    }

    /// <summary>The folder's last two parts (a full path never fits, and the fit rules forbid "…").</summary>
    private string ShortFolder()
    {
        string[] parts = PtFolder.Replace('\\', '/').TrimEnd('/').Split('/');
        return parts.Length >= 2 ? $"{parts[^2]}/{parts[^1]}" : PtFolder;
    }

    private void PaintTools(UiCanvas c)
    {
        Ui.Text(c, new Vector2(PtPaneX, 100), "Tuning & tools", 30, Ui.Txt, Ui.Bold, PtPaneW);
        Ui.Para(c, new Vector2(PtPaneX, 142), "Start-of-run knobs change content numbers for the next runs (data files never change; replays and reports record them). Mid-run: F6. Notes: F2 or Start › NOTE.",
            20, Ui.Txt2, PtPaneW, 3 * Ui.LineH(20));
        List<ToolRow> rows = ToolRows;
        const float top = 218, rowH = 38, bottom = 712;
        int shown = (int)((bottom - top) / rowH);
        _toolRow = Math.Clamp(_toolRow, 0, rows.Count - 1);
        _toolScroll = Math.Clamp(_toolScroll, Math.Max(0, _toolRow - shown + 2), Math.Min(_toolRow, Math.Max(0, rows.Count - shown)));
        float y = top;
        string group = "";
        for (int i = _toolScroll; i < rows.Count && y + rowH <= bottom; i++)
        {
            ToolRow r = rows[i];
            if (r.Kind == ToolKind.Knob && r.Group != group)
            {
                group = r.Group;
                Ui.Text(c, new Vector2(PtPaneX, y + 6), group.ToUpperInvariant(), 18, Ui.Off, Ui.Bold, PtPaneW);
                y += 30;
                if (y + rowH > bottom) break;
            }
            bool cur = _toolsEditing && i == _toolRow;
            var rr = new Rect2(PtPaneX - 8, y, PtPaneW + 8, rowH - 4);
            if (cur) Ui.Box(c, rr, Ui.Card, Ui.Txt, 2, 4);
            (string label, string value, bool changed) = r.Kind switch
            {
                ToolKind.Pulse => ("Pulse survey after each wave", PtPrefs.Pulse switch { PlaytestPrefs.PulseScenarios => "scenarios only", var m => m }, PtPrefs.Pulse != PlaytestPrefs.PulseAlways),
                ToolKind.Knob => (r.Knob!.Label, PtPrefs.Knobs.TryGetValue(r.Knob.Id, out double v) && v != r.Knob.Default ? r.Knob.Format(v) : "default", PtPrefs.Knobs.ContainsKey(r.Knob.Id)),
                ToolKind.Reset => ("Reset every knob", ActiveKnobs > 0 ? $"{ActiveKnobs} tuned" : "", false),
                _ => ("Open the playtest folder", ShortFolder(), false),
            };
            Ui.Text(c, new Vector2(PtPaneX, y + 6), label, 22, changed ? Ui.Txt : Ui.Txt2, changed ? Ui.Bold : null, 430);
            Ui.Text(c, new Vector2(PtPaneX + 440, y + 6), (r.Kind is ToolKind.Pulse or ToolKind.Knob ? "◀ " + value + " ▶" : value), 20,
                changed ? Ui.Txt : Ui.Txt2, changed ? Ui.Bold : null, PtPaneW - 440, r.Kind == ToolKind.Folder ? HorizontalAlignment.Left : HorizontalAlignment.Center);
            if (r.Kind is ToolKind.Pulse or ToolKind.Knob)
            {
                _hits.Add((new Rect2(PtPaneX + 440, y, 60, rowH), -10 - i, -1));
                _hits.Add((new Rect2(PtPaneX + PtPaneW - 60, y, 60, rowH), -10 - i, +1));
            }
            else _hits.Add((rr, -10 - i, 0));
            y += rowH;
        }
        HintBar(c, _toolsEditing ? [("↑↓", "Row"), ("◀▶", "Change"), ("A", "Select"), ("B", "List")] : [("A", "Edit"), ("↑↓", "Entry"), ("B", "Back")]);
        _hits.Add((new Rect2(1000, 744, 242, 32), -2, 0));
    }
}
