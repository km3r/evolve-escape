using System;
using System.Collections.Generic;
using System.Linq;
using Evolve.Core.Content;
using Evolve.Core.Simulation;
using Godot;

namespace Evolve.Client.Ui;

/// <summary>
/// Help that never takes focus (build legibility round 3). Tips: one line about the focused thing, in the panel of a
/// player who has Tips on (character select, View; a new pad starts on). The text is data (help.json "tips"). Explain:
/// hold View for numbered labels over your own panel only; release to go back. No "new player" guess anywhere.
/// </summary>
public sealed partial class BreakScreen
{
    /// <summary>Per player: whether their tips show (Main reads the device's saved choice).</summary>
    public Func<int, bool> TipsOn { get; set; } = _ => false;

    /// <summary>Tip text by key (help.json "tips"; keys in HelpDoc.TipKeys).</summary>
    public IReadOnlyDictionary<string, string> Tips { get; set; } = new Dictionary<string, string>();

    private const float TipH = 20, ExplainHold = 0.35f;

    /// <summary>The tip key for what's focused (null: no tip).</summary>
    private string? TipKey(World w, int p, Item? cur)
    {
        if (cur is not Item it) return null;
        ContentSet c = w.Content;
        switch (it.Kind)
        {
            case Kind.PickCard when w.CurrentOffer(p) is PickOffer o && it.Index < o.Cards.Count:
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
                if (it.Index >= crafts.Count) return null;
                return crafts[it.Index].Kind switch { CraftKind.Fuse => "fuse", CraftKind.Combine or CraftKind.Feed => "combine", _ => "hint" };
            case Kind.PickReroll: case Kind.ShopReroll: return "reroll";
            case Kind.Breakdown: return "breakdown";
            case Kind.Ready: return "ready";
            default: return null;
        }
    }

    /// <summary>The tip line above the hints (3–4P: above the build strip). Steps down in size; never trimmed.</summary>
    private void TipLine(Xf t, World w, int p, Lay l, Item? cur)
    {
        // Each break opens on the Explain tip until the player presses anything, for as long as they've never held View.
        string? key = !_p[p].Moved && !_p[p].ExplainUsed ? "explain" : TipKey(w, p, cur);
        if (key is null || !Tips.TryGetValue(key, out string? text) || text.Length == 0) return;
        // A weapon whose element a mutation gave: name the source, which is what the striped hex stands for (review U7).
        if (key == "element" && cur is { Kind: Kind.Tile } ti && ti.Index < w.WeaponCount(p) && w.FillSourceOf(p, w.WeaponAt(p, ti.Index).Weapon) != null)
        {
            string src = ElementSource(w, p, w.WeaponAt(p, ti.Index).Weapon);
            float room = (l.N == 1 ? l.BodyW : l.Panel.Size.X - 2 * l.Pad) - 30;
            text = Ui.FitsAt($"Striped hex: {src}. A mutation gave this weapon its element.", 15, room) ? $"Striped hex: {src}. A mutation gave this weapon its element." : $"Striped hex: {src}";
        }
        float width = (l.N == 1 ? l.BodyW : l.Panel.Size.X - 2 * l.Pad) - 30;
        // 3–4P: above the build strip. 2P: above the strip's tiles when the tab shows them (the strip runs to the hints).
        float y = l.N >= 3 ? l.HintY - 5 - StripH(l, _p[p].Section) - TipH
            : l.BuildStrip && _p[p].Section != 2 ? l.TileY - TipH - 6 : l.HintY - TipH - 6;
        int size = new[] { 18, 16, 15 }.FirstOrDefault(sz => Ui.FitsAt(text, sz, width));
        if (size == 0) return;
        CanvasItem c = t.C;
        Vector2 at = t.P(l.Pad, y);
        c.DrawCircle(at + new Vector2(10, TipH / 2), 8.5f, Ui.ChainBlue);
        Ui.TextMid(c, at + new Vector2(0, 0), TipH, "?", 16, Ui.Ink, Ui.Bold, 20, HorizontalAlignment.Center);
        Ui.TextMid(c, at + new Vector2(28, 0), TipH, text, size, Ui.ChainBlue);
    }

