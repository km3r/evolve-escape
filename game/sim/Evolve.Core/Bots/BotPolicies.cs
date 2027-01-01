using System;
using System.Collections.Generic;
using System.Linq;
using Evolve.Core.Content;
using Evolve.Core.Replay;
using Evolve.Core.Runs;
using Evolve.Core.Simulation;

namespace Evolve.Core.Bots;

/// <summary>
/// How a bot plays a break (N1 Issue 14): buying, picking, rerolling, selling, locking, revive charges and trades.
/// Policies are plug-ins registered by ID in <see cref="BotPolicies"/> (CLAUDE.md rule 9), chosen per player slot.
/// Contract: deterministic (a pure function of the world, the seed and the slot; draws are hashes, never a sim RNG
/// stream), and every command goes through <see cref="RunSession.Act"/> so bot breaks are recorded and replay.
/// Test tooling, not game content (like <see cref="BotProfile"/>).
/// </summary>
public interface IBotPolicy
{
    /// <summary>Kebab-case ID (<c>default</c>, <c>greedy-dps</c>…).</summary>
    string Id { get; }

    /// <summary>True if the policy answers teammates' requests (gifts, passes, pools, charge buys) in <see cref="Answer"/>,
    /// so other bots may send it some.</summary>
    bool Answers { get; }

    /// <summary>Answer requests addressed to this slot. Runs every tick of a break, for ready slots too.</summary>
    void Answer(BotTurn turn);

    /// <summary>The slot's turn while it isn't ready. Return true to ready up now (false waits a tick, e.g. for a reply).</summary>
    bool Act(BotTurn turn);
}

/// <summary>One slot's view of the break for a policy: the session, the team's policies, the choice log and draws.</summary>
public sealed class BotTurn(RunSession session, int slot, IReadOnlyList<IBotPolicy> team, Dictionary<string, int>? log)
{
    private int _draws;

    public RunSession Session { get; } = session;
    public World World => Session.World;
    public int Slot { get; } = slot;
    /// <summary>The policy of every slot (index = slot).</summary>
    public IReadOnlyList<IBotPolicy> Team { get; } = team;
    public Dictionary<string, int>? Log { get; } = log;
    /// <summary>Share of this slot's shop and pick decisions made at random (<see cref="BotProfile.ShopSlips"/>).</summary>
    public float Slips { get; init; }

    /// <summary>Is this decision one of the random ones? One draw per decision, and none at all for a bot that never slips.</summary>
    public bool SlipsNow() => Slips > 0f && Draw(0x511F) < Slips;

    /// <summary>Send a command; count it under <paramref name="logKey"/> when done, under <c>rejected &lt;action&gt;</c> when not.</summary>
    public bool Do(BreakCommand command, string? logKey)
    {
        ActionResult r = Session.Act(command);
        Count(r.Ok ? logKey : "rejected " + command.Action);
        return r.Ok;
    }

    public void Count(string? key)
    {
        if (Log != null && key != null) Log[key] = Log.GetValueOrDefault(key) + 1;
    }

    /// <summary>A uniform draw in [0, 1): a hash of (seed, slot, salt, tick, draw counter), so no sim RNG stream moves.</summary>
    public float Draw(ulong salt) => BotProfile.Draw(World.Setup.Seed, Slot, salt, World.Tick * 1024L + _draws++);

    /// <summary>Teammates still in the run (not this slot).</summary>
    public IEnumerable<int> Teammates()
    {
        for (int q = 0; q < SimConstants.MaxPlayers; q++)
            if (q != Slot && World.IsActive(q) && !World.HasLeft(q)) yield return q;
    }
}

/// <summary>The registry of break policies by ID. Built-ins: default, greedy-dps, tag-focused, fusion-seeking, sensible, random.</summary>
public static class BotPolicies
{
    private static readonly Dictionary<string, IBotPolicy> Registry = new(StringComparer.Ordinal);

    static BotPolicies()
    {
        Register(new DefaultPolicy());
        Register(new GreedyDpsPolicy());
        Register(new TagFocusedPolicy());
        Register(new FusionSeekingPolicy());
        Register(new SensiblePolicy());
        Register(new RandomPolicy());
    }

