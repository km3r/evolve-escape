using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Evolve.Client.Ui.Kit;
using Evolve.Core.Content;
using Evolve.Core.Simulation;
using Godot;
using static Evolve.Client.Ui.Kit.Kit;

namespace Evolve.Client.Ui;

/// <summary>
/// Help that never takes focus. Tips: one line about the focused thing, for a player who turned Tips on (character select,
/// pause; off to start with, S-b), where the section leaves a line free. The text is data (help.json "tips"). Explain:
/// hold View for numbered labels over your own panel only; release to go back. A first break points to it once.
/// </summary>
public sealed partial class BreakScreen
{
    /// <summary>Per player: whether their tips show (Main reads the device's saved choice).</summary>
    public Func<int, bool> TipsOn { get; set; } = _ => false;

    /// <summary>Tip text by key (help.json "tips"; keys in HelpDoc.TipKeys).</summary>
    public IReadOnlyDictionary<string, string> Tips { get; set; } = new Dictionary<string, string>();

    private const float ExplainHold = 0.35f;

    /// <summary>The tip key for what's focused (null: no tip).</summary>
    private static string? TipKey(World w, int p, Item? cur)
    {
        if (cur is not Item it) return null;
        ContentSet c = w.Content;
        switch (it.Kind)
        {
            case Kind.PickCard when w.CurrentOffer(p) is PickOffer o && it.Index < o.Cards.Count:
                if (o.Kind == PickKind.Item) return "item";
                if (o.Kind != PickKind.Mutation) return "stat";
                MutationDef m = c.Mutation(o.Cards[it.Index].Id);
                return m.Fill != null ? "element" : m.Kind == MutationKind.Implant ? "implant" : "serum";
            case Kind.ShopCard when w.ShopOffers(p)[it.Index] is ShopOffer so:
                if (so.Kind == ShopOfferKind.Item) return "item";
                return c.Weapon(so.Id).Tags.Contains(EngineTags.ModeAimed) ? "aimed" : "auto";
            case Kind.Tile when it.Index < w.WeaponCount(p):
                WeaponSlot ws = w.WeaponAt(p, it.Index);
                return w.WeaponElement(p, ws.Weapon) != null ? "element" : w.EffectiveTags(p, ws.Weapon).Contains(EngineTags.ModeAimed) ? "aimed" : "auto";
            case Kind.Craft:
                List<CraftEntry> crafts = Crafts(w, p);
                return it.Index >= crafts.Count ? null : crafts[it.Index].Text.StartsWith('⛓') ? "fuse" : "combine";
            case Kind.PickReroll: case Kind.ShopReroll: return "reroll";
            case Kind.Ready: case Kind.Check: return "ready";
            default: return null;
        }
    }

    /// <summary>
    /// The help line along the section's bottom, when nothing else needs that line. The first break shows the Explain tip
    /// (Tips on or off) until any press; a quadrant has no line to spare, so its header carries that one.
    /// </summary>
    private void TipLine(CanvasItem c, World w, int p, Lay l, Item? cur)
    {
        bool first = !_p[p].Moved && !_p[p].ExplainUsed;
        if (first && l.Small)
        {
            string words = Ui.IsKeyboard(DeviceOf(p)) ? "hold C to explain" : "hold View to explain";
            float x = l.Frame.Position.X + S3 + IconMin + S2 + Ui.Width($"P{p + 1}", TLabel, Ui.Bold) + S4;
            float right = l.Ready.Position.X - S4 - (w.IsPrepBreak ? 0 : IconMin + S1 + S3 + Ui.Width(Money(w.Currency(p)), TLabel, Ui.Bold));
            if (Ui.Fits(words, TMin, right - x)) Ui.TextMid(c, new Vector2(x, l.Frame.Position.Y), l.Head, words, TMin, Ui.ChainBlue, null, right - x);
            return;
        }
        if (!first && !TipsOn(p)) return;
        string? key = first ? "explain" : TipKey(w, p, cur);
        if (key is null || !Tips.TryGetValue(key, out string? text) || text.Length == 0) return;
        // A weapon whose element a mutation gave: name the source, which is what the striped hex stands for (review U7).
        if (key == "element" && cur is { Kind: Kind.Tile } ti && ti.Index < w.WeaponCount(p) && w.FillSourceOf(p, w.WeaponAt(p, ti.Index).Weapon) != null)
            text = $"Striped hex: {ElementSource(w, p, w.WeaponAt(p, ti.Index).Weapon)}";
        float h = Line(TMin), room = l.Section.Size.X - IconMin - S2;
        if (Free(w, p, l) < h || !Ui.Fits(text, TMin, room)) return;
        var at = new Vector2(l.Section.Position.X, l.Section.End.Y - h);
        Mark(c, at + new Vector2(0, (h - IconMin) / 2), "?");
        Ui.TextMid(c, at + new Vector2(IconMin + S2, 0), h, text, TMin, Ui.ChainBlue, null, room);
    }

