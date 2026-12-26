using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Evolve.Client.Ui.Kit;
using Evolve.Core.Content;
using Evolve.Core.Runs;
using Evolve.Core.Simulation;
using Evolve.Core.Stats;
using Godot;
using static Evolve.Client.Ui.Kit.Kit;

namespace Evolve.Client.Ui;

/// <summary>
/// The break's modals (mockups.md S.4), inside the player's own panel: Details (Y: everything a card or tile leaves out),
/// the replace / combine / fuse confirms (three lines and a hold), and the Breakdown (View: <see cref="BuildSheet"/>).
/// </summary>
public sealed partial class BreakScreen
{
    // ================================================================== build facts

    private readonly record struct StrainRow(StrainDef Strain, int Count, int Sets, SetBonusDef? Next);

    /// <summary>The player's strains (count, active sets, the next set), in registry order.</summary>
    private static List<StrainRow> StrainRows(World w, int p)
    {
        var rows = new List<StrainRow>();
        foreach (StrainDef s in w.Content.StrainList)
        {
            int n = w.StrainCount(p, s.Tag);
            if (n == 0) continue;
            int sets = w.ActiveSetBonuses(p).Count(k => k.StartsWith(s.Id + "#", StringComparison.Ordinal));
            rows.Add(new StrainRow(s, n, sets, s.Sets.OrderBy(x => x.Count).FirstOrDefault(x => x.Count > n)));
        }
        return rows;
    }

    private static HashSet<string> Occupied(World w, int p)
    {
        var occ = new HashSet<string>(StringComparer.Ordinal);
        foreach (string s in Ui.BodySlots) if (w.ImplantIn(p, s) != null) occ.Add(s);
        return occ;
    }

    private IReadOnlyCollection<string> KnownRecipes(World w, int p)
    {
        if (!w.RevealsRecipes(p)) return Discovered;
        var all = new HashSet<string>(Discovered, StringComparer.Ordinal);
        foreach (RecipeDef r in w.Content.RecipeList) if (w.RecipeAvailable(r)) all.Add(r.Id); // the Recipe Scanner never reveals a recipe with a locked parent
        return all;
    }

    /// <summary>Where a weapon's element comes from: "Cryo (its own)" / "Cryo ← Coolant Serum".</summary>
    private static string ElementSource(World w, int p, int weapon)
    {
        if (w.WeaponElement(p, weapon) is not ElementDef e) return "no element";
        if (w.FillSourceOf(p, weapon) is not string src) return $"{e.Display} (its own)";
        return $"{e.Display} ← {(w.Content.HasMutation(src) ? w.Content.Mutation(src).Display : w.Character(p)?.Display ?? "character")}";
    }

    /// <summary>What a mutation or item does to each held weapon: "Mines: + Cryo", "Railgun ▲" (S-d: the weapons it affects are in its Details).</summary>
    private static List<string> AffectedWeapons(World w, int p, IEnumerable<ModifierDef> mods, string? fillElement = null, TagFilterDef? fillFilter = null)
    {
        ContentSet c = w.Content;
        var rows = new List<string>();
        for (int i = 0; i < w.WeaponCount(p); i++)
        {
            WeaponSlot ws = w.WeaponAt(p, i);
            WeaponDef wd = c.WeaponList[ws.Weapon];
            if (fillElement != null && w.WeaponElement(p, ws.Weapon) == null && TagFilter.Matches(fillFilter, wd.Tags, out _) && c.ElementForTag(fillElement) is ElementDef fe)
            {
                rows.Add($"{wd.ShortDisplay} becomes {fe.Display}");
                continue;
            }
            string[] tags = w.EffectiveTags(p, ws.Weapon);
            foreach (ModifierDef m in mods)
                if (m.Filter != null && TagFilter.Matches(m.Filter, tags, out _)) { rows.Add($"{(m.Value >= 0 ? "▲" : "▼")} {wd.ShortDisplay}"); break; }
        }
        return rows;
    }

    /// <summary>A set's state in words (G5), <paramref name="now"/> before a pick and <paramref name="next"/> after it (equal outside a pick).</summary>
    private static string SetState(int count, int now, int next) =>
        now >= count && next >= count ? "active"
        : next >= count ? "turns on with this pick"
        : now >= count ? "turns off with this pick"
        : now == next ? $"{count - now} more"
        : $"{count - next} more after this";

