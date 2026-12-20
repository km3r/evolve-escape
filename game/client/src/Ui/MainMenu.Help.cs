using System;
using System.Collections.Generic;
using System.Linq;
using Evolve.Core.Menus;
using Evolve.Ui.Router;
using Godot;

namespace Evolve.Client.Ui;

/// <summary>Help (ui-ux §18.4): a topic list on the left, the topic's pages on the right; no scrolling (Q-084).</summary>
public sealed partial class MainMenu
{
    private const float ListX = 38, ListW = 280, PaneX = 350, PaneW = 892;
    private int _topic, _topicPage;

    /// <summary>The help topics (help.json + pages generated from content; see <see cref="HelpBook"/>).</summary>
    public List<HelpTopicView> Topics { get; set; } =
        [new HelpTopicView("HELP", "missing", "Help", false, [new HelpPageView(null, [], [new HelpBlockView(null, null, [], "No help file", "content/base/presentation/help.json is missing.")], null)])];

    private void OpenHelp()
    {
        Go(ScreenIds.Help);
        // Opens on the controls of the device used last: the first keyboard topic for the keyboard, else the first topic.
        int kb = Topics.FindIndex(t => t.Keyboard);
        _topic = _last is { Kind: Evolve.Core.Input.DeviceKind.KeyboardMouse } && kb >= 0 ? kb : 0;
        _topicPage = 0;
    }

    private void MoveTopic(int dir)
    {
        int to = Math.Clamp(_topic + dir, 0, Topics.Count - 1);
        if (to == _topic) return;
        _topic = to;
        _topicPage = 0;
    }

    private void TurnHelpPage(int dir) => _topicPage = Math.Clamp(_topicPage + dir, 0, ShownTopic(_topic).Pages.Count - 1);

    private const float HelpTop = 152, HelpBottom = 732;
    private readonly Dictionary<(int Topic, float Scale), HelpTopicView> _shownTopics = [];

    /// <summary>
    /// A topic as drawn at the current text size: blocks keep their full text (wrapping as needed), and a page whose
    /// blocks don't fit the pane continues on a new page (§20.7.4 rule 2: more pages, never "…"; playtest 2026-11-16 F5).
    /// </summary>
    private HelpTopicView ShownTopic(int t)
    {
        if (_shownTopics.TryGetValue((t, Ui.TextScale), out HelpTopicView? v)) return v;
        var pages = new List<HelpPageView>();
        foreach (HelpPageView p in Topics[t].Pages)
        {
            if (p.Legend is { Length: > 0 } legend) { pages.AddRange(LegendPages(p, legend)); continue; }
            float top = p.Heading != null ? 192 + p.Controls.Length * 44 : HelpTop + p.Controls.Length * 44;
            float bottom = p.Footer == null ? HelpBottom : p.Controls.Length > 0 ? 604 : 718 - Ui.Layout(p.Footer, 24, PaneW, 99).Height;
            var chunk = new List<HelpBlockView>();
            float y = top;
            bool first = true;
            foreach (HelpBlockView b in p.Blocks)
            {
                float h = HelpBlockHeight(b);
                if (y + h > bottom && (chunk.Count > 0 || !first))
                {
                    pages.Add(first ? p with { Blocks = [.. chunk] } : new HelpPageView(null, [], [.. chunk], null));
                    first = false;
                    chunk.Clear();
                    y = HelpTop;
                    bottom = HelpBottom;
                }
                chunk.Add(b);
                y += h;
            }
            pages.Add(first ? p : new HelpPageView(null, [], [.. chunk], null));
        }
        return _shownTopics[(t, Ui.TextScale)] = Topics[t] with { Pages = pages };
    }

    /// <summary>A block's height: heading, its wrapped text, a gap (112 px for two lines at 100%, as §18.4).</summary>
    private static float HelpBlockHeight(HelpBlockView b) => Ui.Pitch(38) + Ui.Layout(b.Text, 26, PaneW - 58, 9999).Height + 12;

    // ---------------------------------------------------------------- the icon legend (ui-ux §21.6)

    private const float LegendTop = 152, LegendBottom = 720, LegendColW = 430;
    private static readonly float[] LegendColX = [PaneX, 796];

    /// <summary>Marks the column break inside a laid-out legend page (client-only sentinel).</summary>
    private static readonly HelpLegendSection ColumnBreak = new("", []);

    /// <summary>
    /// A legend page at the current text size: as many two-column pages as it needs, whole sections moving to the next
    /// column or page (never split, never scrolled: Q-084).
    /// </summary>
    private static IEnumerable<HelpPageView> LegendPages(HelpPageView p, HelpLegendSection[] legend)
    {
        var cols = new List<List<HelpLegendSection>> { new() };
        float used = 0;
        foreach (HelpLegendSection sec in legend)
        {
            float h = SectionHeight(sec);
            if (used + h > LegendBottom - LegendTop && cols[^1].Count > 0) { cols.Add([]); used = 0; }
            cols[^1].Add(sec);
            used += h;
        }
        for (int i = 0; i < cols.Count; i += 2)
            yield return p with { Legend = [.. cols[i], .. i + 1 < cols.Count ? [ColumnBreak, .. cols[i + 1]] : Array.Empty<HelpLegendSection>()] };
    }

