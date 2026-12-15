using System;
using System.Collections.Generic;
using System.Linq;
using Evolve.Core.Content;
using Evolve.Core.Simulation;
using Evolve.Core.Stats;
using Godot;

namespace Evolve.Client.Ui;

/// <summary>
/// The build rail (build legibility round 3): the build stays on screen in every tab. 1P: a right column (body and
/// implants, weapons with their element hex, a craft-ready line, strains, what the focused thing changes, items).
/// 3–4P: a strip along the quadrant's bottom (weapons, body, strains). The focused card outlines the weapons it touches
/// and says how (green gain, red loss, blue craft), so nothing has to be remembered from another tab.
/// </summary>
public sealed partial class BreakScreen
{
    /// <summary>What the focused card does to each held weapon (slot index → short label, colour).</summary>
    private Dictionary<int, (string Text, Color Color)> AffectedWeapons(World w, int p, Item? cur)
    {
        var map = new Dictionary<int, (string, Color)>();
        if (cur is not Item it) return map;
        ContentSet c = w.Content;
        int n = w.WeaponCount(p);
        void Mods(IEnumerable<ModifierDef> mods, string? fillElement, TagFilterDef? fillFilter)
        {
            for (int i = 0; i < n; i++)
            {
                WeaponSlot ws = w.WeaponAt(p, i);
                string[] tags = w.EffectiveTags(p, ws.Weapon);
                if (fillElement != null && w.WeaponElement(p, ws.Weapon) == null && TagFilter.Matches(fillFilter, c.WeaponList[ws.Weapon].Tags, out _)
                    && c.ElementForTag(fillElement) is ElementDef fe)
                { map[i] = ($"+ {fe.Display}", Ui.Gain); continue; }
                foreach (ModifierDef m in mods)
                    if (m.Filter != null && TagFilter.Matches(m.Filter, tags, out _))
                    {
                        bool up = m.Value >= 0;
                        map[i] = (up ? "▲" : "▼", up ? Ui.Gain : Ui.Loss);
                        break;
                    }
            }
        }
        if (it.Kind == Kind.PickCard && w.CurrentOffer(p) is PickOffer offer && it.Index < offer.Cards.Count && offer.Kind == PickKind.Mutation)
        {
            MutationDef m = c.Mutation(offer.Cards[it.Index].Id);
            Mods(m.Modifiers, m.Fill?.Element, m.Fill?.Filter);
        }
        else if (it.Kind == Kind.ShopCard && w.ShopOffers(p)[it.Index] is ShopOffer o)
        {
            if (o.Kind == ShopOfferKind.Item) Mods(c.Item(o.Id).Modifiers, null, null);
            else
            {
                WeaponPreview pv = w.PreviewWeapon(p, o.Id, o.Tier);
                if (pv.TwinIndex >= 0) map[pv.TwinIndex] = ($"→ T{o.Tier + 1}", Ui.Gain);
                foreach (FusionPartner fp in pv.Partners)
                    if (fp.OwnedIndex >= 0 && !map.ContainsKey(fp.OwnedIndex)) map[fp.OwnedIndex] = ("⛓ fuses", Ui.ChainBlue);
            }
        }
        return map;
    }

    /// <summary>The first craft that's possible now, as "Railgun + Tesla Coil: fuse ready" (null when none).</summary>
    private string? ReadyCraftLine(World w, int p)
    {
        CraftEntry? ce = Crafts(w, p).Where(x => x.Kind is CraftKind.Combine or CraftKind.Fuse or CraftKind.Feed).Cast<CraftEntry?>().FirstOrDefault();
        if (ce is not CraftEntry e) return null;
        string Name(int i) => Ui.ShortName(w.Content.WeaponList[w.WeaponAt(p, i).Weapon].Display);
        string what = e.Kind switch { CraftKind.Fuse => "fuse ready", CraftKind.Combine => "combine ready", _ => "feed ready" };
        return e.B >= 0 && e.Kind != CraftKind.Combine ? $"⛓ {Name(e.A)} + {Name(e.B)}: {what}" : $"⛓ {Name(e.A)}: {what}";
    }


