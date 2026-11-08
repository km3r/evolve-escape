using System;
using System.Collections.Generic;
using System.Linq;
using Evolve.Core.Menus;
using Godot;

namespace Evolve.Client.Ui;

/// <summary>
/// PLAYTEST (ui-ux §18.10; temporary, remove before anything public): the guide plus premade scenarios from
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

    /// <summary>The guide, then the scenarios (at most <see cref="PlaytestDoc.MaxScenarios"/> fit the list).</summary>
    private int PlaytestEntries => 1 + Math.Min(Playtest.Scenarios.Length, PlaytestDoc.MaxScenarios);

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
    }

    private void TurnGuidePage(int dir)
    {
        if (_ptRow == 0) _ptPage = Math.Clamp(_ptPage + dir, 0, Math.Max(0, Guide.Pages.Length - 1));
    }

    private MenuAction LaunchScenario()
    {
        if (_ptRow == 0) { TurnGuidePage(+1); return MenuAction.None; } // A on the guide turns its page
        PlaytestScenarioDef s = Playtest.Scenarios[_ptRow - 1];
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
        PlaytestScenarioDef s = Playtest.Scenarios[row - 1];
        return 1 + Ui.Wrap(s.Summary, 24, PtPaneW, 2).Count + s.Try.Length + s.Watch.Length;
    }

    private void PaintPlaytest(UiCanvas c)
    {
        Ui.Text(c, new Vector2(38, 24), "PLAYTEST", 36, Ui.Txt, Ui.Bold);
        float tx = 38 + Ui.Width("PLAYTEST", 36, Ui.Bold) + 16, tw = Ui.Width("TEMPORARY · test builds", 22) + 20;
        Ui.Box(c, new Rect2(tx, 30, tw, 32), Colors.Transparent, Ui.Rule, 1, 4);
        Ui.TextMid(c, new Vector2(tx, 30), 32, "TEMPORARY · test builds", 22, Ui.Txt2, null, tw, HorizontalAlignment.Center);
        c.DrawLine(new Vector2(38, 88), new Vector2(1242, 88), Ui.Rule, 1);
        _ptRow = Math.Clamp(_ptRow, 0, PlaytestEntries - 1);
        // The list: the guide, then the scenarios (title + meta, 64 px rows).
        for (int i = 0; i < PlaytestEntries; i++)
        {
            var r = new Rect2(38, 104 + i * 68, PtListW, 64);
            bool on = i == _ptRow;
            string title = i == 0 ? Guide.Title : Playtest.Scenarios[i - 1].Title;
            string meta = i == 0 ? Meta(Guide.Players, Guide.Minutes) : Meta(Playtest.Scenarios[i - 1].Players, Playtest.Scenarios[i - 1].Minutes);
            bool off = i > 0 && Unavailable(Playtest.Scenarios[i - 1]) != null;
            if (on) Ui.Box(c, r, Ui.Card, Ui.Txt, 2, 6);
            Ui.Text(c, r.Position + new Vector2(16, 6), title, 24, off ? Ui.Off : on ? Ui.Txt : Ui.Txt2, Ui.Bold, PtListW - 28);
            Ui.Text(c, r.Position + new Vector2(16, 36), off ? "not available" : meta, 22, off ? Ui.Off : Ui.Txt2, null, PtListW - 28);
            _hits.Add((r, i, 0));
        }
        c.DrawLine(new Vector2(PtPaneX - 16, 104), new Vector2(PtPaneX - 16, 720), Ui.Rule, 1);
        if (_ptRow == 0) PaintGuide(c);
        else PaintScenario(c, Playtest.Scenarios[_ptRow - 1]);
    }

    private void PaintGuide(UiCanvas c)
    {
        PlaytestGuideDef g = Guide;
        Ui.Text(c, new Vector2(PtPaneX, 100), g.Title, 30, Ui.Txt, Ui.Bold, PtPaneW - 120);
        int pages = Math.Max(1, g.Pages.Length);
        _ptPage = Math.Clamp(_ptPage, 0, pages - 1);
        if (pages > 1)
        {
            string n = $"{_ptPage + 1} / {pages}";
            Ui.Text(c, new Vector2(1242 - Ui.Width(n, 24), 104), n, 24, Ui.Txt2);
            _hits.Add((new Rect2(1100, 96, 142, 44), -1, +1));
        }
        float y = 148;
        if (_ptPage == 0 && g.Summary.Length > 0)
            foreach (string line in Ui.Wrap(g.Summary, 24, PtPaneW, 2)) { Ui.Text(c, new Vector2(PtPaneX, y), line, 24, Ui.Txt2); y += 30; }
        if (_ptPage == 0 && g.Summary.Length > 0) y += 8;
        if (g.Pages.Length > 0)
            foreach (HelpBlockDef b in g.Pages[_ptPage].Blocks)
            {
                if (IconByName(b.Icon) is Icon ic && ic != Icon.None) Ui.Draw(c, ic, new Vector2(PtPaneX, y + 2), 30, Ui.Txt);
                Ui.Text(c, new Vector2(PtPaneX + 48, y), b.Heading, 26, Ui.Txt, Ui.Bold, PtPaneW - 48);
                List<string> lines = Ui.Wrap(b.Text, 24, PtPaneW - 48, 2);
                for (int i = 0; i < lines.Count; i++) Ui.Text(c, new Vector2(PtPaneX + 48, y + 34 + i * 28), lines[i], 24, Ui.Txt2);
                y += 34 + lines.Count * 28 + 12;
                if (y > 700) break;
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
        foreach (string line in Ui.Wrap(s.Summary, 24, PtPaneW, 2)) { Ui.Text(c, new Vector2(PtPaneX, y), line, 24, Ui.Txt); y += 30; }
        y += 12;
        void List(string heading, string[] lines, int max)
        {
            if (lines.Length == 0) return;
            Ui.Text(c, new Vector2(PtPaneX, y), heading, 22, Ui.Off, Ui.Bold);
            y += 32;
            foreach (string line in lines.Take(max))
            {
                c.DrawCircle(new Vector2(PtPaneX + 6, y + 15), 3.5f, Ui.Txt2);
                Ui.Text(c, new Vector2(PtPaneX + 22, y), line, 24, Ui.Txt2, null, PtPaneW - 22);
                y += 30;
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
