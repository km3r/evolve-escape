using System;
using System.Collections.Generic;
using System.Linq;
using Evolve.Core.Menus;
using Evolve.Ui.Router;
using Godot;

namespace Evolve.Client.Ui;

/// <summary>
/// SCENARIOS (ui-ux §18.10; temporary, remove before anything public): the guide plus premade scenarios from
/// playtest.json. A launches one: select as usual, then the run starts with the scenario's setup.
/// </summary>
public sealed partial class MainMenu
{
    private const float PtListW = 360, PtPaneX = 430, PtPaneW = 812;
    private int _ptRow, _ptPage;

    /// <summary>The playtest guide and scenarios.</summary>
    public PlaytestDoc Playtest { get; set; } = new();

    /// <summary>Why a scenario can't launch with the loaded content (null = it can).</summary>
    public Func<PlaytestScenarioDef, string?> Unavailable { get; set; } = _ => null;

    /// <summary>The scenario chosen by the last <see cref="MenuAction.Playtest"/>.</summary>
    public PlaytestScenarioDef? ChosenScenario { get; private set; }

    /// <summary>The guide, TUNING &amp; TOOLS, then the scenarios (at most <see cref="PlaytestDoc.MaxScenarios"/>; the list scrolls).</summary>
    private int PlaytestEntries => FirstScenarioRow + GroupScenarios.Length;

    /// <summary>The list on show (playtest.json <c>groups</c>): LB/RB step through them; ◀▶ too, except on the guide.</summary>
    private int _ptGroup;
    private PlaytestGroupDef Group => Playtest.Groups.Length > 0 ? Playtest.Groups[Math.Clamp(_ptGroup, 0, Playtest.Groups.Length - 1)] : new PlaytestGroupDef { Id = PlaytestDoc.PlayGroup, Title = "Play" };
    private PlaytestScenarioDef[] GroupScenarios => Playtest.InGroup(Group.Id);

    private void StepGroup(int dir)
    {
        int n = Playtest.Groups.Length;
        if (n < 2) return;
        _ptGroup = (_ptGroup + dir + n) % n;
        _ptRow = Math.Min(FirstScenarioRow, PlaytestEntries - 1); // straight to the group's first scenario
        _ptPage = _ptScroll = 0;
        _toolsEditing = false;
    }

    private void ShowPlaytestRow(int group, int row) { _ptGroup = group; _ptRow = row; _ptPage = 0; }

    /// <summary>Row 1 is TUNING &amp; TOOLS (docs/tech/playtest-tools.md); scenarios start at row 2.</summary>
    private const int ToolsRow = 1, FirstScenarioRow = 2, ListRowsShown = 9;
    private int _ptScroll;

    private PlaytestScenarioDef ScenarioAt(int row) => GroupScenarios[row - FirstScenarioRow];

    private PlaytestGuideDef Guide => Playtest.Guide ?? new PlaytestGuideDef
    {
        Summary = "content/base/presentation/playtest.json is missing.",
    };

    private void MoveScenario(int dir)
    {
        int to = Math.Clamp(_ptRow + dir, 0, PlaytestEntries - 1);
        if (to == _ptRow) return;
        _ptRow = to;
        _ptPage = 0;
        _toolsEditing = false;
    }

    private void TurnGuidePage(int dir)
    {
        if (_ptRow == 0) _ptPage = Math.Clamp(_ptPage + dir, 0, GuidePages().Count - 1);
    }

    private const float GuideTop = 148, GuideBottom = 716;
    private readonly Dictionary<float, List<List<HelpBlockDef>>> _guidePages = [];