    public const string DefaultId = "default";
    public static IBotPolicy Default => Registry[DefaultId];

    /// <summary>Add a policy (a plug-in). Throws on a duplicate ID.</summary>
    public static void Register(IBotPolicy policy)
    {
        lock (Registry)
        {
            if (!Registry.TryAdd(policy.Id, policy)) throw new ArgumentException($"bot policy '{policy.Id}' is already registered");
        }
    }

    public static IReadOnlyList<string> Ids
    {
        get { lock (Registry) return [.. Registry.Keys.Order(StringComparer.Ordinal)]; }
    }

    public static IBotPolicy Get(string id)
    {
        lock (Registry)
            return Registry.TryGetValue(id, out IBotPolicy? p) ? p
                : throw new ArgumentException($"unknown bot policy '{id}' ({string.Join(", ", Registry.Keys.Order(StringComparer.Ordinal))})");
    }
}

/// <summary>
/// The original break bot (M2 Issue 16): fuse a known recipe, combine twins, buy weapons (twins first, else the
/// cheapest), take picks (stat preference, held strains), vote, ready. Never rerolls, sells, locks or trades. The
/// default policy: existing results, the golden hash and the goldens depend on it, so it must not change.
/// </summary>
public sealed class DefaultPolicy : IBotPolicy
{
    public string Id => BotPolicies.DefaultId;
    public bool Answers => false;
    public void Answer(BotTurn turn) { }

    public bool Act(BotTurn t)
    {
        BotBreak.Fuse(t.Session, t.Slot, t.Log);
        BotBreak.Combine(t.Session, t.Slot, t.Log);
        BotBreak.Shop(t.Session, t.Slot, t.Log);
        BotBreak.Combine(t.Session, t.Slot, t.Log);
        BotBreak.Picks(t.Session, t.Slot, t.Log);
        BotBreak.Vote(t.Session, t.Slot, t.Log);
        return true;
    }
}

/// <summary>
/// Shared break flow for the build-craft policies: fuse, combine, then shop by the policy's card values (buy the best
/// affordable card; sell the weakest weapon for a better one when the loadout is full; lock a wanted card it can't
/// afford; reroll when nothing is wanted), buy a revive charge when the team has none and the shop sells one, trade at
/// the Exchange (gift the poorer teammate; subclasses may pass weapons), take picks, vote, and wait while its own
/// request is pending. Subclasses only score.
/// </summary>
public abstract class BuildPolicy : IBotPolicy
{
    public abstract string Id { get; }
    public bool Answers => true;

    /// <summary>How much the policy wants shop card <paramref name="index"/>; null = not at all. Higher is better.</summary>
    protected abstract float? CardValue(BotTurn t, int index, ShopOffer offer);

    /// <summary>How much the policy values held weapon <paramref name="index"/> (the lowest is sold first).</summary>
    protected abstract float HeldValue(BotTurn t, int index);

    /// <summary>Score of pick card <paramref name="i"/> (the highest is taken). Default: the original bot's.</summary>
    protected virtual float PickScore(BotTurn t, PickOffer offer, int i) => BotBreak.PickScore(t.World, t.Slot, offer, i);

    /// <summary>Uses every way to fuse: from a shop card, and again after shopping (as a person who wants one would).</summary>
    protected virtual bool TakesFusions => false;

    /// <summary>Shop rerolls per break at most.</summary>
    protected virtual int MaxRerolls(BotTurn t) => 2;

    /// <summary>Currency kept back when deciding to reroll (rerolling below it would leave nothing to buy with).</summary>
    protected virtual int RerollReserve(BotTurn t) => t.World.WeaponPrice(1);

    /// <summary>Buy a revive charge now (the team has none, one is for sale and affordable)?</summary>
    protected virtual bool WantsCharge(BotTurn t) => t.World.ReviveCharges == 0;