    // ---------------------------------------------------------------- 1P: the right column

    private void BuildColumn(Xf t, World w, int p, Panel s, Item? cur)
    {
        CanvasItem c = t.C;
        var r = t.R(824, 88, 380, 604);
        Ui.Box(c, r, new Color(0.094f, 0.11f, 0.14f, 0.9f), Ui.Rule, 1, 6);
        float x = r.Position.X + 14, y = r.Position.Y + 10, wid = r.Size.X - 28, limit = r.End.Y - 46;
        int occupied = Ui.BodySlots.Count(sl => w.ImplantIn(p, sl) != null);
        Ui.Text(c, new Vector2(x, y), "YOUR BUILD", 20, Ui.Txt2, Ui.Bold);
        string imp = $"Implants {occupied}/{Ui.BodySlots.Count}";
        Ui.Text(c, new Vector2(r.End.X - 14 - Ui.Width(imp, 18), y + 2), imp, 18, Ui.Txt2);
        y += 30;
        // Body: a small figure, then each slot's implant (or "empty").
        IReadOnlyList<string> slots = Ui.BodySlots;
        bool Has(int i) => i < slots.Count && w.ImplantIn(p, slots[i]) != null;
        Figure(c, new Rect2(x, y, 46, 92), Has(0), Has(1), Has(2), Has(3));
        float ly = y + 2;
        foreach (string slot in slots)
        {
            float sx = x + 62;
            sx += Ui.Text(c, new Vector2(sx, ly + 2), Ui.SlotWord(slot), 16, Ui.Txt2, Ui.Bold) + 8;
            if (w.ImplantIn(p, slot) is string id)
            {
                MutationDef m = w.Content.Mutation(id);
                sx += Ui.TagMark(c, m.Strain, new Vector2(sx, ly + 2), 16) + 6;
                Ui.Text(c, new Vector2(sx, ly), m.Display, 20, Ui.Txt, null, r.End.X - 14 - sx);
            }
            else Ui.Text(c, new Vector2(sx, ly), "empty", 20, Ui.Off);
            ly += 23;
        }
        y += 100;
        // Weapons (not on the BUILD tab: its tiles are the weapons).
        Dictionary<int, (string Text, Color Color)> affected = AffectedWeapons(w, p, cur);
        HashSet<int> outlined = OutlineFor(w, p, cur);
        if (s.Section != 2)
        {
            string count = $"{w.WeaponCount(p)} of {w.WeaponSlotCount(p)}";
            Ui.Text(c, new Vector2(x, y), "WEAPONS", 18, Ui.Txt2, Ui.Bold);
            Ui.Text(c, new Vector2(r.End.X - 14 - Ui.Width(count, 18), y), count, 18, Ui.Txt2);
            y += 24;
            for (int i = 0; i < w.SlotsShown(p); i++)
            {
                var row = new Rect2(x, y, wid, 34);
                RailWeapon(c, w, p, row, i, affected.TryGetValue(i, out var a) ? a : null, outlined.Contains(i) || affected.ContainsKey(i), 20);
                y += 38;
            }
        }
        if (ReadyCraftLine(w, p) is string craft && y + 26 <= limit)
        {
            string line = s.Section == 2 ? craft : craft + " · BUILD";
            Ui.Text(c, new Vector2(x, y + 2), Ui.FirstAt(wid, 18, Ui.Bold, line, craft, "⛓ craft ready · BUILD"), 18, Ui.ChainBlue, Ui.Bold, wid);
            y += 28;
        }
        // Strains: ring, name, pips toward the last set, and the state in words.
        List<StrainRow> strains = StrainRows(w, p);
        if (strains.Count > 0 && y + 50 <= limit)
        {
            y += 4;
            Ui.Text(c, new Vector2(x, y), "STRAINS", 18, Ui.Txt2, Ui.Bold);
            y += 24;
            foreach (StrainRow sr in strains)
            {
                if (y + 26 > limit) break;
                float sx = x + Ui.TagMark(c, sr.Strain.Tag, new Vector2(x, y + 1), 20) + 8;
                sx += Ui.Text(c, new Vector2(sx, y), $"{sr.Strain.Display} strain", 20, sr.Sets > 0 ? Ui.Txt : Ui.Txt2, sr.Sets > 0 ? Ui.Bold : null) + 8;
                int of = sr.Strain.Sets.Length > 0 ? sr.Strain.Sets.Max(z => z.Count) : sr.Count;
                sx += Ui.Pips(c, new Vector2(sx, y + 1), 20, Math.Min(sr.Count, of), of, Ui.Txt) + 10;
                string state = sr.Next == null ? "all sets on" : sr.Sets > 0 ? $"{sr.Sets} on · {sr.Next.Count - sr.Count} more" : $"{sr.Next.Count}-set: {sr.Next.Count - sr.Count} more";
                string fit = Ui.FirstAt(r.End.X - 14 - sx, 18, null, state, sr.Next == null ? "all on" : $"+{sr.Next.Count - sr.Count}", "");
                if (fit.Length > 0) Ui.Text(c, new Vector2(sx, y + 1), fit, 18, sr.Sets > 0 ? Ui.Gain : Ui.Txt2);
                y += 26;
            }
        }
        // What the focused thing changes (losses first); with nothing focused that changes stats, the key stats.
        IReadOnlyList<StatChange>? changes = FocusedChanges(w, p, s, cur);
        var changed = changes?.Where(cc => cc.Changed).OrderBy(cc => cc.After < cc.Before ? 0 : 1).ToList();
        if (y + 50 <= limit)
        {
            y += 4;
            Ui.Text(c, new Vector2(x, y), changed is { Count: > 0 } ? "CHANGES" : "KEY STATS", 18, Ui.Txt2, Ui.Bold);
            y += 24;
            if (changed is { Count: > 0 })
                foreach (StatChange sc in changed)
                {
                    if (y + 25 > limit) break;
                    bool up = sc.After > sc.Before;
                    Ui.Text(c, new Vector2(x, y), sc.Stat.Display, 20, Ui.Txt2, null, 190);
                    Ui.Text(c, new Vector2(x + 180, y), $"{BreakSections.Format(sc.Stat, sc.Before)} → {BreakSections.Format(sc.Stat, sc.After)} {(up ? "▲" : "▼")}", 20, up ? Ui.Gain : Ui.Loss, Ui.Bold, wid - 180, HorizontalAlignment.Right);
                    y += 25;
                }
            else
                foreach (StatRole role in new[] { StatRole.MaxHp, StatRole.Armor, StatRole.Damage, StatRole.AttackSpeed, StatRole.CritChance, StatRole.MoveSpeed })
                {
                    if (y + 25 > limit || w.Content.Stats.ByRole(role) is not StatDef st) break;
                    Ui.Text(c, new Vector2(x, y), st.Display, 20, Ui.Txt2, null, 190);
                    Ui.Text(c, new Vector2(x + 180, y), BreakSections.FormatBonus(st, w.PlayerStat(p, st).Value), 20, Ui.Txt, null, wid - 180, HorizontalAlignment.Right);
                    y += 25;
                }
        }
        IReadOnlyList<string> items = w.Items(p);
        if (items.Count > 0 && y + 26 <= limit)
        {
            string names = string.Join(" · ", items.GroupBy(i => i).Select(g => w.Content.Item(g.Key).Display + (g.Count() > 1 ? " ×" + g.Count() : "")));
            float iw = Ui.Text(c, new Vector2(x, y + 4), "ITEMS", 18, Ui.Txt2, Ui.Bold) + 10;
            string fit = Ui.FirstAt(wid - iw, 18, null, names, $"{items.Count} items · see Breakdown");
            Ui.Text(c, new Vector2(x + iw, y + 4), fit, 18, Ui.Txt, null, wid - iw);
        }
        bool kb = Ui.IsKeyboard(DeviceOf(p));
        float bx = Ui.Button(c, new Vector2(x, r.End.Y - 38), kb ? "Tab" : "View", kb, 26);
        Ui.TextMid(c, new Vector2(x + bx + 8, r.End.Y - 38), 26, "Breakdown", 20, Ui.Txt2);
    }