    /// <summary>What changes, losses first, then by relative size.</summary>
    private static IEnumerable<StatChange> Ordered(IReadOnlyList<StatChange> changes) =>
        changes.Where(c => c.Changed).OrderBy(c => c.After < c.Before ? 0 : 1)
            .ThenByDescending(c => MathF.Abs(c.After - c.Before) / MathF.Max(0.01f, MathF.Abs(c.Before) + 1f));

    /// <summary>"▲ Armor 0 → 2 (+2)": the sign as a mark, never colour alone.</summary>
    private static string Delta(StatChange c)
    {
        bool up = c.After > c.Before;
        float d = c.After - c.Before;
        string ds = c.Stat.Format == StatFormat.Percent ? (d * 100f).ToString("+0.#;-0.#", CultureInfo.InvariantCulture) + "%" : d.ToString("+0.##;-0.##", CultureInfo.InvariantCulture);
        return $"{(up ? "▲" : "▼")} {c.Stat.Display} {BreakSections.Format(c.Stat, c.Before)} → {BreakSections.Format(c.Stat, c.After)} ({ds})";
    }

    private static string Cap(string s) => s.Length == 0 ? s : char.ToUpperInvariant(s[0]) + s[1..];

    private static string Delivery(WeaponDef wd) =>
        wd.Tags.FirstOrDefault(x => x.StartsWith("delivery:", StringComparison.Ordinal))?[9..] ?? "projectile";

    private static bool IsEvolved(World w, int weapon) => Ui.IsEvolved(w.Content.WeaponList[weapon].Tags);

    // ================================================================== drawing

    /// <summary>A modal's words: its title (longest form first), its lines, and for a confirm what the hold does.</summary>
    private readonly record struct ModalText(string[] Title, List<Line> Lines, string Hold = "", bool Irreversible = false);

