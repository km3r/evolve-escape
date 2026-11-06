using System;
using System.Collections.Generic;
using Evolve.Core.Runs;
using Evolve.Core.Simulation;
using Godot;

namespace Evolve.Client;

/// <summary>One line in a player's break panel: a label, and the action it sends (null = a heading or info line).</summary>
public sealed record BreakEntry(string Label, BreakCommand? Command = null, bool Enabled = true, BreakCommand? Alt = null,
                                Func<IReadOnlyList<StatChange>>? Preview = null);

/// <summary>
/// Builds a section of a player's break panel from the world (M2): picks, the shop and ready each add their own
/// provider, so new break mechanics add a provider here instead of editing the panel.
/// </summary>
public delegate void BreakSection(World world, int slot, List<BreakEntry> entries);

/// <summary>
/// The between-wave panels (M2 Issue 2, greybox): one per joined player, in the screen quadrants. Each player moves a
/// cursor up/down and confirms; entries come from <see cref="Sections"/>. The sim decides every outcome: a rejected
/// action shows its reason for a moment.
/// </summary>
public sealed class BreakPanels
{
    private readonly CanvasLayer _layer;
    private readonly Label[] _labels = new Label[SimConstants.MaxPlayers];
    private readonly ColorRect[] _backs = new ColorRect[SimConstants.MaxPlayers];
    private readonly int[] _cursor = new int[SimConstants.MaxPlayers];
    private readonly (string Text, double Until)[] _message = new (string, double)[SimConstants.MaxPlayers];
    private readonly List<BreakEntry>[] _entries = [[], [], [], []];
    private double _time;

    /// <summary>Panel sections in display order. Ready is always last.</summary>
    public List<BreakSection> Sections { get; } = [];

    public BreakPanels(Node parent)
    {
        _layer = new CanvasLayer { Layer = 3, Visible = false };
        parent.AddChild(_layer);
        for (int p = 0; p < SimConstants.MaxPlayers; p++)
        {
            var pos = new Vector2(p % 2 == 0 ? 40 : 680, p < 2 ? 100 : 440);
            _backs[p] = new ColorRect { Position = pos, Size = new Vector2(560, 300), Color = new Color(0.05f, 0.05f, 0.08f, 0.85f) };
            _layer.AddChild(_backs[p]);
            _labels[p] = new Label { Position = pos + new Vector2(18, 12), Size = new Vector2(524, 276) };
            _labels[p].AddThemeFontSizeOverride("font_size", 22);
            _labels[p].AddThemeColorOverride("font_color", WorldView.PlayerColors[p].Lerp(Colors.White, 0.55f));
            _layer.AddChild(_labels[p]);
        }
    }

    /// <summary>Per frame: show the panels during a break and act on each player's menu presses.</summary>
    /// <param name="nav">Menu presses for a slot this frame (edges): vertical move, confirm, back.</param>
    /// <param name="act">Send a break action (through the session, so it's recorded).</param>
    private readonly bool[] _detail = new bool[SimConstants.MaxPlayers];