    /// <summary>Gift <paramref name="to"/> (poorest teammate) this much now; 0 = no gift.</summary>
    protected virtual int GiftAmount(BotTurn t, int to)
    {
        int mine = t.World.Currency(t.Slot), theirs = t.World.Currency(to);
        return mine - theirs >= 30 ? (mine - theirs) / 2 : 0;
    }

    /// <summary>Pass a weapon to a teammate now? (weapon index, receiver) or null. Default: never.</summary>
    protected virtual (int Weapon, int To)? PassTo(BotTurn t) => null;

    public void Answer(BotTurn t)
    {
        World w = t.World;
        int p = t.Slot;
        foreach (TradeRequest r in w.Trades.ToList())
        {
            if (r.To != p) continue;
            bool take = r.Kind == TradeKind.Gift
                || (w.WeaponCount(p) < w.WeaponSlotCount(p) && w.WhyCannotHold(p, w.Content.WeaponList[r.Weapon.Weapon].Id) == null);
            t.Do(new BreakCommand(p, "action/trade-answer", take ? "accept" : "decline", r.Id), take ? "trade accept " + r.Kind.ToString().ToLowerInvariant() : "trade decline");
        }
        if (w.PendingChargeBuy is ChargePurchase b && b.Initiator != p && b.Shares[p] >= 0 && (b.ConfirmedMask & (1 << p)) == 0)
            t.Do(new BreakCommand(p, "action/charge-answer", "accept"), "charge accept");
        if (w.PendingPool is TradePool pool && pool.Initiator != p && pool.Asks[p] > 0 && (pool.PaidMask & (1 << p)) == 0)
        {
            bool pay = w.Currency(p) >= w.PoolCost(pool.Asks[p]);
            t.Do(new BreakCommand(p, "action/pool-answer", pay ? "accept" : "decline"), pay ? "pool accept" : "pool decline");
        }
    }

    public bool Act(BotTurn t)
    {
        World w = t.World;
        int p = t.Slot;
        if (!w.IsPrepBreak)
        {
            Fuse(t);
            if (TakesFusions) FuseFromCard(t);
            BotBreak.Combine(t.Session, p, t.Log);
            if (!Waiting(t)) Shop(t);
            if (TakesFusions) Fuse(t); // a partner just bought
            BotBreak.Combine(t.Session, p, t.Log);
            if (!Waiting(t)) Charge(t);
            if (!Waiting(t)) Trade(t);
        }
        Picks(t);
        BotBreak.Vote(t.Session, p, t.Log);
        return !Waiting(t);
    }

    /// <summary>Fuse the first recipe pair whose preview isn't blocked (tier gate, fee).</summary>
    private static void Fuse(BotTurn t)
    {
        World w = t.World;
        int p = t.Slot;
        for (int a = 0; a < w.WeaponCount(p); a++)
            for (int b = a + 1; b < w.WeaponCount(p); b++)
                if (w.PreviewFuse(p, a, b) is { Blocked: null } f)
                {
                    t.Do(new BreakCommand(p, "action/fuse", b.ToString(System.Globalization.CultureInfo.InvariantCulture), a), "fuse " + f.Recipe.Result);
                    return;
                }
    }

    /// <summary>Buy a partner card and fuse it straight into the held weapon (the shop's FUSE IN).</summary>
    private static void FuseFromCard(BotTurn t)
    {
        World w = t.World;
        int p = t.Slot;
        for (int i = 0; i < w.ShopOffers(p).Length; i++)
        {
            int held = w.ShopFusePartner(p, i);
            if (held < 0 || w.ShopOffers(p)[i]!.Value.Price + w.FusionFee(p) > w.Currency(p)) continue;
            t.Do(new BreakCommand(p, "action/buy-fuse", held.ToString(System.Globalization.CultureInfo.InvariantCulture), i), "fuse in " + w.ShopOffers(p)[i]!.Value.Id);
            return;
        }
    }

    /// <summary>This slot has a request out (trade, pool, charge buy) that teammates still have to answer.</summary>
    private static bool Waiting(BotTurn t)
    {
        World w = t.World;
        int p = t.Slot;
        return w.Trades.Any(r => r.From == p) || w.PendingChargeBuy?.Initiator == p || w.PendingPool?.Initiator == p;
    }