    private void DrawModal(CanvasItem c, World w, int p, Lay l, Panel s, bool kb)
    {
        if (s.Modal == Modal.Sheet) // the Breakdown: its own component, one page at 1P
        {
            float top = l.Section.Position.Y - S2;
            Rect2 sheet = l.Large ? new Rect2(l.Section.Position.X, top, l.Section.Size.X, l.Hints.Position.Y - S4 - top) : l.Modal;
            s.Sheet.Draw(c, sheet, w, p, l.N switch { 1 => SheetSize.Wide, 2 => SheetSize.Half, _ => SheetSize.Quad });
            return;
        }
        if (s.Modal == Modal.Compose) { DrawComposer(c, w, p, l, s, kb); return; }
        ModalText m = ModalContent(w, p, s);
        Ui.Probe?.Cover(c, new Rect2(l.Section.Position.X, l.Tabs.End.Y, l.Section.Size.X, l.Hints.Position.Y - l.Tabs.End.Y)); // dimmed: out of play (text-fit probe)
        if (l.Large && s.Section == 2) c.DrawRect(new Rect2(l.Section.Position.X - S1, l.Tabs.End.Y + 1, l.Section.Size.X + 2 * S1, l.Hints.Position.Y - S1 - l.Tabs.End.Y), Ui.Surface0 with { A = 0.6f }); // the cards dim themselves; the build doesn't
        // 1P: narrower than the panel, so lines stay short enough to read; else the panel's width. As tall as its text.
        Rect2 max = l.Large ? new Rect2(l.Section.GetCenter().X - 420, l.Section.Position.Y - S2, 840, l.Hints.Position.Y - S1 - l.Section.Position.Y + S2) : l.Modal;
        int size = l.Small ? TMin : TBody;
        float width = max.Size.X - 2 * S4, chrome = Line(TLabel) + S2 * 2 + S3, hold = m.Hold.Length > 0 ? HoldH + S2 : 0, room = max.Size.Y - chrome - hold;
        var pages = new List<List<(Line L, string Text, float Y, float Indent, bool First)>> { new() };
        float y = 0;
        for (int i = 0; i < m.Lines.Count; i++)
        {
            Line ln = m.Lines[i];
            int px = ln.Caps ? TMin : size;
            float indent = ln.Tag != null || ln.Icon != G.None || ln.Slot != null ? IconMin + S2 : 0, h = Line(px) + 2;
            List<string> rows = Ui.Wrap(ln.Text, px, width - indent, 12, ln.Bold || ln.Caps ? Ui.Bold : Ui.Body);
            // A line stays whole when a page can hold it, and a header stays with what it heads.
            float need = rows.Count * h + (ln.Caps ? S2 + Line(size) + 2 : 0);
            if (y > 0 && y + need > room && need <= room) { pages.Add([]); y = 0; }
            if (ln.Caps && y > 0) y += S2;
            for (int r = 0; r < rows.Count; r++)
            {
                if (y + h > room && pages[^1].Count > 0) { pages.Add([]); y = 0; }
                pages[^1].Add((ln, rows[r], y, indent, r == 0));
                y += h;
            }
            y += ln.Caps ? 0 : S1;
        }
        s.Pages = pages.Count;
        s.Page = Math.Clamp(s.Page, 0, s.Pages - 1);
        Rect2 box = max;
        if (!l.Small && pages.Count == 1) box = new Rect2(max.Position, new Vector2(max.Size.X, Math.Clamp(y + chrome + hold + S2, MathF.Min(max.Size.Y, l.N == 2 ? l.BtnY + l.BtnH + S4 - max.Position.Y : 200), max.Size.Y)));
        Ui.Box(c, box, Ui.ModalBg with { A = 1f }, null, 0, RLg); // opaque: nothing shows through
        float dots = pages.Count > 1 ? pages.Count * 16 + S2 : 0;
        Rect2 b = Modal_(c, box, Ui.First(box.Size.X - 2 * S4 - dots, TLabel, Ui.Bold, m.Title), s.Page, s.Pages);
        foreach ((Line ln, string text, float ly, float indent, bool first) in pages[s.Page])
        {
            Vector2 at = b.Position + new Vector2(0, ly);
            if (ln.Caps) { Caps(c, at, text, width); continue; }
            float iy = at.Y + (Line(size) - IconMin) / 2;
            if (first && ln.Tag != null) Ui.TagMark(c, ln.Tag, new Vector2(at.X, iy), IconMin, ln.IconColor);
            else if (first && ln.Slot != null) Ui.BodySlot(c, new Vector2(at.X, iy), IconMin, ln.Slot);
            else if (first && ln.Icon != G.None) Ui.Draw(c, ln.Icon, new Vector2(at.X, iy), IconMin, ln.IconColor ?? ln.Color);
            Ui.Text(c, at + new Vector2(indent, 0), text, size, ln.Color, ln.Bold ? Ui.Bold : null, width - indent);
        }
        if (hold > 0)
            HoldButton(c, new Rect2(b.Position.X, box.End.Y - S2 - HoldH, width, HoldH), m.Hold, MathF.Min(1f, s.E.HeldFor(Btn.A) / MenuEdges.HoldSeconds), false, m.Irreversible, true, kb);
        else if (s.Modal == Modal.Detail && l.Large) // the neighbours, outside the box
        {
            Ui.TextMid(c, new Vector2(box.Position.X - 34, box.Position.Y), box.Size.Y, "◀", TBody, Ui.Txt2);
            Ui.TextMid(c, new Vector2(box.End.X + S3, box.Position.Y), box.Size.Y, "▶", TBody, Ui.Txt2);
        }
    }

    private static Rect2 Modal_(CanvasItem c, Rect2 r, string title, int page, int pages) => Kit.Kit.Modal(c, r, title, page, pages, false);

    // ================================================================== words

