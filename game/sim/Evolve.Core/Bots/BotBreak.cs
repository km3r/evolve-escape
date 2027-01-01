using System.Collections.Generic;
using System.Globalization;
using Evolve.Core.Content;
using Evolve.Core.Replay;
using Evolve.Core.Runs;
using Evolve.Core.Simulation;

namespace Evolve.Core.Bots;

/// <summary>
/// What bots do in a break (M2 Issue 16): simple, deterministic build-craft policies so headless runs play whole runs
/// and the balance tools get pick and buy rates. Order: fuse a known recipe, combine twins, buy weapons (twins first),
/// take picks, ready up. Actions go through the session, so bot breaks are recorded and replay like a human's.
/// </summary>
public static class BotBreak
{
    /// <summary>
    /// Act for every active slot in <paramref name="slotMask"/> that isn't ready yet; <paramref name="log"/> counts what was
    /// taken. <paramref name="policies"/> (index = slot, N1 Issue 14) chooses each slot's break policy; null = the
    /// <see cref="DefaultPolicy"/> everywhere (the original bot). First every slot answers requests addressed to it
    /// (ready slots too), then each slot that isn't ready takes its turn and readies unless its policy waits.
    /// <paramref name="skill"/> says how well a slot shops (<see cref="BotProfile.ShopSlips"/>); null = nobody slips.
    /// </summary>
    public static void Act(RunSession session, int slotMask = 0b1111, Dictionary<string, int>? log = null, IReadOnlyList<IBotPolicy>? policies = null,
        System.Func<int, BotProfile>? skill = null)
    {
        World w = session.World;
        if (!w.InBreak) return;
        IReadOnlyList<IBotPolicy> team = policies ?? DefaultTeam;
        for (int p = 0; p < SimConstants.MaxPlayers; p++)
        {
            if ((slotMask & (1 << p)) == 0 || !w.IsActive(p) || !team[p].Answers) continue;
            team[p].Answer(new BotTurn(session, p, team, log));
        }
        for (int p = 0; p < SimConstants.MaxPlayers; p++)
        {
            if ((slotMask & (1 << p)) == 0 || !w.IsActive(p) || w.IsReady(p)) continue;
            if (team[p].Act(new BotTurn(session, p, team, log) { Slips = skill?.Invoke(p).ShopSlips ?? 0f })) session.Act(new BreakCommand(p, "action/ready"));
        }
    }

    private static readonly IBotPolicy[] DefaultTeam = [.. System.Linq.Enumerable.Repeat(BotPolicies.Default, SimConstants.MaxPlayers)];

    /// <summary>
    /// Choice points (M3 Issue 17): every bot votes the same branch, rotating by seed and slot, so a sweep of seeds plays
    /// every branch (no ties, no grace). Deterministic from the setup; no sim randomness is used.
    /// </summary>
    internal static void Vote(RunSession s, int p, Dictionary<string, int>? log)
    {
        World w = s.World;
        int vs = w.VoteSlot;
        if (vs < 0 || w.VoteOf(p) != -1) return;
        IReadOnlyList<int> valid = w.ValidBranches(vs);
        int branch = valid[(int)((w.Setup.Seed + (ulong)vs) % (ulong)valid.Count)];
        if (s.Act(new BreakCommand(p, "action/vote", Index: branch)).Ok) Count(log, "vote:" + w.BranchAt(vs, branch).Wave);
    }

    private static void Count(Dictionary<string, int>? log, string key)
    {
        if (log != null) log[key] = log.GetValueOrDefault(key) + 1;
    }

    internal static void Fuse(RunSession s, int p, Dictionary<string, int>? log)
    {
        World w = s.World;
        for (int a = 0; a < w.WeaponCount(p); a++)
            for (int b = a + 1; b < w.WeaponCount(p); b++)
                if (w.RecipeFor(p, a, b) is RecipeDef r && s.Act(new BreakCommand(p, "action/fuse", b.ToString(CultureInfo.InvariantCulture), a)).Ok)
                {
                    Count(log, "fuse " + r.Result);
                    return;
                }
    }