    private bool CanTake(World w, int p, int index, ShopOffer o, out bool needsSell)
    {
        needsSell = false;
        if (o.Price > w.Currency(p)) return false;
        if (o.Kind != ShopOfferKind.Weapon) return true;
        if (w.WhyCannotHold(p, o.Id) != null) return false;
        if (w.WeaponCount(p) < w.WeaponSlotCount(p) || w.BuyCombinesInto(p, index) >= 0) return true;
        needsSell = w.WeaponCount(p) > 1;
        return needsSell;
    }

    private void Shop(BotTurn t)
    {
        World w = t.World;
        int p = t.Slot;
        int rerolls = 0, maxRerolls = MaxRerolls(t);
        bool locked = false;
        for (int guard = 0; guard < 16; guard++)
        {
            ShopOffer[] offers = [.. w.ShopOffers(p).ToArray().Select(o => o ?? default)];
            bool slip = t.SlipsNow();
            var values = new float?[offers.Length];
            for (int i = 0; i < offers.Length; i++)
                values[i] = offers[i].Id == null ? null : slip ? RandomPolicy.AnyCard(t) : CardValue(t, i, offers[i]);
            int best = -1, sell = -1;
            float bestValue = float.MinValue;
            for (int i = 0; i < offers.Length; i++)
            {
                if (values[i] is not float v || v <= bestValue || !CanTake(w, p, i, offers[i], out bool needsSell)) continue;
                int worst = -1;
                if (needsSell)
                {
                    // Sell the weakest weapon only for a better card (sale money counts toward the price).
                    float worstValue = float.MaxValue;
                    for (int k = 0; k < w.WeaponCount(p); k++)
                    {
                        float hv = HeldValue(t, k);
                        if (slip && hv < float.MaxValue) hv = RandomPolicy.AnyWeapon(t); // nobody sells a fusion by mistake
                        if (hv < worstValue) (worst, worstValue) = (k, hv);
                    }
                    if (worst < 0 || worstValue >= v) continue;
                }
                (best, bestValue, sell) = (i, v, worst);
            }
            if (best >= 0)
            {
                if (sell >= 0 && !t.Do(new BreakCommand(p, "action/sell", Index: sell), "sell " + w.WeaponId(p, sell))) return;
                if (!t.Do(new BreakCommand(p, "action/buy", Index: best), "buy " + offers[best].Id)) return;
                continue;
            }
            // Nothing to buy now: keep the best wanted card it can't afford yet (locked cards survive rerolls and the break).
            if (!locked)
            {
                int keep = -1;
                float keepValue = float.MinValue;
                for (int i = 0; i < offers.Length; i++)
                    if (values[i] is float v && !offers[i].Locked && offers[i].Price > w.Currency(p) && v > keepValue) (keep, keepValue) = (i, v);
                bool anyLocked = offers.Any(o => o.Id != null && o.Locked);
                if (keep >= 0 && !anyLocked && t.Do(new BreakCommand(p, "action/lock", Index: keep), "lock " + offers[keep].Id)) locked = true;
            }
            bool wantsSomething = values.Any(v => v != null);
            if (wantsSomething || rerolls >= maxRerolls || w.WhyCannotRerollShop(p) != null
                || w.Currency(p) < w.ShopRerollCost(p) + RerollReserve(t)) return;
            if (!t.Do(new BreakCommand(p, "action/reroll-shop"), "reroll shop")) return;
            rerolls++;
        }
    }

    private void Charge(BotTurn t)
    {
        World w = t.World;
        ChargeOffer o = w.ChargeOfferNow;
        if (!o.Offered || o.Blocked != null || !WantsCharge(t)) return;
        // Teammates must answer (a default bot never does): ask only when every payer's policy answers.
        foreach (int q in t.Teammates())
            if (o.Shares[q] > 0 && !t.Team[q].Answers) return;
        t.Do(new BreakCommand(t.Slot, "action/charge-buy"), "charge buy");
    }

