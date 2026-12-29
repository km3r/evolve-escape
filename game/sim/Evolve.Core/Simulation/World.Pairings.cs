using System;
using System.Collections.Generic;
using System.Linq;
using Evolve.Core.Content;

namespace Evolve.Core.Simulation;

/// <summary>How a card pairs with what the player (or a teammate) already owns (ui-ux §21, F14).</summary>
public enum PairingKind
{
    /// <summary>A weapon card that fuses with a held weapon (a recipe partner).</summary>
    Fuse,
    /// <summary>A weapon card that is a held weapon at the same tier (combine).</summary>
    Twin,
    /// <summary>A weapon card that feeds a held Evolved weapon.</summary>
    Feed,
    /// <summary>A weapon card one of the player's mutations, items or set bonuses boosts (a matching filter).</summary>
    BoostedBy,
    /// <summary>An item, mutation or stat card aimed at some weapons: <see cref="Pairing.Count"/> of the player's <see cref="Pairing.Of"/> weapons get it.</summary>
    Fits,
    /// <summary>An item or mutation card that shares a combo theme with what the player owns (<c>registries/links.json</c>).</summary>
    Combo,
    /// <summary>The same, when none of the player's weapons get it (a warning, never hidden).</summary>
    FitsNone,
    /// <summary>A mutation card's strain: <see cref="Pairing.Count"/> = owned after taking it, <see cref="Pairing.Of"/> = the next set size.</summary>
    Strain,
    /// <summary>A mutation card that completes a set bonus (<see cref="Pairing.Count"/> = the set size).</summary>
    SetBonus,
    /// <summary>The card's element reacts with one already in the loadout (<see cref="Pairing.Icon"/> = the reaction ID, <see cref="Pairing.Detail"/> = the weapon).</summary>
    Reaction,
}

/// <summary>
/// One pairing mark. <see cref="Name"/> is the other side in words (a weapon, mutation, item, reaction or the reason a
/// card fits nothing); <see cref="Icon"/> / <see cref="Icon2"/> are icon keys the client resolves from the registries:
/// a tag (<c>strain:cryo</c>, <c>element:shock</c>, <c>mutation:serum</c>) or <c>item</c> / <c>set</c>.
/// </summary>
public readonly record struct Pairing(PairingKind Kind, string Name, string? Icon = null, string? Icon2 = null, int Count = 0, int Of = 0, int Owner = -1, string? Detail = null);

public sealed partial class World
{
    /// <summary>The pairing marks of shop card <paramref name="index"/> for this player (empty for a sold card).</summary>
    public IReadOnlyList<Pairing> ShopPairings(int slot, int index)
    {
        if (index < 0 || index >= OfferCount || _shop[slot][index] is not ShopOffer o) return [];
        if (o.Kind == ShopOfferKind.Item)
        {
            ItemDef it = _content.Item(o.Id);
            return [.. Combos(slot, it), .. Fits(slot, it.Modifiers, it.Effects, null)];
        }
        var list = new List<Pairing>();
        int weapon = _content.WeaponIndex(o.Id);
        WeaponDef wd = _content.WeaponList[weapon];
        // Fusion first: the strongest pairing a weapon card can have.
        if (ShopFusePartner(slot, index) is int fuse && fuse >= 0)
            list.Add(new Pairing(PairingKind.Fuse, _content.WeaponList[_loadout[slot][fuse].Weapon].Display, Owner: slot));
        else
            foreach (RecipeDef r in _content.RecipeList)
            {
                int at = Array.IndexOf(r.Parents, o.Id);
                if (at < 0 || !RecipeAvailable(r)) continue;
                int held = HeldIndex(slot, r.Parents[1 - at]);
                if (held >= 0)
                {
                    list.Add(new Pairing(PairingKind.Fuse, _content.WeaponList[_loadout[slot][held].Weapon].Display, Owner: slot));
                    break;
                }
            }
        if (FeedTargetFor(slot, weapon) is int feed && feed >= 0)
            list.Add(new Pairing(PairingKind.Feed, _content.WeaponList[_loadout[slot][feed].Weapon].Display, Count: _loadout[slot][feed].Tier, Owner: slot));
        for (int i = 0; i < _loadout[slot].Count; i++)
            if (_loadout[slot][i].Weapon == weapon && _loadout[slot][i].Tier == o.Tier && !IsEvolved(weapon))
            {
                list.Add(new Pairing(PairingKind.Twin, wd.Display, Count: o.Tier, Owner: slot));
                break;
            }
        string[] tags = EffectiveTags(slot, weapon);
        foreach (BuildLink l in BuildLinks(slot, tags))
        {
            if (!l.Applies) continue;
            list.Add(l.Source switch
            {
                "mutation" => MutationByDisplay(l.Display) is MutationDef md
                    ? new Pairing(PairingKind.BoostedBy, l.Display, md.Strain, KindTag(md))
                    : new Pairing(PairingKind.BoostedBy, l.Display),
                "set" => new Pairing(PairingKind.BoostedBy, l.Display, StrainTagByDisplay(l.Display), "set"),
                _ => new Pairing(PairingKind.BoostedBy, l.Display, "item"),
            });
        }
        if (WeaponElement(slot, weapon) is ElementDef e) list.AddRange(Reactions(slot, e.Tag, exceptWeapon: -1));
        return list;
    }

