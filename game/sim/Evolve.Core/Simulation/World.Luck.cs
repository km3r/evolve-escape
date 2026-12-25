using System;
using Evolve.Core.Content;

namespace Evolve.Core.Simulation;

/// <summary>
/// Luck (BUG-0015; economy-m2.md §2, §8): better rolls for the player who has it. It moves tier odds up in stat cards and
/// shop weapons, makes rarer items likelier and their kills drop heals more often. Without Luck every roll is untouched.
/// </summary>
public sealed partial class World
{
    /// <summary>A player's Luck.</summary>
    public float Luck(int slot) => RoleStat(slot, StatRole.Luck);

    /// <summary>
    /// Tier weights with <paramref name="share"/> of the total moved from the lowest tier on offer to the higher ones, split
    /// by their own weights; a negative share moves them down. A tier that can't roll yet stays that way.
    /// </summary>
    internal static int[] LuckyOdds(int[] odds, float share)
    {
        int low = Array.FindIndex(odds, w => w > 0);
        if (share == 0f || low < 0) return odds;
        float total = 0f, high = 0f;
        for (int i = 0; i < odds.Length; i++)
        {
            total += odds[i];
            if (i > low) high += odds[i];
        }
        if (high <= 0f) return odds;
        float moved = Math.Clamp(share * total, -high, odds[low]);
        const float Fine = 1000f; // whole numbers, fine enough for a fraction of a percent
        var lucky = new int[odds.Length];
        for (int i = low; i < odds.Length; i++)
            lucky[i] = (int)MathF.Round(Fine * (i == low ? odds[i] - moved : odds[i] * (1f + moved / high)));
        return lucky;
    }

    /// <summary>The wave's weapon tier odds for this player.</summary>
    private int[] LuckyTiers(int slot, int[] odds) => ShopRules.Luck is ShopLuckDef l ? LuckyOdds(odds, l.TierPerPoint * Luck(slot)) : odds;

    /// <summary>How much likelier Luck makes an item of this rarity (1 = no change).</summary>
    internal float RarityLuck(int slot, ItemDef item) =>
        ShopRules.Luck is ShopLuckDef l && item.Rarity > 1 ? MathF.Max(0.1f, 1f + l.RarityPerPoint * Luck(slot) * (item.Rarity - 1)) : 1f;
}