    private void Trade(BotTurn t)
    {
        World w = t.World;
        int p = t.Slot;
        if (!w.ExchangeOpen) return;
        if (PassTo(t) is (int weapon, int to) && t.Team[to].Answers && w.PreviewPass(p, to, weapon).Blocked == null)
        {
            t.Do(new BreakCommand(p, "action/pass", weapon.ToString(System.Globalization.CultureInfo.InvariantCulture), to), "trade pass " + w.WeaponId(p, weapon));
            return;
        }
        int poorest = -1;
        foreach (int q in t.Teammates())
            if (t.Team[q].Answers && (poorest < 0 || w.Currency(q) < w.Currency(poorest))) poorest = q;
        if (poorest < 0) return;
        int amount = GiftAmount(t, poorest);
        if (amount > 0 && w.PreviewGift(p, poorest, amount).Blocked == null)
            t.Do(new BreakCommand(p, "action/gift", amount.ToString(System.Globalization.CultureInfo.InvariantCulture), poorest), "trade gift");
    }

    private void Picks(BotTurn t)
    {
        World w = t.World;
        int p = t.Slot;
        for (int guard = 0; guard < 64 && w.CurrentOffer(p) is PickOffer offer && offer.Cards.Count > 0; guard++)
        {
            int pick = 0;
            float best = float.MinValue;
            bool slip = t.SlipsNow();
            for (int i = 0; i < offer.Cards.Count; i++)
            {
                float s = slip ? RandomPolicy.AnyPick(t) : PickScore(t, offer, i);
                if (s > best) (pick, best) = (i, s);
            }
            string id = offer.Cards[pick].Id;
            string? target = offer.Kind == PickKind.Mutation && w.ReplacedBy(p, id) != null ? "replace" : null;
            if (!t.Do(new BreakCommand(p, "action/pick", target, pick), (offer.Kind switch { PickKind.Stat => "stat ", PickKind.Item => "item ", _ => "mutation " }) + id)) return;
        }
    }

    /// <summary>True if held weapon <paramref name="index"/> has the same ID and tier as the offer (a twin).</summary>
    protected static bool IsTwin(World w, int p, ShopOffer o)
    {
        for (int i = 0; i < w.WeaponCount(p); i++)
            if (w.WeaponId(p, i) == o.Id && w.WeaponAt(p, i).Tier == o.Tier) return true;
        return false;
    }
}

/// <summary>
/// <c>greedy-dps</c>: the card that adds the most estimated single-target DPS (<see cref="World.EstimateDps"/>); twins
/// count as the tier-up they become; items and stat cards by damage roles (damage, attack speed, crit).
/// </summary>
public sealed class GreedyDpsPolicy : BuildPolicy
{
    public override string Id => "greedy-dps";

    private static readonly StatRole[] DamageRoles = [StatRole.Damage, StatRole.FamilyDamage, StatRole.AttackSpeed, StatRole.CritChance, StatRole.CritMultiplier];

    private static float RoleWeight(World w, string statId)
    {
        if (!w.Content.Stats.Contains(statId)) return 0f;
        int i = Array.IndexOf(DamageRoles, w.Content.Stats.Get(statId).Role);
        return i < 0 ? 0f : 5f - i;
    }

    protected override float? CardValue(BotTurn t, int index, ShopOffer o)
    {
        World w = t.World;
        int p = t.Slot;
        if (o.Kind == ShopOfferKind.Item)
        {
            float s = w.Content.Item(o.Id).Modifiers.Where(m => m.Value > 0f).Sum(m => RoleWeight(w, m.Stat));
            return s > 0f ? s : null;
        }
        float dps = IsTwin(w, p, o) ? w.EstimateDps(p, o.Id, o.Tier + 1) - w.EstimateDps(p, o.Id, o.Tier) : w.EstimateDps(p, o.Id, o.Tier);
        return 100f + dps;
    }

    protected override float HeldValue(BotTurn t, int index) =>
        100f + t.World.EstimateDps(t.Slot, t.World.WeaponId(t.Slot, index), t.World.WeaponAt(t.Slot, index).Tier);

