using System;
using System.Collections.Generic;
using System.Linq;
using Evolve.Core.Menus;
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
        _page = Page.Help;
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

    private void TurnHelpPage(int dir) => _topicPage = Math.Clamp(_topicPage + dir, 0, Topics[_topic].Pages.Count - 1);

    /// <summary>How many lines a page draws (the self-test's "it builds" check; drawing itself needs a frame).</summary>
    private static int HelpPageLines(HelpPageView p) =>
        p.Controls.Length + p.Blocks.Sum(b => 1 + Ui.Wrap(b.Text, 26, PaneW - 58, 2).Count) + (p.Footer != null ? 1 : 0);

    private static Icon IconByName(string? name) => name switch
    {
        "aimed" => Icon.Aimed, "auto" => Icon.Auto, "hybrid" => Icon.Hybrid, "coin" => Icon.Coin, "stat" => Icon.Stat,
        "check" => Icon.Check, "star" => Icon.Star, "implant" => Icon.Implant, "serum" => Icon.Serum, "circle" => Icon.Circle,
        "triangle" => Icon.Triangle, "square" => Icon.Square, "diamond" => Icon.Diamond, "item" => Icon.Item, "chain" => Icon.Chain,
        "lock" => Icon.Lock, "reroll" => Icon.Reroll, "evolved" => Icon.Evolved, "cryo" => Icon.Cryo, "shock" => Icon.Shock,
        "thermal" => Icon.Thermal, "toxic" => Icon.Toxic, "ban" => Icon.Ban,
        _ => Icon.None,
    };

    private void PaintHelp(UiCanvas c)
    {
        _topic = Math.Clamp(_topic, 0, Topics.Count - 1);
        HelpTopicView topic = Topics[_topic];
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
            else if (IconByName(b.Icon) is Icon ic && ic != Icon.None) Ui.Draw(c, ic, new Vector2(PaneX, y + 2), 34, Ui.Txt);
            else if (!string.IsNullOrEmpty(b.Glyph)) Ui.TextMid(c, new Vector2(PaneX, y), 38, b.Glyph, 30, Ui.Txt, Ui.Bold, 38, HorizontalAlignment.Center);
            Ui.Text(c, new Vector2(PaneX + 58, y), b.Heading, 28, Ui.Txt, Ui.Bold, PaneW - 58);
            List<string> lines = Ui.Wrap(b.Text, 26, PaneW - 58, 2);
            for (int i = 0; i < lines.Count; i++) Ui.Text(c, new Vector2(PaneX + 58, y + 38 + i * 30), lines[i], 26, Ui.Txt2);
            y += 112; // §18.4: blocks at 152 + 112·i
        }
        if (page.Footer != null)
        {
            List<string> foot = Ui.Wrap(page.Footer, 24, PaneW, 2);
            float fy = page.Controls.Length > 0 ? 604 : 718 - foot.Count * 30; // §18.4: under the controls at 604
            for (int i = 0; i < foot.Count; i++) Ui.Text(c, new Vector2(PaneX, fy + i * 30), foot[i], 24, Ui.Txt2);
        }
        HintBar(c, topic.Pages.Count > 1 ? [("↑↓", "Topic"), ("◀▶", "Page"), ("B", "Back")] : [("↑↓", "Topic"), ("B", "Back")]);
        _hits.Add((new Rect2(1000, 744, 242, 32), -2, 0));
    }
}