    private ModalText ModalContent(World w, int p, Panel s)
    {
        var lines = new List<Line>();
        Color tx = Ui.Txt, t2 = Ui.Txt2;
        switch (s.Modal)
        {
            case Modal.Replace: return ReplaceContent(w, p, s);
            case Modal.Craft: return CraftContent(w, p, s);
        }
        Item it = s.Target;
        void Changes(IReadOnlyList<StatChange> ch)
        {
            List<StatChange> list = [.. Ordered(ch)];
            if (list.Count > 0) lines.Add(new("Stats", t2, Caps: true));
            foreach (StatChange d in list) lines.Add(new(Delta(d), tx));
        }
        void WithBuild(IEnumerable<string> rows)
        {
            List<string> list = [.. rows];
            if (list.Count > 0) lines.Add(new("With your build", t2, Caps: true));
            foreach (string r in list) lines.Add(new(Cap(r), tx));
        }
        switch (it.Kind)
        {
            case Kind.ShopCard when it.Index < w.ShopOffers(p).Length && w.ShopOffers(p)[it.Index] is ShopOffer o:
            {
                if (o.Kind == ShopOfferKind.Weapon) return WeaponContent(w, p, o.Id, o.Tier, -1, o.Price, it.Index);
                ItemDef item = w.Content.Item(o.Id);
                lines.Add(new(item.Description, tx));
                lines.Add(new(item.Unique ? "Permanent · unique (offered once)" : "Permanent · stacks if bought again", t2));
                Changes(w.PreviewStats(p, item.Modifiers));
                WithBuild([.. Ui.Ranked(w.ShopPairings(p, it.Index)).Select(Ui.PairWords), .. AffectedWeapons(w, p, item.Modifiers)]);
                return new([$"{item.Display.ToUpperInvariant()} · ◎{o.Price}", item.Display.ToUpperInvariant()], lines);
            }
            case Kind.Tile when it.Index < w.WeaponCount(p):
            {
                WeaponSlot ws = w.WeaponAt(p, it.Index);
                return WeaponContent(w, p, w.Content.WeaponList[ws.Weapon].Id, ws.Tier, it.Index, null, -1);
            }
            case Kind.PickCard when w.CurrentOffer(p) is PickOffer po && it.Index < po.Cards.Count:
            {
                PickCard card = po.Cards[it.Index];
                var (a, rm) = w.OfferModifiers(p, it.Index);
                IReadOnlyList<StatChange> ch = w.PreviewStats(p, a, rm);
                IEnumerable<string> pairs = Ui.Ranked(w.PickPairings(p, it.Index)).Where(x => x.Kind != PairingKind.Strain).Select(Ui.PairWords);
                if (po.Kind == PickKind.Stat)
                {
                    lines.Add(new($"{BreakSections.Describe(w.Content, card).Split("  ")[0]} · tier {card.Tier switch { 1 => "I", 2 => "II", _ => "III" }}", tx, Bold: true));
                    if (StatWords(w, card.Id) is { Length: > 0 } words) lines.Add(new(words, tx));
                    Changes(ch);
                    return new([w.Content.Stats.Contains(card.Id) ? w.Content.Stats.Get(card.Id).Display.ToUpperInvariant() : "STAT"], lines);
                }
                if (po.Kind == PickKind.Item)
                {
                    ItemDef item = w.Content.Item(card.Id);
                    lines.Add(new(item.Description, tx));
                    lines.Add(new("Bonus item · free", t2));
                    Changes(ch);
                    WithBuild([.. pairs, .. AffectedWeapons(w, p, item.Modifiers)]);
                    return new([item.Display.ToUpperInvariant()], lines);
                }
                MutationDef m = w.Content.Mutation(card.Id);
                lines.Add(new(m.Description, tx));
                if (m.Kind == MutationKind.Implant) lines.Add(new($"{Ui.SlotWord(m.Slot)} implant · always on", t2, Slot: m.Slot));
                else lines.Add(new("Serum · stacks with copies", t2, Icon: G.Serum));
                string? old = w.ReplacedBy(p, m.Id);
                if (old != null)
                {
                    lines.Add(new($"Replaces {w.Content.Mutation(old).Display}:", tx, Icon: G.Ban));
                    foreach (string loss in w.ReplaceLosses(p, old).Skip(1)) lines.Add(new(Cap(loss), tx));
                }
                if (w.Content.StrainForTag(m.Strain) is StrainDef st)
                {
                    int now = w.StrainCount(p, m.Strain), next = now + 1 - (old != null && w.Content.Mutation(old).Strain == m.Strain ? 1 : 0);
                    lines.Add(new($"{st.Display} strain: you have {now}, {next} after this pick", tx, Bold: true, Tag: st.Tag));
                    foreach (SetBonusDef set in st.Sets.OrderBy(x => x.Count))
                        lines.Add(new($"{set.Count}-set, {SetState(set.Count, now, next)}: {set.Description}", next >= set.Count ? tx : t2, Icon: G.Star, IconColor: next >= set.Count ? Ui.StrainColor(st.Tag) : Ui.Off));
                }
                Changes(ch);
                WithBuild([.. pairs, .. AffectedWeapons(w, p, m.Modifiers, m.Fill?.Element, m.Fill?.Filter)]);
                return new([m.Display.ToUpperInvariant()], lines);
            }
            case Kind.Craft when Crafts(w, p) is var crafts && it.Index < crafts.Count:
            {
                // The row in full, then everything the preview leaves out.
                CraftEntry e = crafts[it.Index];
                lines.Add(new(Cap(e.Text.Replace("⛓ ", "", StringComparison.Ordinal)), tx, Bold: true));
                if (e.Kind == CraftKind.Feed)
                {
                    WeaponDef copy = w.Content.WeaponList[w.WeaponAt(p, e.B).Weapon];
                    lines.Add(new($"Uses up your {copy.Display} T{w.WeaponAt(p, e.B).Tier} and frees its slot · free", tx));
                }
                else if (e.B >= 0) CraftFacts(w, p, e.A, e.B, w.PreviewFuse(p, e.A, e.B) != null && w.CombinePartner(p, e.A) != e.B, lines);
                else lines.Add(new("Look for it in the shop, or take it in a trade.", t2));
                return new(["CRAFT"], lines);
            }
            case Kind.TradeCard: return TradeRules(w, p, it.Index);
            case Kind.Slot when w.ImplantIn(p, Ui.BodySlots[it.Index]) is string worn: return OwnedContent(w, p, worn, false);
            case Kind.Owned when OwnedOf(w, p, s.OwnedList) is var own && it.Index < own.Count: return OwnedContent(w, p, own[it.Index].Id, s.OwnedList == 1);
        }
        return new([""], lines);
    }

