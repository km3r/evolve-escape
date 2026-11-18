using Evolve.Core.Replay;
using Evolve.Core.Runs;
using Evolve.Core.Simulation;

namespace Evolve.Core.Tests;

/// <summary>M5 Issue 7: pass a weapon and pool for a buy at the Exchange (coop.md §4).</summary>
public class ExchangeTradeTests
{
    private static readonly PlayerCommand[] Idle = new PlayerCommand[SimConstants.MaxPlayers];

    private static (RunSession S, World W) AtExchange(int players, int money = 300)
    {
        var s = new RunSession(TestContent.Base, new WorldSetup
        {
            PlayerCount = players, Run = "run/biome-1", Seed = 3,
            PlayerWeapons = Enumerable.Repeat("weapon/security-smg", players).ToArray(),
        }).SkipPrep();
        s.Console("run goto 5");
        s.Console("wave win");
        s.Console("branch force 3");
        s.Console("run goto 6");
        s.Console("wave win");
        World w = s.World;
        Assert.True(w.ExchangeOpen);
        for (int p = 0; p < players; p++) w.AddCurrency(p, money - w.Currency(p));
        return (s, w);
    }

    private static string Num(int n) => n.ToString(System.Globalization.CultureInfo.InvariantCulture);

    // ---------------------------------------------------------------- pass a weapon

    [Theory]
    [InlineData(2)]
    [InlineData(4)]
    public void AcceptedPass_MovesTheWeapon_AndTheSenderPaysTheFee(int players)
    {
        (RunSession s, World w) = AtExchange(players);
        Assert.True(w.AddWeapon(0, "weapon/flare-pistol", 2));
        int fee = w.PreviewPass(0, 1, 1).Fee;
        Assert.True(fee >= w.TradeTax(w.SellValue(0, 1))); // never below the tax on its sell value
        Assert.True(s.Act(new BreakCommand(0, "action/pass", "1", 1)).Ok);
        Assert.Equal(1, w.WeaponCount(0)); // held
        Assert.Equal(300 - fee, w.Currency(0));
        Assert.True(s.Act(new BreakCommand(1, "action/trade-answer", "accept", w.Trades[0].Id)).Ok);
        Assert.Equal(2, w.WeaponCount(1));
        Assert.Equal("weapon/flare-pistol", w.WeaponId(1, 1));
        Assert.Equal(2, w.WeaponAt(1, 1).Tier); // the tier travels
        Assert.Equal(300 - fee, w.Currency(0));
        Assert.Equal(300, w.Currency(1));
    }

    [Fact]
    public void ADeclinedPass_ReturnsTheWeaponAndTheFee()
    {
        (RunSession s, World w) = AtExchange(2);
        w.AddWeapon(0, "weapon/flare-pistol", 1);
        s.Act(new BreakCommand(0, "action/pass", "1", 1));
        s.Act(new BreakCommand(1, "action/trade-answer", "decline", w.Trades[0].Id));
        Assert.Equal(2, w.WeaponCount(0));
        Assert.Equal(300, w.Currency(0));
        Assert.Equal(1, w.WeaponCount(1));
    }

    [Fact]
    public void FullSlots_BlockTheSend_AndARecheckAtConfirm()
    {
        (RunSession s, World w) = AtExchange(2);
        w.AddWeapon(0, "weapon/flare-pistol", 1);
        while (w.AddWeapon(1, "weapon/flare-pistol", 1)) { }
        Assert.Contains("full", w.PreviewPass(0, 1, 1).Blocked);
        Assert.False(s.Act(new BreakCommand(0, "action/pass", "1", 1)).Ok);
        // Room at send, full by confirm: confirm is refused until a slot frees.
        w.RemoveWeapon(1, 1);
        Assert.True(s.Act(new BreakCommand(0, "action/pass", "1", 1)).Ok);
        w.AddWeapon(1, "weapon/flare-pistol", 1);
        Assert.False(s.Act(new BreakCommand(1, "action/trade-answer", "accept", w.Trades[0].Id)).Ok);
        Assert.Single(w.Trades);
        w.RemoveWeapon(1, 1);
        Assert.True(s.Act(new BreakCommand(1, "action/trade-answer", "accept", w.Trades[0].Id)).Ok);
    }

    [Fact]
    public void YourLastWeapon_CantBePassed()
    {
        (RunSession s, World w) = AtExchange(2);
        Assert.Equal("you need at least one weapon", w.PreviewPass(0, 1, 0).Blocked);
    }

    [Fact]
    public void FeeNeverBelowTax_ForEveryTierAndRateStep()
    {
        (_, World w) = AtExchange(2);
        for (int tier = 1; tier <= 4; tier++)
        {
            Assert.True(w.AddWeapon(0, "weapon/flare-pistol", tier));
            int i = w.WeaponCount(0) - 1;
            int sell = w.SellValue(0, i);
            Assert.True(w.PassFee(0, i) >= w.TradeTax(sell));
            // passing (fee) never beats selling and gifting the money (tax): the receiver's side
            Assert.True(sell - w.PassFee(0, i) <= sell - w.TradeTax(sell));
            w.RemoveWeapon(0, i);
        }
    }