    private static float SectionHeight(HelpLegendSection s) => Ui.Pitch(28) + s.Rows.Sum(r => RowLayout(r).Height) + 6;

    /// <summary>A legend row: the hint sits after the word when it fits, else wraps under it (never cut with "…").</summary>
    private static (List<string> HintLines, bool Below, float Height) RowLayout(HelpLegendRow r)
    {
        float icon = KeyRoom(r.Key);
        float wordW = Ui.Width(r.Word, 24, Ui.Bold);
        if (r.Hint.Length == 0) return ([], false, Ui.Pitch(30));
        float beside = LegendColW - icon - wordW - 12;
        if (Ui.Width(r.Hint, 22) <= beside) return ([r.Hint], false, Ui.Pitch(30));
        List<string> lines = Ui.Wrap(r.Hint, 22, LegendColW - icon, 3);
        return (lines, true, Ui.Pitch(30) + lines.Count * Ui.Pitch(26));
    }

    /// <summary>The icon column: 24 px marks, wider for a strain chip or a family tag.</summary>
    private static float KeyRoom(string key) => MathF.Max(36, Ui.TagMarkWidth(key, 24) + 10);

    private static void LegendKey(CanvasItem c, string key, Vector2 pos, float s)
    {
        if (key.StartsWith("icon:", StringComparison.Ordinal)) Ui.Draw(c, Ui.IconByName(key[5..]), pos, s, Ui.Txt);
        else if (key == "pair:twin") Ui.TextMid(c, pos, s, "×2", 22, Ui.Txt, Ui.Bold);
        else if (key == "pair:fits") Ui.Draw(c, G.Link, pos, s, Ui.Txt);
        else Ui.TagMark(c, key, pos, s);
    }

    private static void PaintLegend(CanvasItem c, HelpLegendSection[] sections)
    {
        int col = 0;
        float y = LegendTop;
        foreach (HelpLegendSection sec in sections)
        {
            if (ReferenceEquals(sec, ColumnBreak)) { col = 1; y = LegendTop; continue; }
            float x = LegendColX[col];
            Ui.TextMid(c, new Vector2(x, y), Ui.Pitch(28), sec.Title.ToUpperInvariant(), 22, Ui.Off, Ui.Bold, LegendColW);
            y += Ui.Pitch(28);
            foreach (HelpLegendRow r in sec.Rows)
            {
                var (hint, below, h) = RowLayout(r);
                float rowH = Ui.Pitch(30), room = KeyRoom(r.Key);
                LegendKey(c, r.Key, new Vector2(x, y + (rowH - 24) / 2), 24);
                float wx = x + room;
                float ww = Ui.TextMid(c, new Vector2(wx, y), rowH, r.Word, 24, Ui.Txt, Ui.Bold, LegendColW - room);
                if (hint.Count > 0 && !below) Ui.TextMid(c, new Vector2(wx + ww + 12, y), rowH, hint[0], 22, Ui.Txt2, null, LegendColW - room - ww - 12);
                if (below)
                    for (int i = 0; i < hint.Count; i++) Ui.Text(c, new Vector2(wx, y + rowH + i * Ui.Pitch(26) - 4), hint[i], 22, Ui.Txt2, null, LegendColW - room);
                y += h;
            }
            y += 6;
        }
    }

    /// <summary>How many lines a page draws (the self-test's "it builds" check; drawing itself needs a frame).</summary>
    private static int HelpPageLines(HelpPageView p) => (p.Legend?.Sum(s => s.Rows.Length) ?? 0) +
        p.Controls.Length + p.Blocks.Sum(b => 1 + Ui.Wrap(b.Text, 26, PaneW - 58, 2).Count) + (p.Footer != null ? 1 : 0);

    private static string IconByName(string? name) => Ui.IconByName(name);

