using System;
using System.Collections.Generic;
using Evolve.Core.Content;

namespace Evolve.Core.Simulation;

/// <summary>
/// Combo themes (<c>registries/links.json</c>): what goes with what, for the offer nudge (<see cref="ShopNudgeDef"/>) and
/// the "combo with your …" mark on cards. Nothing here changes what an item does.
/// </summary>
public sealed partial class World
{
    private static bool InLink(LinkDef link, ItemDef item) => Array.IndexOf(item.Links, link.Id) >= 0;
    private static bool InLink(LinkDef link, MutationDef m) => link.Implants && m.Kind == MutationKind.Implant || Array.IndexOf(link.Mutations, m.Id) >= 0;

    /// <summary>The player's different items in a theme, except <paramref name="but"/>.</summary>
    private List<string> LinkedItems(int slot, LinkDef link, string? but)
    {
        var found = new List<string>();
        foreach (string id in _ownedItems[slot])
            if (id != but && !found.Contains(id) && InLink(link, _content.Item(id))) found.Add(id);
        return found;
    }

    private List<string> LinkedMutations(int slot, LinkDef link)
    {
        var found = new List<string>();
        foreach (string id in _mutations[slot])
            if (!found.Contains(id) && InLink(link, _content.Mutation(id))) found.Add(id);
        return found;
    }

    private float LinkedWeapons(int slot, LinkDef link, float each)
    {
        int n = 0;
        foreach (WeaponSlot w in _loadout[slot])
            if (Array.Exists(link.WeaponTags, t => Array.IndexOf(EffectiveTags(slot, w.Weapon), t) >= 0)) n++;
        return each * Math.Min(n, 2);
    }

    /// <summary>Pieces of one theme the player holds: items and mutations (the lab's combo count).</summary>
    public int LinkPieces(int slot, string link)
    {
        foreach (LinkDef l in _content.Links)
            if (l.Id == link) return LinkedItems(slot, l, null) is { Count: > 0 } items ? items.Count + LinkedMutations(slot, l).Count : 0;
        return 0;
    }

    private static float Nudge(ShopNudgeDef n, float pieces, float share) => 1f + n.PerPiece * share * MathF.Min(n.MaxPieces, pieces);

    /// <summary>How much likelier an item card is for what the player owns: its best theme counts (1 = no nudge).</summary>
    internal float ItemNudge(int slot, ItemDef item)
    {
        if (ShopRules.Nudge is not ShopNudgeDef n || n.PerPiece <= 0f || item.Links.Length == 0) return 1f;
        float best = 0f;
        foreach (LinkDef l in _content.Links)
            if (InLink(l, item)) best = MathF.Max(best, LinkedItems(slot, l, item.Id).Count + LinkedMutations(slot, l).Count + LinkedWeapons(slot, l, n.WeaponPiece));
        return Nudge(n, best, 1f);
    }

    /// <summary>A weapon card's nudge from the items the player owns.</summary>
    internal float WeaponNudge(int slot, WeaponDef weapon)
    {
        if (ShopRules.Nudge is not ShopNudgeDef n || n.PerPiece * n.WeaponCards <= 0f) return 1f;
        float best = 0f;
        foreach (LinkDef l in _content.Links)
            if (Array.Exists(l.WeaponTags, t => Array.IndexOf(weapon.Tags, t) >= 0)) best = MathF.Max(best, LinkedItems(slot, l, null).Count);
        return Nudge(n, best, n.WeaponCards);
    }

    /// <summary>A mutation offer's nudge from the items the player owns.</summary>
    internal float MutationNudge(int slot, MutationDef m)
    {
        if (ShopRules.Nudge is not ShopNudgeDef n || n.PerPiece * n.MutationCards <= 0f) return 1f;
        float best = 0f;
        foreach (LinkDef l in _content.Links)
            if (InLink(l, m)) best = MathF.Max(best, LinkedItems(slot, l, null).Count);
        return Nudge(n, best, n.MutationCards);
    }

    /// <summary>The "combo with your …" mark of an item card: owned items first, then mutations. Empty when nothing matches.</summary>
    private List<Pairing> Combos(int slot, ItemDef item)
    {
        var names = new List<string>();
        void Add(string display) { if (!names.Contains(display)) names.Add(display); }
        foreach (LinkDef l in _content.Links)
            if (InLink(l, item)) foreach (string id in LinkedItems(slot, l, item.Id)) Add(_content.Item(id).Display);
        foreach (LinkDef l in _content.Links)
            if (InLink(l, item)) foreach (string id in LinkedMutations(slot, l)) Add(_content.Mutation(id).Display);
        return ComboMark(names);
    }

    /// <summary>The same for a mutation card, from owned items.</summary>
    private List<Pairing> Combos(int slot, MutationDef m)
    {
        var names = new List<string>();
        foreach (LinkDef l in _content.Links)
            if (InLink(l, m))
                foreach (string id in LinkedItems(slot, l, null))
                    if (!names.Contains(_content.Item(id).Display)) names.Add(_content.Item(id).Display);
        return ComboMark(names);
    }

    private static List<Pairing> ComboMark(List<string> names) => names.Count == 0 ? []
        : [new Pairing(PairingKind.Combo, names.Count <= 2 ? string.Join(" and ", names) : $"{names[0]} and {names.Count - 1} more", Count: names.Count)];

    /// <summary>Tests: put an item pick in front of a player.</summary>
    internal void OfferItemsForTest(int slot, params string[] items) =>
        _offer[slot] = new PickOffer(PickKind.Item, 0, Array.ConvertAll(items, id => new PickCard(id, 1, 0f, ModifierOp.Flat)));
}