    /// <summary>
    /// The guide's pages at the current text size: the author's page breaks, plus a new page wherever the wrapped blocks
    /// run out of room (§20.7.4 rule 2: more pages, never "…"; playtest 2026-11-16 F5).
    /// </summary>
    private List<List<HelpBlockDef>> GuidePages()
    {
        if (_guidePages.TryGetValue(Ui.TextScale, out List<List<HelpBlockDef>>? cached)) return cached;
        var pages = new List<List<HelpBlockDef>>();
        float y = GuideTop + GuideSummaryHeight();
        foreach (var p in Guide.Pages)
        {
            var cur = new List<HelpBlockDef>();
            foreach (HelpBlockDef b in p.Blocks)
            {
                float h = GuideBlockHeight(b);
                if (y + h > GuideBottom && cur.Count > 0) { pages.Add(cur); cur = []; y = GuideTop; }
                cur.Add(b);
                y += h;
            }
            pages.Add(cur);
            y = GuideTop;
        }
        if (pages.Count == 0) pages.Add([]);
        return _guidePages[Ui.TextScale] = pages;
    }

    private float GuideSummaryHeight() => Guide.Summary.Length > 0 ? Ui.Layout(Guide.Summary, 24, PtPaneW, 9999).Height + 8 : 0;

    private static float GuideBlockHeight(HelpBlockDef b) => Ui.Pitch(34) + Ui.Layout(b.Text, 24, PtPaneW - 48, 9999).Height + 12;

    /// <summary>The guide's page count at the current text size (the self-test's probe walks each).</summary>
    internal int GuidePageCount => GuidePages().Count;

    private MenuAction LaunchScenario()
    {
        if (_ptRow == 0) { TurnGuidePage(+1); return MenuAction.None; } // A on the guide turns its page
        if (_ptRow == ToolsRow) { _toolsEditing = true; return MenuAction.None; } // A edits the tools pane
        PlaytestScenarioDef s = ScenarioAt(_ptRow);
        if (Unavailable(s) is string why) { Toast("Not available: " + why); return MenuAction.None; }
        ChosenScenario = s;
        return MenuAction.Playtest;
    }

    private static string Meta(string players, int minutes) =>
        string.Join(" · ", new[] { players.Length > 0 ? players + " players" : "", minutes > 0 ? $"~{minutes} min" : "" }.Where(s => s.Length > 0));

    /// <summary>How many lines an entry draws (the self-test's "it builds" check).</summary>
    private int PlaytestLines(int row)
    {
        if (row == 0) return 1 + Guide.Pages.Sum(p => p.Blocks.Length) + (Guide.Summary.Length > 0 ? 1 : 0);
        if (row == ToolsRow) return 1 + ToolRows.Count;
        PlaytestScenarioDef s = ScenarioAt(row);
        return 1 + Ui.Wrap(s.Summary, 24, PtPaneW, 2).Count + s.Try.Length + s.Watch.Length;
    }