    /// <summary>
    /// One weapon on the rail: mode, name, tier, a change label, the element hex (striped = filled). Narrow tiles (the
    /// 3–4P strip) use shorter names ("Tesla Coil" → "Tesla" → "Tesl") and drop the tier before anything is trimmed.
    /// </summary>
    private void RailWeapon(CanvasItem c, World w, int p, Rect2 r, int index, (string Text, Color Color)? change, bool outline, int fs)
    {
        if (index >= w.WeaponCount(p))
        {
            DashedBox(c, r);
            if (Ui.FitsAt("empty", fs - 2, r.Size.X - 12)) Ui.TextMid(c, r.Position + new Vector2(8, 0), r.Size.Y, "empty", fs - 2, Ui.Off);
            return;
        }
        WeaponSlot ws = w.WeaponAt(p, index);
        WeaponDef wd = w.Content.WeaponList[ws.Weapon];
        string[] tags = w.EffectiveTags(p, ws.Weapon);
        Color line = change is { } ch ? ch.Color : outline ? Ui.PlayerColor(p) : Colors.Transparent;
        Ui.Box(c, r, new Color("#1B2230"), line, line.A > 0 ? 2 : 0, 6);
        bool narrow = r.Size.X < 160;
        float pad = narrow ? 5 : 8, icon = narrow ? 13 : 16, hs = MathF.Min(narrow ? 15 : 18, r.Size.Y - 10);
        float x = r.Position.X + pad;
        Ui.Draw(c, Ui.ModeIcon(tags), new Vector2(x, r.Position.Y + (r.Size.Y - icon) / 2), icon, Ui.Txt);
        x += icon + 5;
        string? elem = tags.FirstOrDefault(z => z.StartsWith("element:", StringComparison.Ordinal));
        float right = r.End.X - pad - (elem != null ? hs + 4 : 0);
        if (elem != null) Ui.Element(c, elem, new Vector2(r.End.X - pad - hs, r.Position.Y + (r.Size.Y - hs) / 2), hs, !wd.Tags.Contains(elem));
        string tier = IsEvolved(w, ws.Weapon) ? $"E{ws.Tier}" : $"T{ws.Tier}";
        string tail = change?.Text ?? tier; // a change label takes the tier's place on narrow tiles
        Color tailCol = change?.Color ?? Ui.Txt2;
        string shortName = Ui.ShortName(wd.Display), word = shortName.Split(' ')[0];
        string[] names = narrow
            ? [shortName, word, word[..Math.Min(4, word.Length)], word[..Math.Min(3, word.Length)]]
            : [wd.Display, shortName, word];
        float room = right - x;
        float tailW = Ui.Width(tail, fs - 2, change != null ? Ui.Bold : Ui.Body) + 5;
        // Prefer a whole word over the tier: name+tail, then the name alone, then cut words (never "…").
        var tries = new List<(string Name, bool Tail)>();
        foreach (string nm in names.Take(narrow ? 2 : names.Length)) tries.Add((nm, true));
        foreach (string nm in names.Take(narrow ? 2 : names.Length)) tries.Add((nm, false));
        if (narrow) { tries.Add((names[2], true)); tries.Add((names[2], false)); tries.Add((names[3], false)); }
        (string Name, bool Tail) pick = tries.FirstOrDefault(tr => Ui.FitsAt(tr.Name, fs, room - (tr.Tail ? tailW : 0), Ui.Bold));
        string name = pick.Name ?? "";
        bool showTail = pick.Name != null && pick.Tail;
        if (!narrow && change != null && tail != tier) // wide rows show the tier and the change
        {
            float tw = Ui.Width(tier, fs - 2) + 6;
            name = names.FirstOrDefault(nm => Ui.FitsAt(nm, fs, room - tailW - tw, Ui.Bold)) ?? word;
            x += Ui.TextMid(c, new Vector2(x, r.Position.Y), r.Size.Y, name, fs, Ui.Txt, Ui.Bold) + 6;
            x += Ui.TextMid(c, new Vector2(x, r.Position.Y), r.Size.Y, tier, fs - 2, Ui.Txt2) + 6;
            Ui.TextMid(c, new Vector2(x, r.Position.Y), r.Size.Y, tail, fs - 2, tailCol, Ui.Bold);
            return;
        }
        if (name.Length > 0) x += Ui.TextMid(c, new Vector2(x, r.Position.Y), r.Size.Y, name, fs, Ui.Txt, Ui.Bold) + 5;
        if (showTail && Ui.FitsAt(tail, fs - 2, right - x, change != null ? Ui.Bold : Ui.Body))
            Ui.TextMid(c, new Vector2(x, r.Position.Y), r.Size.Y, tail, fs - 2, tailCol, change != null ? Ui.Bold : null);
    }