    /// <summary>Two lines and a hold: what you lose (strain and set changes too), what you gain. The rest is in the card's Details.</summary>
    private static ModalText ReplaceContent(World w, int p, Panel s)
    {
        var lines = new List<Line>();
        if (w.CurrentOffer(p) is not PickOffer o || s.Target.Index >= o.Cards.Count || w.ReplacedBy(p, o.Cards[s.Target.Index].Id) is not string oldId) return new([""], lines);
        MutationDef nu = w.Content.Mutation(o.Cards[s.Target.Index].Id), old = w.Content.Mutation(oldId);
        string S(MutationDef m) => w.Content.StrainForTag(m.Strain)?.Display ?? "";
        IEnumerable<int> Crossed(MutationDef m, int from, int to) => w.Content.StrainForTag(m.Strain)?.Sets.Select(x => x.Count).Where(k => from >= k != to >= k).Order() ?? Enumerable.Empty<int>();
        int was = w.StrainCount(p, old.Strain), now = w.StrainCount(p, nu.Strain);
        bool same = old.Strain == nu.Strain;
        var lose = new List<string> { old.Display };
        if (!same)
        {
            lose.Add($"{S(old)} {was} → {was - 1}");
            lose.AddRange(Crossed(old, was, was - 1).Select(k => $"{S(old)} {k}-set OFF"));
        }
        var gain = new List<string> { nu.Display };
        if (!same)
        {
            gain.Add($"{S(nu)} {now} → {now + 1}");
            gain.AddRange(Crossed(nu, now, now + 1).Select(k => $"{S(nu)} {k}-set ON"));
        }
        lines.Add(new("You lose: " + string.Join(" · ", lose), Ui.Txt, Bold: true));
        lines.Add(new("You gain: " + string.Join(" · ", gain), Ui.Txt));
        return new([$"REPLACE YOUR {Ui.SlotWord(nu.Slot)} IMPLANT", "REPLACE AN IMPLANT"], lines, "Replace " + old.Display, true);
    }

