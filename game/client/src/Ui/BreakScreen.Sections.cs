using System;
using System.Collections.Generic;
using System.Linq;
using Evolve.Client.Ui.Kit;
using Evolve.Core.Content;
using Evolve.Core.Simulation;
using Evolve.Core.Stats;
using Godot;
using static Evolve.Client.Ui.Kit.Kit;

namespace Evolve.Client.Ui;

/// <summary>
/// The break's section bodies (mockups.md S.4): the focus grid, words the sections share, and the READY checklist. One question per screen and
/// each fact once; what a card leaves out is in its Details (Y) or the Breakdown (View). BUILD is in BreakScreen.Build.cs, PICKS, SHOP and TRADE in their own files.
/// </summary>
public sealed partial class BreakScreen
{
    // ================================================================== the focus grid

    private List<Item> Items(World w, int p, int section, Lay l)
    {
        var items = new List<Item>();
        Rect2 sec = l.Section;
        switch (section)
        {
            case 0:
                if (w.CurrentOffer(p) is PickOffer offer) PickPageItems(items, w, p, l, offer);
                break;
            case 1: ShopPageItems(items, w, p, l); break;
            case 2: BuildItems(items, w, p, l); break;
            case ReadySection:
            {
                items.Add(new Item(Kind.Ready, 0, 0, 0, l.Ready));
                float y = sec.Position.Y + ReadyTop(w, l), rh = CheckH(l);
                List<Check> checks = Checks(w, p);
                for (int i = 0; i < checks.Count; i++) items.Add(new Item(Kind.Check, i, i + 1, 0, new Rect2(sec.Position.X, y + i * (rh + (l.Large ? S2 : S1)), sec.Size.X, rh)));
                break;
            }
            case TradeSection: TradeItems(items, w, p, l); break;
        }
        return items;
    }

    /// <summary>"↻ Reroll ◎4" (the glyph and the price at 3–4P). The next price shows after you reroll.</summary>
    private static string RerollText(Lay l, int cost) => l.Small ? $"↻ ◎{cost}" : $"↻ Reroll ◎{cost}";

    private static bool On(Item? cur, Item it) => cur is Item f && f.Kind == it.Kind && f.Index == it.Index;

    // ================================================================== shared pieces

    private static string[] Sentences(string s) => [.. s.Split(". ", StringSplitOptions.RemoveEmptyEntries).Select(x => x.TrimEnd('.').Trim()).Where(x => x.Length > 0)];

    /// <summary>The whole text, or as many of its first sentences as fit (Details has it all); never cut inside one.</summary>
    private static Ui.Block SentenceBlock(string text, int size, float width, float h)
    {
        Ui.Block b = Ui.Layout(text, size, width, h);
        string[] parts = Sentences(text);
        for (int k = parts.Length - 1; k >= 1 && !b.Fits; k--) b = Ui.Layout(string.Join(". ", parts.Take(k)) + ".", size, width, h);
        return b;
    }

    // ================================================================== PICKS

    /// <summary>What a mutation on offer does with what you hold: pairings (its strain and sets have their own lines), then the weapons it changes.</summary>
    private static IEnumerable<string> BuildWords(World w, int p, int index)
    {
        MutationDef m = w.Content.Mutation(w.CurrentOffer(p)!.Cards[index].Id);
        return [.. Ui.Ranked(w.PickPairings(p, index)).Where(x => x.Kind is not PairingKind.Strain and not PairingKind.SetBonus).Select(Ui.PairWords), .. AffectedWeapons(w, p, m.Modifiers, m.Fill?.Element, m.Fill?.Filter)];
    }

    /// <summary>A mutation's strain: how many you have before and after picking it, then what each set gives.</summary>
    private static IEnumerable<Line> StrainLines(World w, int p, MutationDef m)
    {
        if (w.Content.StrainForTag(m.Strain) is not StrainDef st) yield break;
        int now = w.StrainCount(p, m.Strain), next = now + 1 - (w.ReplacedBy(p, m.Id) is string old && w.Content.Mutation(old).Strain == m.Strain ? 1 : 0);
        yield return new($"{st.Display} strain {now} → {next}", Ui.Txt, Bold: true, Tag: st.Tag);
        foreach (SetBonusDef set in st.Sets.OrderBy(x => x.Count))
            yield return new($"{set.Count}-set{SetState(set.Count, now, next)}: {set.Description}", next >= set.Count ? Ui.Txt : Ui.Txt2, Icon: G.Star, IconColor: next >= set.Count ? Ui.StrainColor(st.Tag) : Ui.Off);
    }

    /// <summary>What a stat does, in a sentence (stats.json).</summary>
    private static string StatWords(World w, string id) => w.Content.Stats.Contains(id) ? w.Content.Stats.Get(id).Text : "";

    // ================================================================== SHOP