    internal static void Combine(RunSession s, int p, Dictionary<string, int>? log)
    {
        World w = s.World;
        for (int guard = 0; guard < 8; guard++)
        {
            bool done = false;
            for (int i = 0; i < w.WeaponCount(p) && !done; i++)
                if (w.CombinePartner(p, i) > i && s.Act(new BreakCommand(p, "action/combine", Index: i)).Ok)
                {
                    Count(log, "combine " + w.WeaponId(p, i));
                    done = true;
                }
            if (!done) return;
        }
    }

    /// <summary>Buy weapons while there's room and money: a twin of an owned weapon first, else the cheapest.</summary>
    internal static void Shop(RunSession s, int p, Dictionary<string, int>? log)
    {
        World w = s.World;
        for (int guard = 0; guard < 8; guard++)
        {
            int best = -1, bestScore = int.MinValue;
            var offers = w.ShopOffers(p);
            for (int i = 0; i < offers.Length; i++)
            {
                if (offers[i] is not ShopOffer o || o.Price > w.Currency(p)) continue;
                if (o.Kind == ShopOfferKind.Weapon && w.WeaponCount(p) >= w.WeaponSlotCount(p) && !Owns(w, p, o.Id, o.Tier)) continue;
                int score = (o.Kind == ShopOfferKind.Weapon && Owns(w, p, o.Id, o.Tier) ? 1000 : 0) - o.Price + (o.Kind == ShopOfferKind.Weapon ? 50 : 0);
                if (score > bestScore) (best, bestScore) = (i, score);
            }
            if (best < 0) return;
            ShopOffer bought = offers[best]!.Value;
            if (!s.Act(new BreakCommand(p, "action/buy", Index: best)).Ok) return;
            Count(log, "buy " + bought.Id);
        }
    }

    private static bool Owns(World w, int p, string id, int tier)
    {
        for (int i = 0; i < w.WeaponCount(p); i++)
            if (w.WeaponId(p, i) == id && w.WeaponAt(p, i).Tier == tier) return true;
        return false;
    }

    /// <summary>Take every pick: stat cards by preference; mutations favouring strains already held (sets), implants into free slots.</summary>
    internal static void Picks(RunSession s, int p, Dictionary<string, int>? log)
    {
        World w = s.World;
        for (int guard = 0; guard < 64 && w.CurrentOffer(p) is PickOffer offer && offer.Cards.Count > 0; guard++)
        {
            int pick = 0, bestScore = int.MinValue;
            for (int i = 0; i < offer.Cards.Count; i++)
            {
                int score = PickScore(w, p, offer, i);
                if (score > bestScore) (pick, bestScore) = (i, score);
            }
            string id = offer.Cards[pick].Id;
            string? target = offer.Kind == PickKind.Mutation && w.ReplacedBy(p, id) != null ? "replace" : null;
            if (!s.Act(new BreakCommand(p, "action/pick", target, pick)).Ok) return;
            Count(log, (offer.Kind switch { PickKind.Stat => "stat ", PickKind.Item => "item ", _ => "mutation " }) + id);
        }
    }

    /// <summary>The original bot's score for pick card <paramref name="i"/> (the highest is taken).</summary>
    internal static int PickScore(World w, int p, PickOffer offer, int i)
    {
        PickCard c = offer.Cards[i];
        if (offer.Kind == PickKind.Stat)
        {
            int rank = System.Array.IndexOf(w.Content.StatPicks.BotPreference, c.Id); // data: stat-picks.json
            return (rank < 0 ? 0 : 100 - rank * 10) + c.Tier * 30;
        }
        if (offer.Kind == PickKind.Item) return -i; // the Bonus item pick (M3): the first card
        MutationDef m = w.Content.Mutation(c.Id);
        return w.StrainCount(p, m.Strain) * 10 + (w.ReplacedBy(p, c.Id) == null ? 5 : -50);
    }
}