    private void PaintPlaytest(UiCanvas c)
    {
        Ui.Text(c, new Vector2(38, 24), "SCENARIOS", 36, Ui.Txt, Ui.Bold);
        float tx = 38 + Ui.Width("SCENARIOS", 36, Ui.Bold) + 16, tw = Ui.Width("TEMPORARY · test builds", 22) + 20;
        Ui.Box(c, new Rect2(tx, 30, tw, 32), Colors.Transparent, Ui.Rule, 1, 4);
        Ui.TextMid(c, new Vector2(tx, 30), 32, "TEMPORARY · test builds", 22, Ui.Txt2, null, tw, HorizontalAlignment.Center);
        c.DrawLine(new Vector2(38, 88), new Vector2(1242, 88), Ui.Rule, 1);
        if (Playtest.Groups.Length > 1)
        {
            // ◀ Weapons · 2 of 7 ▶, at the right of the title bar; each half is a click target.
            string name = $"{Group.Title} · {_ptGroup + 1} of {Playtest.Groups.Length}";
            var bar = new Rect2(842, 26, 400, 44);
            Ui.Box(c, bar, Ui.Card, Ui.CardLine, 1, 6);
            float keys = Ui.Button(c, bar.Position + new Vector2(10, 8), "LB", Kb, 28);
            Ui.Button(c, new Vector2(bar.End.X - 10 - keys, bar.Position.Y + 8), "RB", Kb, 28);
            Ui.TextMid(c, new Vector2(bar.Position.X + keys + 16, bar.Position.Y), 44, name, 24, Ui.Txt, Ui.Bold, bar.Size.X - 2 * keys - 32, HorizontalAlignment.Center);
            _hits.Add((new Rect2(bar.Position, new Vector2(200, 44)), -3, -1));
            _hits.Add((new Rect2(bar.Position + new Vector2(200, 0), new Vector2(200, 44)), -3, +1));
        }
        _ptRow = Math.Clamp(_ptRow, 0, PlaytestEntries - 1);
        // The list: the guide, TUNING & TOOLS, then the scenarios (title + meta, 64 px rows); it scrolls to keep the focus in view.
        _ptScroll = Math.Clamp(_ptScroll, Math.Max(0, _ptRow - ListRowsShown + 1), Math.Min(_ptRow, Math.Max(0, PlaytestEntries - ListRowsShown)));
        if (_ptScroll > 0) Ui.Text(c, new Vector2(38 + PtListW - 30, 92), "▲", 16, Ui.Txt2);
        if (_ptScroll + ListRowsShown < PlaytestEntries) Ui.Text(c, new Vector2(38 + PtListW - 30, 714), "▼", 16, Ui.Txt2);
        for (int i = _ptScroll; i < Math.Min(PlaytestEntries, _ptScroll + ListRowsShown); i++)
        {
            var r = new Rect2(38, 104 + (i - _ptScroll) * 68, PtListW, 64);
            bool on = i == _ptRow;
            string title = i == 0 ? Guide.Title : i == ToolsRow ? "Tuning & tools" : ScenarioAt(i).Title;
            string meta = i == 0 ? Meta(Guide.Players, Guide.Minutes) : i == ToolsRow ? ToolsMeta() : Meta(ScenarioAt(i).Players, ScenarioAt(i).Minutes);
            bool off = i >= FirstScenarioRow && Unavailable(ScenarioAt(i)) != null;
            if (on) Ui.Box(c, r, Ui.Card, Ui.Txt, 2, 6);
            Ui.Text(c, r.Position + new Vector2(16, 6), title, 24, off ? Ui.Off : on ? Ui.Txt : Ui.Txt2, Ui.Bold, PtListW - 28);
            Ui.Text(c, r.Position + new Vector2(16, 36), off ? "not available" : meta, 22, off ? Ui.Off : Ui.Txt2, null, PtListW - 28);
            _hits.Add((r, i, 0));
        }
        c.DrawLine(new Vector2(PtPaneX - 16, 104), new Vector2(PtPaneX - 16, 720), Ui.Rule, 1);
        if (_ptRow == 0) PaintGuide(c);
        else if (_ptRow == ToolsRow) PaintTools(c);
        else PaintScenario(c, ScenarioAt(_ptRow));
    }

    private void PaintGuide(UiCanvas c)
    {
        PlaytestGuideDef g = Guide;
        Ui.Text(c, new Vector2(PtPaneX, 100), g.Title, 30, Ui.Txt, Ui.Bold, PtPaneW - 120);
        int pages = GuidePages().Count;
        _ptPage = Math.Clamp(_ptPage, 0, pages - 1);
        if (pages > 1)
        {
            string n = $"{_ptPage + 1} / {pages}";
            Ui.Text(c, new Vector2(1242 - Ui.Width(n, 24), 104), n, 24, Ui.Txt2);
            _hits.Add((new Rect2(1100, 96, 142, 44), -1, +1));
        }
        float y = 148;
        if (_ptPage == 0 && g.Summary.Length > 0)
        {
            Ui.Para(c, new Vector2(PtPaneX, y), g.Summary, 24, Ui.Txt2, PtPaneW, 9999);
            y += GuideSummaryHeight();
        }
        foreach (HelpBlockDef b in GuidePages()[_ptPage])
        {
            if (IconByName(b.Icon) is string ic && ic != G.None) Ui.Draw(c, ic, new Vector2(PtPaneX, y + 2), 30, Ui.Txt);
            Ui.Text(c, new Vector2(PtPaneX + 48, y), b.Heading, 26, Ui.Txt, Ui.Bold, PtPaneW - 48);
            Ui.Para(c, new Vector2(PtPaneX + 48, y + Ui.Pitch(34)), b.Text, 24, Ui.Txt2, PtPaneW - 48, 9999);
            y += GuideBlockHeight(b);
        }
        HintBar(c, pages > 1 ? [("↑↓", "Scenario"), ("◀▶", "Page"), ("B", "Back")] : [("↑↓", "Scenario"), ("B", "Back")]);
        _hits.Add((new Rect2(1000, 744, 242, 32), -2, 0));
    }