    /// <summary>
    /// Explain: the panel dims and each region gets a numbered badge, with a legend of what each number is. Only the
    /// player holding View sees it; the other panels are untouched.
    /// </summary>
    private void Explain(Xf t, World w, int p, Lay l, Panel s)
    {
        CanvasItem c = t.C;
        bool small = l.N >= 3;
        Rect2 panel = new(t.O, l.Panel.Size);
        c.DrawRect(panel, new Color(0.03f, 0.04f, 0.06f, 0.62f));
        (string, string) body = s.Section switch
        {
            0 => ("Cards: one pick per level. Stat picks and mutations take turns", "Cards: one pick per level"),
            1 => ("Cards: buy with your coins (top right). Reroll for new cards", "Cards: buy with your coins"),
            2 => ("Your weapons. ⛓ marks crafts: combine, fuse, or a hint", "Weapons and crafts"),
            3 => ("Ready when you're done. The wave starts when everyone is", "Ready when you're done"),
            _ => ("Trade coins or weapons with a teammate", "Trade with a teammate"),
        };
        var rows = new List<(Vector2 Badge, string Text, string Short)>
        {
            (t.P(l.Pad + 6, small ? 70 : 82), "Sections: LB / RB to switch", "Sections: LB / RB"),
            (t.P(l.Pad + 6, l.BodyY + 6), body.Item1, body.Item2),
            (t.P(l.Pad + 6, l.HintY + 4), "Buttons for what you're on", "Buttons"),
        };
        if (l.BuildColumn) rows.Add((t.P(830, 96), "Your build. Hex = element, striped = a mutation gave it. White ring = strain", "Your build: hex = element, ring = strain"));
        else if (StripH(l, s.Section) > 0)
            rows.Add(s.Section == 2
                ? (t.P(l.Pad + 2, l.HintY - 36), "Your body: an implant per slot. A on it opens the Breakdown", "Body and implants")
                : (t.P(l.Pad + 2, l.HintY - 36), "Your build: weapons (hex = element), strains (white rings)", "Weapons and strains"));
        // The legend's left edge (review 2026-12-13 U4): never over what it labels. 1P: the empty space under the cards,
        // left of the rail. 2–4P: right of the first card (or tile), whose badge stays visible.
        float boxX = l.N == 1 ? l.Pad : l.Pad + (s.Section == 2 ? l.TileW + 8 : l.Card.X + l.CardGap);
        if (ShopMarkBadge(w, p, l, s) is Vector2 mb && (l.N == 1 || mb.X + 22 < boxX))
            rows.Add((t.P(mb.X, mb.Y), "Card marks: hex = element, two-colour diamond = reaction, ring = strain", "Marks: hex element, diamond reaction, ring strain"));
        rows.Add((t.P(small ? l.Panel.Size.X - l.Pad - 30 : 1150, 10), "Coins; READY shows who's done", "Coins and READY"));
        int fs = small ? 16 : l.N == 2 ? 18 : 20;
        float lh = Ui.Pitch(fs + 6), bh = rows.Count * lh + 44;
        Rect2 box = l.N == 1
            ? new Rect2(t.P(l.Pad, l.HintY - 12 - bh), new Vector2(l.BodyW, bh))
            : new Rect2(t.P(boxX, l.BodyY), new Vector2(l.Panel.Size.X - l.Pad - boxX, bh));
        float lw = box.Size.X - 40;
        Ui.Box(c, box, new Color("#10151D"), Ui.ChainBlue, 2, 8);
        Ui.Text(c, box.Position + new Vector2(14, 8), Ui.FirstAt(lw, fs - 2, Ui.Bold, "EXPLAIN · release View to go back", "EXPLAIN · let go of View", "EXPLAIN"), fs - 2, Ui.Txt2, Ui.Bold, lw);
        for (int i = 0; i < rows.Count; i++)
        {
            Badge(c, rows[i].Badge, i + 1);
            float y = box.Position.Y + 36 + i * lh;
            Badge(c, new Vector2(box.Position.X + 14, y + (lh - 22) / 2), i + 1);
            string text = Ui.FirstAt(lw - 30, fs, null, rows[i].Text, rows[i].Text.Split('.')[0], rows[i].Short);
            Ui.TextMid(c, new Vector2(box.Position.X + 46, y), lh, text, fs, Ui.Txt);
        }
    }

    /// <summary>SHOP: where to badge the marks row of the first weapon card that has marks (null: none).</summary>
    private Vector2? ShopMarkBadge(World w, int p, Lay l, Panel s)
    {
        if (s.Section != 1) return null;
        ReadOnlySpan<ShopOffer?> offers = w.ShopOffers(p);
        for (int i = 0; i < offers.Length; i++)
            if (offers[i] is ShopOffer o && o.Kind == ShopOfferKind.Weapon && w.ShopPairings(p, i).Count > 0)
            {
                float x = l.Pad + i * (l.Card.X + l.CardGap);
                return new Vector2(x - 14, l.N >= 3 ? l.BodyY + l.Card.Y - 30 : MarkRowY(new Rect2(x, l.BodyY, l.Card), l) - 2);
            }
        return null;
    }

    private static void Badge(CanvasItem c, Vector2 at, int n)
    {
        c.DrawCircle(at + new Vector2(11, 11), 11, Ui.ChainBlue);
        Ui.TextMid(c, at, 22, n.ToString(System.Globalization.CultureInfo.InvariantCulture), 16, Ui.Ink, Ui.Bold, 22, HorizontalAlignment.Center);
    }
}