    // ---------------------------------------------------------------- 3–4P: the strip along the quadrant's bottom

    /// <summary>The strip's height at 3–4P (0 at 1–2P, and on tabs that show the weapons themselves).</summary>
    /// <summary>The width <see cref="Ui.Pips"/> draws for <paramref name="of"/> pips at height <paramref name="h"/>.</summary>
    private static float PipsWidth(float h, int of) => of <= 0 ? 0 : of * MathF.Max(4f, h * 0.24f) + (of - 1) * MathF.Max(2f, h * 0.12f);

    private static float StripH(Lay l, int section) => l.N >= 3 && section is 0 or 1 or 2 or 3 ? (l.Tips ? 32 : 38) : 0;

    /// <summary>3–4P: the strip's box (panel-local). On BUILD it is the body row and a focus item that opens the Breakdown.</summary>
    private static Rect2 StripRect(Lay l, int section)
    {
        float h = StripH(l, section) - 6;
        return new Rect2(l.Pad, l.HintY - h - 5, l.Panel.Size.X - 2 * l.Pad, h);
    }

    /// <summary>3–4P: the build strip above the hints. PICKS, SHOP, READY: mini figure, the four weapons (hexes, change
    /// labels), strain rings. BUILD (the tiles are the weapons): the body row (each slot's figure and implant, or "empty"),
    /// strain rings; A on it opens the Breakdown (review 2026-12-13 U1, U2).</summary>
    private void QuadStrip(Xf t, World w, int p, Lay l, Item? cur)
    {
        CanvasItem c = t.C;
        bool body = _p[p].Section == 2;
        Rect2 sr0 = StripRect(l, _p[p].Section);
        float h = sr0.Size.Y, y = sr0.Position.Y, x = l.Pad, end = l.Panel.Size.X - l.Pad;
        c.DrawLine(t.P(x, y - 4), t.P(end, y - 4), Ui.Rule, 1);
        IReadOnlyList<string> slots = Ui.BodySlots;
        bool Has(int i) => i < slots.Count && w.ImplantIn(p, slots[i]) != null;
        bool focus = body && cur is Item fi && fi.Kind == Kind.Breakdown;
        if (focus)
        {
            Ui.Box(c, t.R(sr0.Position.X - 4, sr0.Position.Y - 2, sr0.Size.X + 8, sr0.Size.Y + 4), Colors.Transparent, Colors.White, 3, 5);
            Ui.Draw(c, Ui.Shape(p), t.P(sr0.Position.X - 13, sr0.Position.Y - 13), 18, Ui.PlayerColor(p));
        }
        if (!body)
        {
            Figure(c, t.R(x, y + 1, MathF.Round((h - 2) * 0.53f), h - 2), Has(0), Has(1), Has(2), Has(3));
            x += 24;
        }
        // Strains on the right: ring + count.
        List<StrainRow> strains = StrainRows(w, p);
        // Ring + pips toward the biggest set, as at 1–2P (review U14; was a bare count).
        static int Of(StrainRow sr) => sr.Strain.Sets.Length > 0 ? sr.Strain.Sets.Max(z => z.Count) : sr.Count;
        float sw = strains.Sum(sr => 20 + 4 + PipsWidth(16, Of(sr)) + 9);
        if (sw > 150) { strains = strains.Take(2).ToList(); sw = strains.Sum(sr => 20 + 4 + PipsWidth(16, Of(sr)) + 9); }
        float sx = end - sw;
        foreach (StrainRow sr in strains)
        {
            sx += Ui.TagMark(c, sr.Strain.Tag, t.P(sx, y + (h - 20) / 2), 20) + 4;
            sx += Ui.Pips(c, t.P(sx, y + (h - 16) / 2), 16, Math.Min(sr.Count, Of(sr)), Of(sr), Ui.Txt) + 9;
        }
        if (body)
        {
            // One cell per body slot: the slot's figure, then the implant's name or "empty". Cells are as wide as their
            // text; when the row is short, the longest name gives way to its longest word ("Cryo-Lattice" → "Lattice").
            float iw = Ui.BodySlotWidth(h - 6) + 4, gap = 12, room = end - sw - 8 - x;
            var names = new string[slots.Count];
            for (int i = 0; i < slots.Count; i++)
                names[i] = w.ImplantIn(p, slots[i]) is string id ? w.Content.Mutation(id).Display : "empty";
            float Need() => names.Sum(n => iw + Ui.Width(n, 18) + gap) - gap;
            for (int guard = 0; guard < 8 && Need() > room; guard++)
            {
                int longest = -1;
                for (int i = 0; i < names.Length; i++)
                    if (w.ImplantIn(p, slots[i]) != null && names[i].IndexOfAny([' ', '-']) > 0 && (longest < 0 || names[i].Length > names[longest].Length)) longest = i;
                if (longest < 0) break;
                names[longest] = names[longest].Split(' ', '-').OrderByDescending(x2 => x2.Length).First();
            }
            float cell = Need() > room ? MathF.Floor((room + gap) / Math.Max(1, slots.Count)) - gap : 0;
            float cx = x;
            for (int i = 0; i < slots.Count; i++)
            {
                bool has = w.ImplantIn(p, slots[i]) != null;
                float tw = cell > 0 ? cell - iw : Ui.Width(names[i], 18);
                Ui.BodySlot(c, t.P(cx, y + 3), h - 6, slots[i]);
                Ui.TextMid(c, t.P(cx + iw, y), h, names[i], 18, has ? Ui.Txt : Ui.Off, null, tw);
                cx += iw + tw + gap;
            }
            return;
        }
        Dictionary<int, (string Text, Color Color)> affected = AffectedWeapons(w, p, cur);
        HashSet<int> outlined = OutlineFor(w, p, cur);
        int shown = w.SlotsShown(p);
        float avail = end - sw - 8 - x, ww = MathF.Floor((avail - (shown - 1) * 5) / Math.Max(1, shown));
        for (int i = 0; i < shown; i++)
        {
            Rect2 rr = t.R(x + i * (ww + 5), y, ww, h);
            RailWeapon(c, w, p, rr, i, affected.TryGetValue(i, out var a) ? a : null, outlined.Contains(i) || affected.ContainsKey(i), 18);
        }
    }
}