    /// <summary>The pairing marks of card <paramref name="index"/> of the player's current level-up offer.</summary>
    public IReadOnlyList<Pairing> PickPairings(int slot, int index)
    {
        if (_offer[slot] is not PickOffer offer || index < 0 || index >= offer.Cards.Count) return [];
        PickCard card = offer.Cards[index];
        if (offer.Kind == PickKind.Stat)
            return Fits(slot, [new ModifierDef { Stat = card.Id, Op = card.Op, Value = card.Value }], [], null);
        if (offer.Kind == PickKind.Item)
        {
            ItemDef it = _content.Item(card.Id);
            return [.. Combos(slot, it), .. Fits(slot, it.Modifiers, it.Effects, null)];
        }
        MutationDef m = _content.Mutation(card.Id);
        var list = new List<Pairing>();
        if (_content.StrainForTag(m.Strain) is StrainDef strain)
        {
            string? old = TakesOut(slot, m);
            int now = StrainCount(slot, m.Strain);
            int next = now + 1 - (old != null && _content.Mutation(old).Strain == m.Strain ? 1 : 0);
            SetBonusDef? target = strain.Sets.OrderBy(s => s.Count).FirstOrDefault(s => s.Count >= next) ?? strain.Sets.OrderBy(s => s.Count).LastOrDefault();
            list.Add(new Pairing(PairingKind.Strain, strain.Display, strain.Tag, Count: next, Of: target?.Count ?? next));
            foreach (SetBonusDef set in strain.Sets.OrderBy(s => s.Count))
                if (now < set.Count && next >= set.Count)
                    list.Add(new Pairing(PairingKind.SetBonus, strain.Display, strain.Tag, "set", Count: set.Count, Detail: set.Description));
        }
        list.AddRange(Combos(slot, m));
        // Small drones are not weapons: "fits none of your weapons" would be wrong for a card that helps them (Royal Serum).
        List<Pairing> fits = Fits(slot, m.Modifiers, m.Effects, m.Fill?.Filter);
        if (!(fits.Count > 0 && fits[0].Kind == PairingKind.FitsNone && m.Needs.Length > 0 && m.Needs.All(n => DronesMeet(slot, n)))) list.AddRange(fits);
        if (m.Fill != null) list.AddRange(Reactions(slot, m.Fill.Element, exceptWeapon: -1));
        return list;
    }

    /// <summary>
    /// "Fits N of your weapons": for a card aimed at some weapons (a tag filter, a family stat, a source filter or a fill),
    /// how many of the player's weapons get it. Empty for an unfiltered card (it fits everything: no mark) or no weapons.
    /// </summary>
    internal List<Pairing> Fits(int slot, ModifierDef[] mods, EffectDef[] effects, TagFilterDef? fill)
    {
        var names = new List<string>();
        string reason = "";
        bool filtered = false;
        foreach (WeaponSlot ws in _loadout[slot])
        {
            if (Link(mods, effects, fill, EffectiveTags(slot, ws.Weapon)) is not (bool applies, string why)) return [];
            filtered = true;
            if (applies) names.Add(_content.WeaponList[ws.Weapon].Display);
            else reason = why;
        }
        if (!filtered) return [];
        return names.Count > 0
            ? [new Pairing(PairingKind.Fits, string.Join(", ", names), Count: names.Count, Of: _loadout[slot].Count)]
            : [new Pairing(PairingKind.FitsNone, reason, Count: 0, Of: _loadout[slot].Count)];
    }

    /// <summary>
    /// Reactions between <paramref name="elementTag"/> and the elements of the player's own weapons (ui-ux §21.4: each
    /// panel shows its own build; teammates' weapons are a TBD there, so <see cref="Pairing.Owner"/> is always the player).
    /// </summary>
    private List<Pairing> Reactions(int slot, string elementTag, int exceptWeapon)
    {
        var list = new List<Pairing>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        {
            int p = slot;
            for (int i = 0; i < _loadout[p].Count; i++)
            {
                if (p == slot && i == exceptWeapon) continue;
                if (WeaponElement(p, _loadout[p][i].Weapon) is not ElementDef other || other.Tag == elementTag) continue;
                foreach (ReactionDef r in _content.Reactions)
                {
                    if (Array.IndexOf(r.Elements, elementTag) < 0 || Array.IndexOf(r.Elements, other.Tag) < 0 || !seen.Add(r.Id)) continue;
                    list.Add(new Pairing(PairingKind.Reaction, r.Display, r.Id, other.Tag, Owner: p, Detail: _content.WeaponList[_loadout[p][i].Weapon].Display));
                }
            }
        }
        return list;
    }

    private int HeldIndex(int slot, string weaponId)
    {
        for (int i = 0; i < _loadout[slot].Count; i++)
            if (_content.WeaponList[_loadout[slot][i].Weapon].Id == weaponId) return i;
        return -1;
    }

    private MutationDef? MutationByDisplay(string display)
    {
        foreach (MutationDef m in _content.MutationList)
            if (m.Display == display) return m;
        return null;
    }

    /// <summary>The mutation's kind as its <c>mutation:</c> tag (the tag namespace mirrors <see cref="MutationKind"/>).</summary>
    private static string KindTag(MutationDef m) => "mutation:" + m.Kind.ToString().ToLowerInvariant();

    private string? StrainTagByDisplay(string setDisplay)
    {
        foreach (StrainDef s in _content.StrainList)
            if (setDisplay.StartsWith(s.Display + " ", StringComparison.Ordinal)) return s.Tag;
        return null;
    }
}