    /// <summary>What a weapon does; one with no text of its own: how it reaches, how it's delivered, how fast.</summary>
    private static string WeaponWords(World w, WeaponDef wd)
    {
        return wd.Description.Length > 0 ? wd.Description : Ui.WeaponStats(w.Content, wd);
    }

    /// <summary>What buying the weapon changes: "≈ 22 → 33 DPS (est.)" when it goes into one you hold, else beside your best of its kind. Longest first.</summary>
    private static string[] WeaponChange(World w, int p, ShopOffer o, int index)
    {
        WeaponPreview pv = w.PreviewWeapon(p, o.Id, o.Tier);
        if (pv.CannotHold is string no) return [Cap(no)];
        if (pv.TwinIndex >= 0 && Combines(w, p, o, pv)) return [$"≈ {pv.Dps:0} → {w.PreviewWeapon(p, o.Id, o.Tier + 1).Dps:0} DPS (est.)"];
        if (w.ShopFusePartner(p, index) is int held && held >= 0)
        {
            WeaponSlot h = w.WeaponAt(p, held);
            WeaponDef hd = w.Content.WeaponList[h.Weapon];
            if (w.RecipeFor(o.Id, hd.Id) is RecipeDef rec)
                return [$"≈ {w.PreviewWeapon(p, hd.Id, h.Tier, held).Dps:0} → {w.PreviewWeapon(p, rec.Result, w.FusedLevel(o.Tier, h.Tier)).Dps:0} DPS (est.)"];
        }
        if (w.FeedTargetFor(p, w.Content.WeaponIndex(o.Id)) is int fe && fe >= 0)
        {
            WeaponSlot e = w.WeaponAt(p, fe);
            return [FeedWords(w, e, o.Tier)];
        }
        string mine = $"≈ {pv.Dps:0} DPS (est.)";
        return pv.BestSameMode.Length > 0 ? [$"≈ {pv.Dps:0} DPS · your {pv.BestSameMode} ≈ {pv.BestSameModeDps:0} (est.)", mine] : [mine];
    }

    /// <summary>"Minigun E1 → E2", or how far feeding gets it: "Minigun E1 · 2 of 3 to E2".</summary>
    private static string FeedWords(World w, WeaponSlot evolved, int copyTier)
    {
        string name = w.Content.WeaponList[evolved.Weapon].ShortDisplay;
        int points = evolved.EvolvedPoints + w.FeedPoints(copyTier), after = w.EvolvedLevelFor(points);
        return after > evolved.Tier ? $"{name} E{evolved.Tier} → E{after}" : $"{name} E{evolved.Tier} · {points} of {w.NextLevelPoints(evolved.Tier + 1)} to E{evolved.Tier + 1}";
    }

    /// <summary>Whether the offer's twin can still go up a tier.</summary>
    private static bool Combines(World w, int p, ShopOffer o, WeaponPreview pv) => pv.TwinIndex >= 0 && w.PreviewCombine(p, pv.TwinIndex) is var cp && cp.ToTier > cp.FromTier;

    /// <summary>Owned weapons a focused offer combines with, fuses with or feeds (outlined under the shop).</summary>
    private static HashSet<int> OutlineFor(World w, int p, Item? cur)
    {
        var set = new HashSet<int>();
        if (cur is not { Kind: Kind.ShopCard } c || w.ShopOffers(p)[c.Index] is not ShopOffer { Kind: ShopOfferKind.Weapon } o) return set;
        WeaponPreview pv = w.PreviewWeapon(p, o.Id, o.Tier);
        if (Combines(w, p, o, pv)) set.Add(pv.TwinIndex);
        foreach (FusionPartner fp in pv.Partners) if (fp.OwnedIndex >= 0) set.Add(fp.OwnedIndex);
        if (w.FeedTargetFor(p, w.Content.WeaponIndex(o.Id)) is int fe && fe >= 0) set.Add(fe);
        return set;
    }

    // ================================================================== READY

    /// <summary>A checklist row: what you might have forgotten and the section that fixes it (−1 = the vote).</summary>
    private readonly record struct Check(string Text, string To, int Section);

    private const int VoteCheck = -1;

    /// <summary>Where the checklist starts: at 1P under the title and the next wave's card.</summary>
    private static float ReadyTop(World w, Lay l) => !l.Large ? 0 : 60 + (NextWaveKnown(w) ? NextCardH + S4 : 0);

    private static float NextCardH => 120 + 2 * S5;

    /// <summary>The next wave is settled: not past the end, and not still a vote.</summary>
    private static bool NextWaveKnown(World w) => w.Run is RunView run && w.NextSlot < run.WaveCount && w.VoteSlot < 0 && !w.SlotAt(w.NextSlot).IsChoice;

    private static float CheckH(Lay l) => l.Large ? MathF.Max(44, Line(TLabel) + 12) : MathF.Max(36, Line(TLabel) + 6);