    protected override float PickScore(BotTurn t, PickOffer offer, int i)
    {
        if (offer.Kind != PickKind.Stat) return base.PickScore(t, offer, i);
        PickCard c = offer.Cards[i];
        return RoleWeight(t.World, c.Id) * 100f + c.Tier * 30f + base.PickScore(t, offer, i) * 0.01f;
    }
}

/// <summary>
/// <c>tag-focused</c>: commits to the tags its weapons share (family, element, mode…) and buys cards that carry them;
/// mutations from its biggest strain, family-damage stats for its family.
/// </summary>
public sealed class TagFocusedPolicy : BuildPolicy
{
    public override string Id => "tag-focused";

    private static Dictionary<string, int> Focus(World w, int p)
    {
        var focus = new Dictionary<string, int>(StringComparer.Ordinal);
        for (int i = 0; i < w.WeaponCount(p); i++)
            foreach (string tag in w.Content.Weapon(w.WeaponId(p, i)).Tags)
                if (!tag.StartsWith("tier:", StringComparison.Ordinal)) focus[tag] = focus.GetValueOrDefault(tag) + 1;
        return focus;
    }

    private static int Overlap(Dictionary<string, int> focus, IEnumerable<string> tags) => tags.Sum(x => focus.GetValueOrDefault(x));

    protected override float? CardValue(BotTurn t, int index, ShopOffer o)
    {
        World w = t.World;
        Dictionary<string, int> focus = Focus(w, t.Slot);
        IEnumerable<string> tags = o.Kind == ShopOfferKind.Weapon
            ? w.Content.Weapon(o.Id).Tags
            : w.Content.Item(o.Id).Tags.Concat(w.Content.Item(o.Id).Modifiers.SelectMany(m => m.Filter?.All ?? []).Concat(w.Content.Item(o.Id).Modifiers.SelectMany(m => m.Filter?.Any ?? [])));
        int score = Overlap(focus, tags);
        if (o.Kind == ShopOfferKind.Weapon && IsTwin(w, t.Slot, o)) score += 10;
        if (o.Kind == ShopOfferKind.Weapon && w.WeaponCount(t.Slot) < 2) score += 1; // fill an empty build
        return score > 0 ? score : null;
    }

    protected override float HeldValue(BotTurn t, int index)
    {
        World w = t.World;
        return Overlap(Focus(w, t.Slot), w.Content.Weapon(w.WeaponId(t.Slot, index)).Tags) + w.WeaponAt(t.Slot, index).Tier * 0.5f;
    }

    protected override float PickScore(BotTurn t, PickOffer offer, int i)
    {
        World w = t.World;
        PickCard c = offer.Cards[i];
        if (offer.Kind == PickKind.Mutation)
        {
            MutationDef m = w.Content.Mutation(c.Id);
            return w.StrainCount(t.Slot, m.Strain) * 30 + (w.ReplacedBy(t.Slot, c.Id) == null ? 5 : -50);
        }
        if (offer.Kind == PickKind.Stat && w.Content.Stats.Contains(c.Id) && w.Content.Stats.Get(c.Id).FamilyTag is string fam
            && Focus(w, t.Slot).ContainsKey(fam))
            return 1000 + c.Tier * 30;
        return base.PickScore(t, offer, i);
    }
}

/// <summary>
/// <c>fusion-seeking</c>: chases recipes. Buys copies and recipe partners of held weapons (the shop's on-build set),
/// locks one it can't afford, rerolls when none shows, fuses as soon as a recipe is ready, and at the Exchange passes a
/// weapon to the teammate who holds its partner. A fusion is kept, fed, and never sold; money left over buys items.
/// </summary>
public sealed class FusionSeekingPolicy : BuildPolicy
{
    public override string Id => "fusion-seeking";
    protected override bool TakesFusions => true;

    protected override int MaxRerolls(BotTurn t) => 3;

    private static bool InRecipe(World w, string id)
    {
        foreach (RecipeDef r in w.Content.RecipeList)
            if (Array.IndexOf(r.Parents, id) >= 0) return true;
        return false;
    }