    /// <summary>The height left at the bottom of this section, under what it draws.</summary>
    private float Free(World w, int p, Lay l)
    {
        int section = _p[p].Section;
        if (section == 2)
        {
            BuildTab bt = BuildLayout(w, p, l);
            return l.Section.End.Y - (l.Small && OwnedRect(w, p, l, bt) is Rect2 own ? own.End.Y : bt.End); // 1–2P: the list stays above the help line
        }
        if (section is 0 or 1) return l.Small ? 0 : l.Section.End.Y - l.FocusY - Line(TBody) * 3 - S2;
        List<Item> items = Items(w, p, section, l);
        return l.Section.End.Y - items.Where(i => i.Kind != Kind.Ready).Select(i => i.Rect.End.Y).DefaultIfEmpty(l.Section.Position.Y + 90).Max();
    }

    /// <summary>
    /// Explain: the panel dims and each region gets a numbered badge, with a legend of what each number is. Only the
    /// player holding View sees it; the other panels are untouched.
    /// </summary>
    private static void Explain(CanvasItem c, World w, int p, Lay l, Panel s)
    {
        c.DrawRect(l.Frame, Ui.Dim with { A = 0.62f });
        string[] body = s.Section switch
        {
            0 => ["Cards: one pick per level. Stat picks and mutations take turns", "Cards: one pick per level"],
            1 => ["Cards: buy with your coins. The line under them says what changes", "Cards: buy with your coins"],
            2 => ["Your weapons, then what they can combine, fuse or feed into", "Your weapons and their crafts"],
            ReadySection => ["What's left to do. The wave starts when everyone is ready", "What's left to do"],
            _ => ["Trade coins or weapons with a teammate", "Trade with a teammate"],
        };
        var rows = new List<(Vector2 At, string[] Text)>();
        if (!w.IsPrepBreak) rows.Add((l.Tabs.Position, ["Sections: LB and RB. The number is how many things wait there", "Sections: LB and RB to switch"]));
        rows.Add((l.Section.Position, body));
        if (l.Kind == StripKind.Weapons) rows.Add((l.Strip.Position, ["Your weapons. Hex = element, striped = a mutation gave it", "Your weapons. Hex = element"]));
        if (l.Kind == StripKind.Body) rows.Add((l.Strip.Position, ["Your body slots, then your strains: the bars count toward a set bonus", "Body slots, then strains"]));
        rows.Add((l.Hints.Position, ["Buttons for what you're on", "Buttons"]));
        rows.Add((new Vector2(l.Ready.Position.X - IconMin - 2, l.Ready.Position.Y), w.IsPrepBreak ? ["READY when you're done: ↑ from the top row"] : ["Coins, and READY: RB past the last tab, or ↑ from the top row", "Coins and READY"]));
        float lh = Line(TMin) + S1, wd = MathF.Min(l.Section.Size.X - IconMin - S1, 860), tw = wd - 2 * S3 - IconMin - S2;
        float bh = (rows.Count + 1) * lh + 2 * S2, room = l.Hints.Position.Y - S1 - (l.Kind == StripKind.None ? 0 : l.Strip.Size.Y + S2) - l.Section.Position.Y;
        bool title = bh <= room;
        if (!title) bh -= lh;
        var box = new Rect2(l.Section.Position.X + IconMin + S1, l.Section.Position.Y + (l.Large ? 40 : 0), wd, bh);
        Ui.Box(c, box, Ui.Surface0, Ui.ChainBlue, FrameW, RLg);
        float y = box.Position.Y + S2;
        if (title) { Ui.Text(c, new Vector2(box.Position.X + S3, y), Ui.First(wd - 2 * S3, TMin, Ui.Bold, "EXPLAIN · let go of View to go back", "EXPLAIN"), TMin, Ui.Txt2, Ui.Bold, wd - 2 * S3); y += lh; }
        for (int i = 0; i < rows.Count; i++, y += lh)
        {
            string n = (i + 1).ToString(CultureInfo.InvariantCulture);
            Mark(c, rows[i].At, n);
            Mark(c, new Vector2(box.Position.X + S3, y + (lh - IconMin) / 2), n);
            Ui.TextMid(c, new Vector2(box.Position.X + S3 + IconMin + S2, y), lh, Ui.First(tw, TMin, null, rows[i].Text), TMin, Ui.Txt, null, tw);
        }
    }

    /// <summary>A round badge with one character in it.</summary>
    private static void Mark(CanvasItem c, Vector2 at, string s)
    {
        float r = MathF.Max(IconMin, Line(TMin) * 0.95f) / 2;
        Vector2 mid = at + new Vector2(IconMin, IconMin) / 2;
        c.DrawCircle(mid, r, Ui.ChainBlue);
        Ui.TextMid(c, mid - new Vector2(r, r), r * 2, s, TMin, Ui.Ink, Ui.Bold, r * 2, HorizontalAlignment.Center);
    }
}