    /// <summary>The warnings: money that would buy a card on offer, picks waiting, requests waiting on you, and a vote not cast (or yours, to change).</summary>
    private static List<Check> Checks(World w, int p)
    {
        var list = new List<Check>();
        int money = w.Currency(p), picks = w.CurrentOffer(p) != null ? Math.Max(1, w.PendingPicks(p).Count) : w.PendingPicks(p).Count;
        if (SectionEnabled(w, p, 1))
            foreach (ShopOffer? o in w.ShopOffers(p))
                if (o is ShopOffer x && x.Price <= money) { list.Add(new Check($"◎ {Money(money)} unspent", "SHOP", 1)); break; }
        if (picks > 0) list.Add(new Check(picks == 1 ? "⇧ 1 pick waiting" : $"⇧ {picks} picks waiting", "PICKS", 0));
        if (w.ExchangeOpen && Incoming(w, p) is int inbox && inbox > 0) list.Add(new Check(inbox == 1 ? "1 request waiting on you" : $"{inbox} requests waiting on you", "TRADE", TradeSection));
        if (w.VoteSlot >= 0)
        {
            bool solo = w.Setup.PlayerCount == 1;
            if (w.VoteOf(p) is int v && v >= 0)
            {
                WaveTypeDef t = w.Content.Wave(w.BranchAt(w.VoteSlot, v).Wave).Type;
                list.Add(new Check($"Your vote: {t.Icon} {t.Display.ToUpperInvariant()}", solo ? "CHANGE" : "CLEAR", VoteCheck));
            }
            else list.Add(solo ? new Check($"No vote · plays {DefaultName(w)}", "VOTE", VoteCheck) : new Check("No vote yet · you'll get a last call", "", VoteCheck));
        }
        return list;
    }

    /// <summary>The checklist under the header's READY (C2 (b)): each warning jumps to the tab that fixes it.</summary>
    private static void DrawReady(CanvasItem c, World w, int p, Lay l, List<Item> items, Item? cur)
    {
        Rect2 s = l.Section;
        float y = s.Position.Y;
        if (l.Large) // at 2P+ the shared strip has it
        {
            bool known = NextWaveKnown(w);
            Ui.TextMid(c, s.Position, 44, known ? "NEXT WAVE" : NextLine(w), TTitle, Ui.Txt, Ui.Bold, s.Size.X);
            if (known) NextWaveCard(c, w, new Rect2(s.Position + new Vector2(0, 60), new Vector2(s.Size.X, NextCardH)));
            y += ReadyTop(w, l);
        }
        List<Check> checks = Checks(w, p);
        foreach (Item it in items)
        {
            if (it.Kind != Kind.Check) continue;
            Check k = checks[it.Index];
            ListRow(c, it.Rect, k.Text, k.To.Length > 0 ? "→ " + k.To : "", On(cur, it));
        }
        if (checks.Count == 0) Ui.Text(c, new Vector2(s.Position.X, y), "Nothing left to do.", TBody, Ui.Txt2, null, s.Size.X);
    }

    /// <summary>1P: the wave that comes next, as its vote card shows it.</summary>
    private static void NextWaveCard(CanvasItem c, World w, Rect2 r)
    {
        CompiledWave next = w.Content.Wave(w.WaveIdAt(w.NextSlot));
        const float side = 120;
        Ui.Box(c, r, Ui.Card, Ui.CardLine, Hair, RMd);
        Ui.Draw(c, Theme.Glyphs.Symbol(next.Type.Icon), r.Position + new Vector2(S5, S5), side, Ui.Txt);
        float x = r.Position.X + S5 + side + S5, wid = r.End.X - S5 - x;
        bool boss = w.SlotAt(w.NextSlot).Role != null;
        string goal = next.Def.HudGoal ?? next.Type.HudGoal ?? "", prize = ObjectiveHud.RewardAtStake(w, w.NextSlot) is string rw ? $"Win it, get {rw}" : "";
        Ui.Block say = Ui.Layout(goal, TBody, wid, Line(TBody) * 2 + 1, null, 2);
        float y = r.Position.Y + (r.Size.Y - Line(TNum) - S1 - say.Height - (prize.Length > 0 ? S2 + Line(TBody) : 0)) / 2;
        Ui.Text(c, new Vector2(x, y), $"{ObjectiveHud.SlotLabel(w, w.NextSlot)} · {(boss ? next.Def.Display : next.Type.Display)}".ToUpperInvariant(), TNum, Ui.Txt, Ui.Bold, wid);
        y += Line(TNum) + S1;
        y += Ui.Draw(c, new Vector2(x, y), say, Ui.Txt, wid) + S2;
        if (prize.Length > 0) Ui.Text(c, new Vector2(x, y), prize, TBody, Ui.Txt2, null, wid);
    }
}
