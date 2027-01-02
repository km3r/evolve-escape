using System;
using System.Collections.Generic;
using System.Linq;
using Evolve.Core.Menus;
using Evolve.Ui.Router;
using Godot;
using static Evolve.Client.Ui.Kit.Kit;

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

    private void TurnHelpPage(int dir)
    {
        using var text = Ui.TextFor(Players); // the pages as Paint lays them out
        _topicPage = Math.Clamp(_topicPage + dir, 0, ShownTopic(_topic).Pages.Count - 1);
    }

    /// <summary>The pane's room at the current text size: under the topic's title, above the hint bar.</summary>
    private static float HelpTop => BodyTop + Line(TNum) + S3;
    private static float HelpBottom => Bottom - HintH - S3;
    /// <summary>Under the title row's rule (see <see cref="Header"/>).</summary>
    private static float BodyTop => Top + MathF.Max(48, Line(TTitle)) + S4 + S3;
    private static float HelpHeadH => Line(TMin) + S2;
    private static float BlockX => PaneX + IconWave + S3;
    private static float BlockW => PaneW - IconWave - S3;

    /// <summary>A controls row's height: 44 px, more at bigger text while the page's rows and footer fit.</summary>
    private static float ControlRow(HelpPageView p, float top)
    {
        float foot = p.Footer != null ? Ui.Layout(p.Footer, TBody, PaneW, 9999).Height + S3 : 0;
        return MathF.Min(MathF.Max(44, Line(TLabel) + 10), (HelpBottom - foot - top) / Math.Max(1, p.Controls.Length));
    }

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
            float top = HelpTop + (p.Heading != null ? HelpHeadH : 0);
            top += p.Controls.Length * ControlRow(p, top);
            float bottom = p.Footer == null ? HelpBottom : HelpBottom - Ui.Layout(p.Footer, TBody, PaneW, 9999).Height - S2;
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

    /// <summary>A block's height: heading, its wrapped text, a gap.</summary>
    private static float HelpBlockHeight(HelpBlockView b) => Line(TNum) + Ui.Layout(b.Text, TLabel, BlockW, 9999).Height + S4;

    // ---------------------------------------------------------------- the icon legend (ui-ux §21.6)

    private const float LegendColW = 430;
    private static float LegendTop => HelpTop;
    private static float LegendBottom => HelpBottom - S2;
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
        float wordW = Ui.Width(r.Word, TBody, Ui.Bold);
        if (r.Hint.Length == 0) return ([], false, Ui.Pitch(30));
        float beside = LegendColW - icon - wordW - 12;
        if (Ui.Width(r.Hint, TMin) <= beside) return ([r.Hint], false, Ui.Pitch(30));
        List<string> lines = Ui.Wrap(r.Hint, TMin, LegendColW - icon, 3);
        return (lines, true, Ui.Pitch(30) + lines.Count * Ui.Pitch(26));
    }

    /// <summary>The icon column: 24 px marks, wider for a strain chip or a family tag.</summary>
    private static float KeyRoom(string key) => MathF.Max(36, Ui.TagMarkWidth(key, 24) + 10);

    private static void LegendKey(CanvasItem c, string key, Vector2 pos, float s)
    {
        if (key.StartsWith("icon:", StringComparison.Ordinal)) Ui.Draw(c, Ui.IconByName(key[5..]), pos, s, Ui.Txt);
        else if (key == "pair:twin") Ui.TextMid(c, pos, s, "×2", TMin, Ui.Txt, Ui.Bold);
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
            Ui.TextMid(c, new Vector2(x, y), Ui.Pitch(28), sec.Title.ToUpperInvariant(), TMin, Ui.Txt2, Ui.Bold, LegendColW);
            y += Ui.Pitch(28);
            foreach (HelpLegendRow r in sec.Rows)
            {
                var (hint, below, h) = RowLayout(r);
                float rowH = Ui.Pitch(30), room = KeyRoom(r.Key);
                LegendKey(c, r.Key, new Vector2(x, y + (rowH - 24) / 2), 24);
                float wx = x + room;
                float ww = Ui.TextMid(c, new Vector2(wx, y), rowH, r.Word, TBody, Ui.Txt, Ui.Bold, LegendColW - room);
                if (hint.Count > 0 && !below) Ui.TextMid(c, new Vector2(wx + ww + 12, y), rowH, hint[0], TMin, Ui.Txt2, null, LegendColW - room - ww - 12);
                if (below)
                    for (int i = 0; i < hint.Count; i++) Ui.Text(c, new Vector2(wx, y + rowH + i * Ui.Pitch(26) - 4), hint[i], TMin, Ui.Txt2, null, LegendColW - room);
                y += h;
            }
            y += 6;
        }
    }

    /// <summary>How many lines a page draws (the self-test's "it builds" check; drawing itself needs a frame).</summary>
    private static int HelpPageLines(HelpPageView p) => (p.Legend?.Sum(s => s.Rows.Length) ?? 0) +
        p.Controls.Length + p.Blocks.Sum(b => 1 + Ui.Wrap(b.Text, TLabel, BlockW, 2).Count) + (p.Footer != null ? 1 : 0);

    private static string IconByName(string? name) => Ui.IconByName(name);

    private void PaintHelp(UiCanvas c)
    {
        _topic = Math.Clamp(_topic, 0, Topics.Count - 1);
        HelpTopicView topic = ShownTopic(_topic);
        _topicPage = Math.Clamp(_topicPage, 0, topic.Pages.Count - 1);
        Header(c, "HELP");
        PaintTopics(c);
        // The pane: title, page count, then controls or blocks.
        float ty = BodyTop, th = Line(TNum), nw = 0;
        if (topic.Pages.Count > 1)
        {
            string n = $"{_topicPage + 1} / {topic.Pages.Count}";
            nw = Ui.Width(n, TNum, Ui.Bold);
            Ui.Text(c, new Vector2(X1 - nw, ty), n, TNum, Ui.Txt2, Ui.Bold);
            float ax = X1 - nw - 50, ay = ty + th / 2;
            Arrow(c, new Vector2(ax, ay), -1, _topicPage > 0 ? Ui.Txt : Ui.Off);
            Arrow(c, new Vector2(ax + 28, ay), +1, _topicPage < topic.Pages.Count - 1 ? Ui.Txt : Ui.Off);
            _hits.Add((new Rect2(ax - 16, ty - 4, 30, th + 8), -1, -1));
            _hits.Add((new Rect2(ax + 14, ty - 4, X1 - ax - 14, th + 8), -1, +1));
            nw += 80;
        }
        Ui.Text(c, new Vector2(PaneX, ty), topic.Title, TNum, Ui.Txt, Ui.Bold, PaneW - nw);
        HelpPageView page = topic.Pages[_topicPage];
        float y = HelpTop;
        if (page.Legend is { Length: > 0 } legendPage) PaintLegend(c, legendPage);
        if (page.Heading != null)
        {
            Caps(c, new Vector2(PaneX, y), page.Heading, PaneW);
            y += HelpHeadH;
        }
        float ch = ControlRow(page, y);
        foreach (HelpControlDef row in page.Controls)
        {
            float gx = PaneX;
            string k = row.Key;
            if (k.StartsWith("hold ", StringComparison.Ordinal))
            {
                gx += Ui.TextMid(c, new Vector2(gx, y), ch, "hold", TMin, Ui.Txt2) + 6;
                k = k[5..];
            }
            foreach (string part in k.Split(' ', StringSplitOptions.RemoveEmptyEntries)) gx += Ui.Button(c, new Vector2(gx, y + (ch - 36) / 2), part, topic.Keyboard, 36) + 6;
            bool reserved = row.Text.StartsWith("reserved", StringComparison.OrdinalIgnoreCase) || row.Text == "—";
            Ui.TextMid(c, new Vector2(PaneX + 190, y), ch, row.Text, TLabel, reserved ? Ui.Off : Ui.Txt, null, PaneW - 190);
            y += ch;
        }
        foreach (HelpBlockView b in page.Blocks)
        {
            // Icon: a drawn icon, an element pair, or a text glyph from content (wave types, rewards).
            if (b.Elements.Length == 1) Ui.Element(c, b.Elements[0], new Vector2(PaneX, y), IconWave);
            else if (b.Elements.Length >= 2)
            {
                Ui.Element(c, b.Elements[0], new Vector2(PaneX - 2, y), 24);
                Ui.Element(c, b.Elements[1], new Vector2(PaneX + 14, y + 14), 24);
            }
            else if (IconByName(b.Icon) is string ic && ic != G.None) Ui.Draw(c, ic, new Vector2(PaneX, y), IconWave, Ui.Txt);
            else if (!string.IsNullOrEmpty(b.Glyph)) Ui.TextMid(c, new Vector2(PaneX, y), IconWave, b.Glyph, TNum, Ui.Txt, Ui.Bold, BlockX - PaneX - 2, HorizontalAlignment.Center);
            Ui.Text(c, new Vector2(BlockX, y), b.Heading, TNum, Ui.Txt, Ui.Bold, BlockW);
            TextBlock(c, new Rect2(BlockX, y + Line(TNum), BlockW, HelpBottom - y - Line(TNum)), b.Text, TLabel, Ui.Txt2);
            y += HelpBlockHeight(b); // taller blocks push the rest to the next page
        }
        if (page.Footer != null)
        {
            Ui.Block foot = Ui.Layout(page.Footer, TBody, PaneW, 9999);
            float fy = page.Controls.Length > 0 && page.Blocks.Length == 0 ? y + S3 : HelpBottom - foot.Height; // right under the controls, else at the foot
            Ui.Draw(c, new Vector2(PaneX, fy), foot, Ui.Txt2, PaneW);
        }
        HintBar(c, topic.Pages.Count > 1 ? [("↑↓", "Topic"), ("◀▶", "Page"), ("B", "Back")] : [("↑↓", "Topic"), ("B", "Back")]);
        _hits.Add((new Rect2(1000, Bottom - HintH, X1 - 1000, HintH), -2, 0));
    }

    /// <summary>
    /// The topic list: group labels and rows. When the text is too big for all of it, the list pages by whole groups to the
    /// one the focused topic is in (dots under it; the mouse steps with the arrows).
    /// </summary>
    private void PaintTopics(UiCanvas c)
    {
        const float gap = 2;
        float rh = Line(TLabel) + 2, headH = Line(TMin) + S2, room = HelpBottom - BodyTop;
        // The groups: first topic, count.
        var groups = new List<(int From, int Count)>();
        for (int i = 0; i < Topics.Count; i++)
            if (i == 0 || Topics[i].Group != Topics[i - 1].Group) groups.Add((i, 1));
            else groups[^1] = (groups[^1].From, groups[^1].Count + 1);
        float Tall((int From, int Count) g) => headH + g.Count * (rh + gap);
        var pages = new List<(int From, int To)> { (0, Topics.Count) };
        if (groups.Sum(Tall) > room)
        {
            pages.Clear();
            float used = 0;
            foreach (var g in groups)
            {
                if (pages.Count > 0 && used + Tall(g) <= room - S5) { pages[^1] = (pages[^1].From, g.From + g.Count); used += Tall(g); }
                else { pages.Add((g.From, g.From + g.Count)); used = Tall(g); }
            }
        }
        int at = Math.Max(0, pages.FindIndex(p => _topic >= p.From && _topic < p.To));
        float y = BodyTop;
        for (int i = pages[at].From; i < pages[at].To; i++)
        {
            if (i == pages[at].From || Topics[i].Group != Topics[i - 1].Group)
            {
                Caps(c, new Vector2(ListX, y + S1), Topics[i].Group, ListW);
                y += headH;
            }
            var r = new Rect2(ListX, y, ListW, rh);
            TankRow(c, r, Topics[i].Title, focus: i == _topic);
            _hits.Add((r, i, 0));
            y += rh + gap;
        }
        if (pages.Count == 1) return;
        float my = HelpBottom - 8, dx = ListX + 28;
        Arrow(c, new Vector2(ListX + 10, my), -1, at > 0 ? Ui.Txt : Ui.Off);
        dx += PageDots(c, new Vector2(dx, my - 6), at, pages.Count);
        Arrow(c, new Vector2(dx + 14, my), +1, at + 1 < pages.Count ? Ui.Txt : Ui.Off);
        if (at > 0) _hits.Add((new Rect2(ListX - 6, my - 14, 32, 28), pages[at - 1].From, 0));
        if (at + 1 < pages.Count) _hits.Add((new Rect2(dx, my - 14, 32, 28), pages[at + 1].From, 0));
    }
}