    // ---------------------------------------------------------------- pool for a buy

    [Fact]
    public void Pool_ItemGoesToTheBuyer_AndEachContributorPaysTheirPartPlusTax()
    {
        (RunSession s, World w) = AtExchange(3);
        int card = Enumerable.Range(0, w.ShopOffers(0).Length).First(i => w.ShopOffers(0)[i] is ShopOffer o && o.Kind == ShopOfferKind.Item);
        ShopOffer offer = w.ShopOffers(0)[card]!.Value;
        int share = Math.Max(5, offer.Price / 4);
        Assert.True(s.Act(new BreakCommand(0, "action/pool", $"0,{share},{share},0", card)).Ok);
        Assert.Equal(300 - (offer.Price - 2 * share), w.Currency(0)); // the buyer's part is held
        Assert.True(s.Act(new BreakCommand(1, "action/pool-answer", "accept")).Ok);
        Assert.Equal(300 - share - w.TradeTax(share), w.Currency(1));
        Assert.NotNull(w.PendingPool);
        Assert.True(s.Act(new BreakCommand(2, "action/pool-answer", "accept")).Ok);
        Assert.Null(w.PendingPool);
        Assert.Contains(offer.Id, w.Items(0));
        Assert.Equal(300 - (offer.Price - 2 * share), w.Currency(0));
        Assert.Equal(300 - share - w.TradeTax(share), w.Currency(2));
    }

    [Theory]
    [InlineData("decline")]
    [InlineData("cancel")]
    [InlineData("expire")]
    public void Pool_ADecline_CancelOrExpiry_MovesNothing(string how)
    {
        (RunSession s, World w) = AtExchange(3);
        int card = 0;
        ShopOffer offer = w.ShopOffers(0)[card]!.Value;
        int share = Math.Max(5, offer.Price / 4);
        Assert.True(s.Act(new BreakCommand(0, "action/pool", $"0,{share},{share},0", card)).Ok);
        Assert.False(s.Act(new BreakCommand(0, "action/buy", Index: card)).Ok); // held for the pool
        s.Act(new BreakCommand(1, "action/pool-answer", "accept"));
        switch (how)
        {
            case "decline": s.Act(new BreakCommand(2, "action/pool-answer", "decline")); break;
            case "cancel": s.Act(new BreakCommand(0, "action/pool-cancel")); break;
            case "expire": for (int i = 0; i < 15 * SimConstants.TickRate + 2; i++) s.Step(Idle); break;
        }
        Assert.Null(w.PendingPool);
        Assert.All(Enumerable.Range(0, 3), p => Assert.Equal(300, w.Currency(p)));
        Assert.Equal(offer, w.ShopOffers(0)[card]); // unlocked again, same price
    }

    [Fact]
    public void Pool_TheBuyerMustHaveRoom_ForTheLastYes()
    {
        (RunSession s, World w) = AtExchange(2);
        int card = Enumerable.Range(0, w.ShopOffers(0).Length).FirstOrDefault(i => w.ShopOffers(0)[i] is ShopOffer o && o.Kind == ShopOfferKind.Weapon && o.Id != "weapon/security-smg", -1);
        if (card < 0) return; // this seed's shop has no other weapon (the item test covers the flow)
        while (w.AddWeapon(0, "weapon/flare-pistol", 4)) { }
        ShopOffer offer = w.ShopOffers(0)[card]!.Value;
        Assert.True(s.Act(new BreakCommand(0, "action/pool", $"0,{Math.Max(5, offer.Price / 2)},0,0", card)).Ok);
        Assert.Contains("free weapon slot", s.Act(new BreakCommand(1, "action/pool-answer", "accept")).Reason);
        Assert.NotNull(w.PendingPool);
    }

    [Fact]
    public void PassesAndPools_Replay()
    {
        (RunSession s, World w) = AtExchange(3);
        Assert.True(s.Console("give weapon flare-pistol 1 2").Ok); // P1, tier 2
        Assert.True(s.Act(new BreakCommand(0, "action/pass", "1", 2)).Ok);
        s.Step(Idle);
        s.Act(new BreakCommand(2, "action/trade-answer", "accept", w.Trades[0].Id));
        Assert.True(s.Act(new BreakCommand(1, "action/pool", "0,0,10,0", 0)).Ok);
        s.Step(Idle);
        s.Act(new BreakCommand(2, "action/pool-answer", "accept"));
        s.Step(Idle);
        ReplayVerifyResult v = ReplayVerifier.Verify(TestContent.Base, s.BuildReplay());
        Assert.True(v.Ok, v.ToString());
    }
}