    private void PaintHelp(UiCanvas c)
    {
        _topic = Math.Clamp(_topic, 0, Topics.Count - 1);
        HelpTopicView topic = ShownTopic(_topic);
        _topicPage = Math.Clamp(_topicPage, 0, topic.Pages.Count - 1);
        Header(c, "HELP");
        // Topic list, grouped.
        float y = 104;
        string group = "";
        for (int i = 0; i < Topics.Count; i++)
        {
            if (Topics[i].Group != group)
            {
                group = Topics[i].Group;
                Ui.TextMid(c, new Vector2(ListX + 4, y), 30, group, 22, Ui.Off, Ui.Bold);
                y += 30;
            }
            var r = new Rect2(ListX, y, ListW, 32);
            bool on = i == _topic;
            if (on) Ui.Box(c, r, Ui.Card, Ui.Txt, 2, 5);
            Ui.TextMid(c, new Vector2(ListX + 16, y), 32, Topics[i].Title, 24, on ? Ui.Txt : Ui.Txt2, on ? Ui.Bold : null, ListW - 24);
            _hits.Add((r, i, 0));
            y += 34;
        }
        c.DrawLine(new Vector2(PaneX - 16, 104), new Vector2(PaneX - 16, 720), Ui.Rule, 1);
        // The pane: title, page count, then controls or blocks.
        Ui.Text(c, new Vector2(PaneX, 100), topic.Title, 30, Ui.Txt, Ui.Bold, PaneW - 120);
        if (topic.Pages.Count > 1)
        {
            string n = $"{_topicPage + 1} / {topic.Pages.Count}";
            float nw = Ui.Width(n, 24);
            Ui.Text(c, new Vector2(1242 - nw, 104), n, 24, Ui.Txt2);
            Ui.TextMid(c, new Vector2(1242 - nw - 56, 100), 36, "◀", 22, _topicPage > 0 ? Ui.Txt2 : Ui.Rule);
            Ui.TextMid(c, new Vector2(1242 - nw - 30, 100), 36, "▶", 22, _topicPage < topic.Pages.Count - 1 ? Ui.Txt2 : Ui.Rule);
            _hits.Add((new Rect2(1242 - nw - 64, 96, 30, 44), -1, -1));
            _hits.Add((new Rect2(1242 - nw - 34, 96, 30 + nw, 44), -1, +1));
        }
        HelpPageView page = topic.Pages[_topicPage];
        y = 152;
        if (page.Legend is { Length: > 0 } legendPage) PaintLegend(c, legendPage);
        if (page.Heading != null)
        {
            Ui.Text(c, new Vector2(PaneX, y), page.Heading, 22, Ui.Off, Ui.Bold);
            y = 192; // §18.4: controls rows from 192 under a heading
        }
        foreach (HelpControlDef row in page.Controls)
        {
            float gx = PaneX;
            string k = row.Key;
            if (k.StartsWith("hold ", StringComparison.Ordinal))
            {
                gx += Ui.TextMid(c, new Vector2(gx, y), 36, "hold", 22, Ui.Txt2) + 6;
                k = k[5..];
            }
            foreach (string part in k.Split(' ', StringSplitOptions.RemoveEmptyEntries)) gx += Ui.Button(c, new Vector2(gx, y), part, topic.Keyboard, 36) + 6;
            bool reserved = row.Text.StartsWith("reserved", StringComparison.OrdinalIgnoreCase) || row.Text == "—";
            Ui.TextMid(c, new Vector2(PaneX + 190, y), 36, row.Text, 26, reserved ? Ui.Off : Ui.Txt, null, PaneW - 190);
            y += 44;
        }
        foreach (HelpBlockView b in page.Blocks)
        {
            // Icon: a drawn icon, an element pair, or a text glyph from content (wave types, rewards).
            if (b.Elements.Length == 1) Ui.Element(c, b.Elements[0], new Vector2(PaneX, y + 2), 34);
            else if (b.Elements.Length >= 2)
            {
                Ui.Element(c, b.Elements[0], new Vector2(PaneX - 2, y), 24);
                Ui.Element(c, b.Elements[1], new Vector2(PaneX + 14, y + 14), 24);
            }
            else if (IconByName(b.Icon) is string ic && ic != G.None) Ui.Draw(c, ic, new Vector2(PaneX, y + 2), 34, Ui.Txt);
            else if (!string.IsNullOrEmpty(b.Glyph)) Ui.TextMid(c, new Vector2(PaneX, y), 38, b.Glyph, 30, Ui.Txt, Ui.Bold, 38, HorizontalAlignment.Center);
            Ui.Text(c, new Vector2(PaneX + 58, y), b.Heading, 28, Ui.Txt, Ui.Bold, PaneW - 58);
            Ui.Para(c, new Vector2(PaneX + 58, y + Ui.Pitch(38)), b.Text, 26, Ui.Txt2, PaneW - 58, HelpBottom - y - Ui.Pitch(38));
            y += HelpBlockHeight(b); // §18.4: blocks at 152 + 112·i at 100%; taller blocks push the rest to the next page
        }
        if (page.Footer != null)
        {
            Ui.Block foot = Ui.Layout(page.Footer, 24, PaneW, 99);
            float fy = page.Controls.Length > 0 ? 604 : 718 - foot.Height; // §18.4: under the controls at 604
            Ui.Draw(c, new Vector2(PaneX, fy), foot, Ui.Txt2, PaneW);
        }
        HintBar(c, topic.Pages.Count > 1 ? [("↑↓", "Topic"), ("◀▶", "Page"), ("B", "Back")] : [("↑↓", "Topic"), ("B", "Back")]);
        _hits.Add((new Rect2(1000, 744, 242, 32), -2, 0));
    }
}