    public void Update(World w, double delta, Func<int, (int Y, bool Confirm, bool Back, bool Alt, bool Detail)> nav, Func<BreakCommand, ActionResult> act)
    {
        _time += delta;
        _layer.Visible = w.InBreak;
        if (!w.InBreak) return;
        RunView run = w.Run!.Value;
        for (int p = 0; p < SimConstants.MaxPlayers; p++)
        {
            bool show = w.IsActive(p);
            _labels[p].Visible = _backs[p].Visible = show;
            if (!show) continue;

            List<BreakEntry> entries = _entries[p];
            entries.Clear();
            foreach (BreakSection section in Sections) section(w, p, entries);
            entries.Add(w.IsReady(p)
                ? new BreakEntry("READY  (B: not ready)", null)
                : new BreakEntry($"Ready for wave {run.WaveIndex + 2} of {run.WaveCount}", new BreakCommand(p, "action/ready")));

            (int y, bool confirm, bool back, bool alt, bool detail) = nav(p);
            if (detail) _detail[p] = !_detail[p];
            _cursor[p] = Next(entries, _cursor[p], y);
            if (alt && _cursor[p] < entries.Count && entries[_cursor[p]].Alt is BreakCommand a) Send(p, a, act);
            if (back && w.IsReady(p)) Send(p, new BreakCommand(p, "action/ready", Index: 0), act);
            else if (confirm && _cursor[p] < entries.Count && entries[_cursor[p]].Command is BreakCommand c && entries[_cursor[p]].Enabled) Send(p, c, act);

            var text = new System.Text.StringBuilder();
            text.AppendLine($"P{p + 1}  ·  BREAK  ·  next: wave {run.WaveIndex + 2} of {run.WaveCount}");
            if (run.NudgeTicksLeft > 0) text.AppendLine($"(everyone else is ready: {MathF.Ceiling(run.NudgeTicksLeft / (float)SimConstants.TickRate):0}s)");
            else if (run.NudgeTicksLeft == 0 && !w.IsReady(p)) text.AppendLine("(everyone else is ready and waiting on you)");
            text.AppendLine();
            // A window around the cursor: the panel scrolls when picks + shop don't fit (smaller quadrants in co-op).
            int window = w.Setup.PlayerCount == 1 ? 18 : 9;
            int first = Math.Clamp(_cursor[p] - window / 2, 0, Math.Max(0, entries.Count - window));
            int last = Math.Min(entries.Count, first + window);
            if (first > 0) text.AppendLine("   ...");
            for (int i = first; i < last; i++)
            {
                BreakEntry e = entries[i];
                string mark = e.Command == null ? "  " : i == _cursor[p] ? "> " : "  ";
                text.AppendLine(mark + e.Label + (e.Enabled ? "" : "  (unavailable)"));
            }
            if (last < entries.Count) text.AppendLine("   ...");
            // Before → after for the entry under the cursor (Issue 14): changed stats only, or every stat (Y / Tab).
            if (_cursor[p] < entries.Count && entries[_cursor[p]].Preview is { } preview)
            {
                var changes = preview();
                text.AppendLine(_detail[p] ? "   all stats (Y / Tab: changes only):" : "   changes (Y / Tab: all stats):");
                foreach (StatChange c in changes)
                    if (_detail[p] || c.Changed)
                        text.AppendLine($"     {c.Stat.Display}  {BreakSections.Format(c.Stat, c.Before)} → {BreakSections.Format(c.Stat, c.After)}");
            }
            if (_time < _message[p].Until) text.AppendLine().AppendLine(_message[p].Text);
            _labels[p].Text = text.ToString().Replace("\r\n", "\n"); // Godot treats '\r' as a line break too
            _backs[p].Size = new Vector2(560, _labels[p].GetMinimumSize().Y + 24); // fit the text
        }
    }

    private void Send(int p, BreakCommand c, Func<BreakCommand, ActionResult> act)
    {
        ActionResult r = act(c);
        if (!r.Ok) _message[p] = ($"Can't: {r.Reason}", _time + 2.0);
    }

    /// <summary>Move the cursor to the next selectable entry in direction <paramref name="dir"/> (clamped).</summary>
    private static int Next(List<BreakEntry> entries, int cursor, int dir)
    {
        int c = Math.Clamp(cursor, 0, Math.Max(0, entries.Count - 1));
        if (entries.Count == 0) return 0;
        if (entries[c].Command == null || dir != 0)
        {
            int step = dir < 0 ? -1 : 1;
            for (int i = c + (dir != 0 ? step : 0); i >= 0 && i < entries.Count; i += step)
                if (entries[i].Command != null) return i;
            if (entries[c].Command == null)
                for (int i = 0; i < entries.Count; i++)
                    if (entries[i].Command != null) return i;
        }
        return c;
    }
}