    private ModalText WeaponContent(World w, int p, string id, int tier, int owned, int? price, int offerIndex)
    {
        var lines = new List<Line>();
        Color tx = Ui.Txt, t2 = Ui.Txt2;
        WeaponDef wd = w.Content.Weapon(id);
        WeaponPreview pv = w.PreviewWeapon(p, id, tier, owned);
        string[] tags = owned >= 0 ? w.EffectiveTags(p, w.WeaponAt(p, owned).Weapon) : wd.Tags;
        string? elem = tags.FirstOrDefault(x => x.StartsWith("element:", StringComparison.Ordinal));
        bool evolved = Ui.IsEvolved(wd.Tags);
        if (wd.Description.Length > 0) lines.Add(new(wd.Description, tx));
        lines.Add(new($"{Ui.ModeWord(tags)} · {Ui.Reach(w.Content, wd.Tags)} · {Delivery(wd)} · {wd.Stats.AttacksPerSecond:0.##}/s · range {wd.Stats.Range:0.#} m", t2, Icon: Ui.ModeIcon(tags)));
        if (Ui.FamilyLine(w.Content, wd.Tags) is { Length: > 0 } fam) lines.Add(new(fam, t2)); // C3: what the family means
        string idle = Math.Abs(pv.IdleDps - pv.Dps) > 0.5f ? $" · idle ≈ {pv.IdleDps:0}" : "";
        string best = pv.BestSameMode.Length > 0 ? $" · your best {Ui.ModeWord(tags).ToLowerInvariant()}: {pv.BestSameMode} ≈ {pv.BestSameModeDps:0}" : "";
        lines.Add(new($"≈ {pv.Dps:0} DPS with your stats (est.){idle}{best}", tx));
        if (owned < 0)
        {
            int n = w.WeaponCount(p), max = w.WeaponSlotCount(p);
            if (pv.CannotHold is string why) lines.Add(new(Cap(why), tx, Icon: G.Ban));
            else if (offerIndex >= 0 && w.BuyCombinesInto(p, offerIndex) >= 0) lines.Add(new($"Weapons full: buying combines into your {wd.Display} T{tier} → T{tier + 1} (free)", tx, Bold: true));
            else if (!w.CanPlaceWeapon(p, id, tier)) lines.Add(new("Weapons full · sell one first (hold X on a weapon)", tx, Icon: G.Ban));
            else
            {
                if (pv.TwinIndex >= 0) lines.Add(new($"You hold {wd.Display} T{tier} → combine to T{tier + 1} in BUILD (free)", tx, Bold: true));
                if (n < max) lines.Add(new($"▲ Weapons {n}/{max} → {n + 1}/{max}", tx));
            }
        }
        else
        {
            lines.Add(new($"Sell value ◎{w.SellValue(p, owned)}{(w.WeaponCount(p) == 1 ? " · your only weapon: can't sell" : "")}", tx));
            if (elem != null) lines.Add(new($"Element: {ElementSource(w, p, w.WeaponAt(p, owned).Weapon)}{(wd.Tags.Contains(elem) ? "" : " (striped hex)")}", t2));
        }
        List<string> pairs = offerIndex < 0 ? [] : [.. Ui.Ranked(w.ShopPairings(p, offerIndex)).Where(x => x.Kind is not (PairingKind.Fuse or PairingKind.Twin)).Select(Ui.PairWords)];
        if (pv.Links.Count + pairs.Count > 0)
        {
            lines.Add(new("With your build", t2, Caps: true));
            foreach (string r in pairs) lines.Add(new(Cap(r), tx));
            foreach (BuildLink link in pv.Links)
                if (!pairs.Any(r => r.Contains(link.Display, StringComparison.Ordinal)))
                    lines.Add(new(link.Applies ? link.Display : $"{link.Display} · {link.Reason}", link.Applies ? tx : t2, Icon: link.Applies ? G.Check : G.Ban));
        }
        if (pv.Partners.Count > 0 && !evolved)
        {
            lines.Add(new("Fuses with", t2, Caps: true));
            IReadOnlyCollection<string> known = KnownRecipes(w, p);
            foreach (FusionPartner fp in pv.Partners)
            {
                WeaponDef res = w.Content.Weapon(fp.Recipe.Result), partner = w.Content.Weapon(fp.PartnerId);
                if (fp.OwnedIndex >= 0)
                {
                    // Q-085: owning both parents names the result.
                    lines.Add(new($"your {partner.Display} T{w.WeaponAt(p, fp.OwnedIndex).Tier} → {res.Display.ToUpperInvariant()} · {Ui.ModeWord(res.Tags)} · EVOLVED", tx, Icon: G.Chain, Bold: true));
                    lines.Add(new($"needs both T{w.Content.Shop.FusionMinTier}+ · fee ◎{w.FusionFee(p)}", t2));
                }
                else if (known.Contains(fp.Recipe.Id)) lines.Add(new($"{partner.Display} → {res.Display}", t2, Icon: G.Chain));
                else lines.Add(new(RecipeHints.Describe(partner), t2, Icon: G.Chain));
            }
        }
        lines.Add(new("Tags", t2, Caps: true));
        lines.Add(new(TagWords(tags), t2));
        string t = $"{(evolved ? "E" : "T")}{tier}", cost = price is int v ? $" · ◎{v}" : "";
        return new([$"{wd.Display.ToUpperInvariant()} {t}{cost}", $"{wd.ShortDisplay.ToUpperInvariant()} {t}{cost}", $"{wd.ShortDisplay.ToUpperInvariant()} {t}"], lines);
    }

    private static string TagWords(IEnumerable<string> tags) =>
        string.Join(" · ", tags.Where(x => !x.StartsWith("tier:", StringComparison.Ordinal) && !x.StartsWith("mode:", StringComparison.Ordinal)).Select(x => x[(x.IndexOf(':') + 1)..]));

    /// <summary>The combine / fuse confirm: what it uses, what it costs, that it can't be undone. Its Details (Y on the row) have the rest.</summary>
    private ModalText CraftContent(World w, int p, Panel s)
    {
        var lines = new List<Line>();
        Color tx = Ui.Txt;
        int money = w.Currency(p), n = w.WeaponCount(p);
        string[] Title(string id, int level)
        {
            WeaponDef rw = w.Content.Weapon(id);
            string mode = Ui.ModeWord(rw.Tags);
            return [$"FUSE → {mode} · {rw.Display.ToUpperInvariant()} · EVOLVED", $"FUSE → {rw.Display.ToUpperInvariant()} · EVOLVED", $"FUSE → {rw.Display.ToUpperInvariant()}", $"→ {rw.ShortDisplay.ToUpperInvariant()} E{level}"];
        }
        if (s.ShopFuse)
        {
            // Q-109 fuse-in: buy the card and fuse it straight into the held partner (no free slot needed).
            if (s.CraftA >= w.ShopOffers(p).Length || w.ShopOffers(p)[s.CraftA] is not ShopOffer so || s.CraftB >= n) return new([""], lines);
            WeaponSlot held = w.WeaponAt(p, s.CraftB);
            WeaponDef hd = w.Content.WeaponList[held.Weapon];
            if (w.RecipeFor(so.Id, hd.Id) is not RecipeDef rec) return new([""], lines);
            int fee = w.FusionFee(p), cost = so.Price + fee;
            lines.Add(new($"Uses this {w.Content.Weapon(so.Id).ShortDisplay} and your {hd.ShortDisplay} T{held.Tier} · no free slot needed", tx));
            lines.Add(new(money >= cost ? $"◎{Money(money)} → ◎{Money(money - cost)} (price {so.Price} + fee {fee})" : $"Costs ◎{Money(cost)} (price {so.Price} + fee {fee}) · need {Money(cost - money)} more", tx, Bold: true));
            lines.Add(new("Can't be undone.", tx));
            return new(Title(rec.Result, w.FusedLevel(so.Tier, held.Tier)), lines, "Buy and fuse", true);
        }
        if (s.CraftA >= n || s.CraftB >= n) return new([""], lines);
        if (w.Setup.PlayerCount >= 3 && s.Target.Kind == Kind.Tile && s.Target.Index < n && Deeds(w, p, s.Target.Index).Count(d => d.Ready) is int ways && ways > 1)
            lines.Add(new($"◀▶ {s.Deed + 1} of {ways} ways to use it", Ui.ChainBlue, Bold: true));
        if (s.CraftFeed && w.Setup.PlayerCount >= 3)
        {
            WeaponSlot into = w.WeaponAt(p, s.CraftA), copy = w.WeaponAt(p, s.CraftB);
            WeaponDef id = w.Content.WeaponList[into.Weapon];
            lines.Add(new($"Uses up your {w.Content.WeaponList[copy.Weapon].Display} T{copy.Tier} and frees its slot · free", tx));
            lines.Add(new(FeedWords(w, into, copy.Tier), tx));
            return new([$"FEED → {id.Display.ToUpperInvariant()}", $"FEED → {id.ShortDisplay.ToUpperInvariant()}"], lines, "Feed");
        }
        if (!s.CraftFuse)
        {
            CombinePreview cp = w.PreviewCombine(p, s.CraftA);
            string name = w.Content.WeaponList[w.WeaponAt(p, s.CraftA).Weapon].Display.ToUpperInvariant();
            lines.Add(new($"Uses both weapons: {n} → {n - 1} slots", tx));
            lines.Add(new($"Damage ×{cp.DamageRatio:0.##} · free", tx));
            lines.Add(new(cp.Blocked is string why ? Cap(why) : "Can't be undone.", tx, Icon: cp.Blocked != null ? G.Ban : G.None));
            return new([$"COMBINE → {name} T{cp.ToTier}", $"{name} T{cp.FromTier} → T{cp.ToTier}", $"COMBINE → T{cp.ToTier}"], lines, "Combine");
        }
        if (w.PreviewFuse(p, s.CraftA, s.CraftB) is not FusePreview f) return new([""], lines);
        lines.Add(new($"Uses both weapons: {n} → {n - 1} slots", tx));
        lines.Add(new($"◎{Money(money)} → ◎{Money(f.CurrencyAfter)}", tx));
        lines.Add(new(f.Blocked is string no ? Cap(no) : "Can't be undone.", tx, Icon: f.Blocked != null ? G.Ban : G.None));
        return new(Title(f.ResultId, w.FusedLevel(w.WeaponAt(p, s.CraftA).Tier, w.WeaponAt(p, s.CraftB).Tier)), lines, "Fuse", true);
    }

    /// <summary>What the confirm leaves out: the result in words, its DPS, what it keeps and drops, the feed rule.</summary>
    private static void CraftFacts(World w, int p, int a, int b, bool fuse, List<Line> lines)
    {
        Color tx = Ui.Txt, t2 = Ui.Txt2;
        int n = w.WeaponCount(p), max = w.WeaponSlotCount(p);
        if (!fuse)
        {
            CombinePreview cp = w.PreviewCombine(p, a);
            lines.Add(new($"▲ Damage ×{cp.DamageRatio:0.##}", tx));
            lines.Add(new($"▲ Frees a slot: weapons {n}/{max} → {n - 1}/{max}", tx));
            lines.Add(new($"Sell value ◎{cp.SellBefore} → ◎{cp.SellAfter} · free", t2));
            return;
        }
        if (w.PreviewFuse(p, a, b) is not FusePreview f) return;
        WeaponDef res = w.Content.Weapon(f.ResultId);
        WeaponSlot sa = w.WeaponAt(p, a), sb = w.WeaponAt(p, b);
        int level = w.FusedLevel(sa.Tier, sb.Tier);
        lines.Add(new($"{Ui.ModeWord(res.Tags)} · {res.Display} E{level} · {TagWords(res.Tags)}", t2, Icon: Ui.ModeIcon(res.Tags)));
        if (res.Description.Length > 0) lines.Add(new(res.Description, tx));
        float dps = w.EstimateDps(p, f.ResultId, level);
        float parent = MathF.Max(w.EstimateDps(p, w.Content.WeaponList[sa.Weapon].Id, sa.Tier), w.EstimateDps(p, w.Content.WeaponList[sb.Weapon].Id, sb.Tier));
        lines.Add(new($"≈ {dps:0} DPS (est.) · ×{dps / MathF.Max(1f, parent):0.#} your stronger parent", tx));
        lines.Add(new($"Weapons {n}/{max} → {n - 1}/{max} · fee ◎{f.Fee}", tx));
        if (f.Links.Count > 0)
        {
            lines.Add(new("With your build", t2, Caps: true));
            foreach (BuildLink x in f.Links) lines.Add(new(x.Display, x.Applies ? tx : t2, Icon: x.Applies ? G.Check : G.Ban));
        }
        if (f.TagsDropped.Count > 0) lines.Add(new("Drops " + TagWords(f.TagsDropped), t2));
        lines.Add(new("Evolved weapons never fuse again; feed one a copy of a parent weapon to level it up.", t2));
    }
}