    private void PaintScenario(UiCanvas c, PlaytestScenarioDef s)
    {
        string? why = Unavailable(s);
        Ui.Text(c, new Vector2(PtPaneX, 100), s.Title, 30, Ui.Txt, Ui.Bold, PtPaneW);
        Ui.Text(c, new Vector2(PtPaneX, 140), Meta(s.Players, s.Minutes), 22, Ui.Txt2);
        float y = 176;
        y += Ui.Para(c, new Vector2(PtPaneX, y), s.Summary, 24, Ui.Txt, PtPaneW, 3 * Ui.LineH(24)) + 12;
        // The lists wrap (never "…", F5); at big text sizes they step down until both fit above the Launch button.
        float ListsHeight(int fs) =>
            new[] { (s.Try, 5), (s.Watch, 4) }.Where(l => l.Item1.Length > 0)
                .Sum(l => Ui.Pitch(32) + l.Item1.Take(l.Item2).Sum(line => Ui.Layout(line, fs, PtPaneW - 22, 2 * Ui.LineH(fs)).Height + 4) + 12);
        int listFs = 24;
        while (Ui.Scaled(listFs) > Ui.MinPx && y + ListsHeight(listFs) > 656) listFs--; // down to the 20 px floor at any text size
        void List(string heading, string[] lines, int max)
        {
            if (lines.Length == 0) return;
            Ui.Text(c, new Vector2(PtPaneX, y), heading, 22, Ui.Off, Ui.Bold);
            y += Ui.Pitch(32);
            foreach (string line in lines.Take(max))
            {
                Ui.Block lb = Ui.Layout(line, listFs, PtPaneW - 22, 2 * Ui.LineH(listFs));
                c.DrawCircle(new Vector2(PtPaneX + 6, y + lb.Pitch * 0.5f), 3.5f, Ui.Txt2);
                y += Ui.Draw(c, new Vector2(PtPaneX + 22, y), lb, Ui.Txt2, PtPaneW - 22) + 4;
            }
            y += 12;
        }
        List("TRY", s.Try, 5);
        List("WATCH FOR", s.Watch, 4);
        // Launch: a button in the pane (A, Enter or a click).
        var b = new Rect2(PtPaneX, 664, 300, 44);
        if (why == null)
        {
            Ui.Box(c, b, Ui.Card, Ui.Txt, 2, 6);
            float x = b.Position.X + 16;
            x += Ui.Button(c, new Vector2(x, b.Position.Y + 8), "A", Kb, 28) + 10;
            Ui.TextMid(c, new Vector2(x, b.Position.Y), 44, "Launch → select", 24, Ui.Txt, Ui.Bold);
            _hits.Add((b, _ptRow, 1));
        }
        else Ui.TextMid(c, new Vector2(PtPaneX, b.Position.Y), 44, "Not available: " + why, 24, Ui.Off, null, PtPaneW);
        HintBar(c, why == null ? [("A", "Launch"), ("↑↓", "Scenario"), ("B", "Back")] : [("↑↓", "Scenario"), ("B", "Back")]);
        _hits.Add((new Rect2(1000, 744, 242, 32), -2, 0));
    }
}