    protected override float? CardValue(BotTurn t, int index, ShopOffer o)
    {
        World w = t.World;
        int p = t.Slot;
        if (o.Kind != ShopOfferKind.Weapon) return CardSense.Item(w, p, o.Id) is > 0f and var worth ? worth : null; // after every weapon it chases
        if (w.OnBuildWeapons(p).Contains(o.Id)) return 100f + (IsTwin(w, p, o) ? 50f : 0f) + o.Tier;
        // An empty slot: a weapon that is in some recipe starts a new chase.
        return w.WeaponCount(p) < w.WeaponSlotCount(p) && InRecipe(w, o.Id) ? 10f + o.Tier : null;
    }

    protected override float HeldValue(BotTurn t, int index)
    {
        World w = t.World;
        int p = t.Slot;
        string id = w.WeaponId(p, index);
        if (w.Content.RecipeByResult(id) != null) return float.MaxValue;
        bool partnered = false;
        for (int k = 0; k < w.WeaponCount(p) && !partnered; k++)
            if (k != index && w.RecipeFor(p, Math.Min(k, index), Math.Max(k, index)) != null) partnered = true;
        HashSet<string> onBuild = w.OnBuildWeapons(p);
        return (partnered ? 200f : 0f) + (InRecipe(w, id) ? 50f : 0f) + w.WeaponAt(p, index).Tier + (onBuild.Contains(id) ? 1f : 0f);
    }

    protected override (int Weapon, int To)? PassTo(BotTurn t)
    {
        World w = t.World;
        int p = t.Slot;
        if (w.WeaponCount(p) <= 2) return null;
        foreach (int q in t.Teammates())
        {
            HashSet<string> theirs = w.OnBuildWeapons(q);
            for (int i = 0; i < w.WeaponCount(p); i++)
            {
                string id = w.WeaponId(p, i);
                bool heldByThem = Enumerable.Range(0, w.WeaponCount(q)).Any(k => w.WeaponId(q, k) == id);
                // Their recipe partner that is no partner of anything else I hold (only its own copies make it on-build here).
                int copies = Enumerable.Range(0, w.WeaponCount(p)).Count(k => w.WeaponId(p, k) == id);
                bool partnerOfMine = copies == 1 && Enumerable.Range(0, w.WeaponCount(p)).Any(k => k != i && w.RecipeFor(p, Math.Min(k, i), Math.Max(k, i)) != null);
                if (!heldByThem && theirs.Contains(id) && !partnerOfMine) return (i, q);
            }
        }
        return null;
    }
}

/// <summary>
/// <c>random</c>: random legal choices (a baseline and a fuzzer): wants a random subset of the shop, sells at random
/// when full, rerolls and locks at random, takes random picks, buys a charge and gifts half the time.
/// </summary>
public sealed class RandomPolicy : BuildPolicy
{
    public override string Id => "random";

    // What a slip of any other policy does too (BotProfile.ShopSlips).
    internal static float? AnyCard(BotTurn t) => t.Draw(0x5A1E) < 0.5f ? t.Draw(0xCA4D) : null;
    internal static float AnyWeapon(BotTurn t) => t.Draw(0x5E11);
    internal static float AnyPick(BotTurn t) => t.Draw(0x91C4);

    protected override float? CardValue(BotTurn t, int index, ShopOffer o) => AnyCard(t);
    protected override float HeldValue(BotTurn t, int index) => AnyWeapon(t);
    protected override float PickScore(BotTurn t, PickOffer offer, int i) => AnyPick(t);
    protected override int MaxRerolls(BotTurn t) => t.Draw(0x4E40) < 0.5f ? 1 : 0;
    protected override int RerollReserve(BotTurn t) => 0;
    protected override bool WantsCharge(BotTurn t) => t.Draw(0xC4A6) < 0.5f;

    protected override int GiftAmount(BotTurn t, int to)
    {
        int mine = t.World.Currency(t.Slot), min = t.World.Content.Shop.Exchange.MinAmount;
        return mine >= min && t.Draw(0x6F17) < 0.5f ? min + (int)(t.Draw(0x6F18) * (mine - min) / 2) : 0;
    }
}
