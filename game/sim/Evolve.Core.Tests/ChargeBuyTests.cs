using Evolve.Core.Replay;
using Evolve.Core.Runs;
using Evolve.Core.Simulation;

namespace Evolve.Core.Tests;

/// <summary>M5 Issue 3: buying team revive charges at the Special shop (coop.md "Buying revive charges", Q-065, Q-150).</summary>
public class ChargeBuyTests
{
    private static readonly PlayerCommand[] Idle = new PlayerCommand[SimConstants.MaxPlayers];

    /// <summary>The break after slot 6's branch <paramref name="branch"/> (2 = Special shop), wallets set.</summary>
    private static (RunSession S, World W) AtBreak(int players, int branch, params int[] wallets)
    {
        var s = new RunSession(TestContent.Base, new WorldSetup
        {
            PlayerCount = players, Run = "run/biome-1", Seed = 3,
            PlayerWeapons = Enumerable.Repeat("weapon/security-smg", players).ToArray(),
        }).SkipPrep();
        Assert.True(s.Console("run goto 5").Ok);
        Assert.True(s.Console("wave win").Ok);
        Assert.True(s.Console($"branch force {branch}").Ok);
        Assert.True(s.Console("run goto 6").Ok);
        Assert.True(s.Console("wave win").Ok);
        World w = s.World;
        for (int p = 0; p < players; p++) w.AddCurrency(p, (p < wallets.Length ? wallets[p] : 500) - w.Currency(p));
        return (s, w);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    public void PriceFollowsT3AndThePlayersStillIn(int players)
    {
        (_, World w) = AtBreak(players, 2);
        ChargeOffer o = w.ChargeOfferNow;
        Assert.True(o.Offered);
        float[] team = TestContent.Base.Shop.ReviveCharge.TeamPriceMult;
        Assert.Equal((int)MathF.Round(w.WeaponPrice(3) * 1.5f * team[players - 1], MidpointRounding.AwayFromZero), o.Price);
        Assert.Equal(o.Price, o.Shares.Where(x => x >= 0).Sum());
    }

    [Fact]
    public void AllConfirm_TheChargeIsAdded_AndTheCostSplitsEvenly()
    {
        (RunSession s, World w) = AtBreak(3, 2);
        int charges = w.ReviveCharges, price = w.ChargeOfferNow.Price;
        Assert.True(s.Act(new BreakCommand(0, "action/charge-buy")).Ok);
        int[] shares = w.PendingChargeBuy!.Shares;
        Assert.True(shares.Take(3).Max() - shares.Take(3).Min() <= 1); // even, remainder 1 each in slot order
        Assert.Equal(500 - shares[1], w.Currency(1)); // held at start
        Assert.True(s.Act(new BreakCommand(1, "action/charge-answer", "accept")).Ok);
        Assert.Equal(charges, w.ReviveCharges);
        Assert.True(s.Act(new BreakCommand(2, "action/charge-answer", "accept")).Ok);
        Assert.Equal(charges + 1, w.ReviveCharges);
        Assert.Null(w.PendingChargeBuy);
        Assert.Equal(1500 - price, Enumerable.Range(0, 3).Sum(w.Currency));
        Assert.Equal("one per break", w.ChargeOfferNow.Blocked);
    }

    [Fact]
    public void AShortPlayer_PaysWhatTheyHave_TheRestSplitsAmongTheOthers()
    {
        (RunSession s, World w) = AtBreak(3, 2, 500, 500, 10);
        int price = w.ChargeOfferNow.Price;
        Assert.True(s.Act(new BreakCommand(0, "action/charge-buy")).Ok);
        int[] shares = w.PendingChargeBuy!.Shares;
        Assert.Equal(10, shares[2]);
        Assert.Equal(price - 10, shares[0] + shares[1]);
        Assert.True(Math.Abs(shares[0] - shares[1]) <= 1);
        s.Act(new BreakCommand(1, "action/charge-answer", "accept"));
        s.Act(new BreakCommand(2, "action/charge-answer", "accept"));
        Assert.Equal(0, w.Currency(2));
    }

    [Theory]
    [InlineData("decline")]
    [InlineData("cancel")]
    [InlineData("expire")]
    [InlineData("break-end")]
    public void AnyDecline_Cancel_ExpiryOrBreakEnd_ChargesNothing(string how)
    {
        (RunSession s, World w) = AtBreak(2, 2);
        int charges = w.ReviveCharges;
        Assert.True(s.Act(new BreakCommand(0, "action/charge-buy")).Ok);
        switch (how)
        {
            case "decline": Assert.True(s.Act(new BreakCommand(1, "action/charge-answer", "decline")).Ok); break;
            case "cancel": Assert.True(s.Act(new BreakCommand(0, "action/charge-cancel")).Ok); break;
            case "expire": for (int i = 0; i < 15 * SimConstants.TickRate + 2; i++) s.Step(Idle); break;
            case "break-end":
                s.Act(new BreakCommand(0, "action/ready"));
                s.Act(new BreakCommand(1, "action/ready"));
                s.Step(Idle);
                break;
        }
        Assert.Null(w.PendingChargeBuy);
        Assert.Equal(charges, w.ReviveCharges);
        Assert.Equal(500, w.Currency(0));
        Assert.Equal(500, w.Currency(1));
    }

    [Fact]
    public void TeamCantAfford_IsBlocked_AndChangesNothing()
    {
        (RunSession s, World w) = AtBreak(2, 2, 5, 5);
        Assert.Equal("team can't afford it", w.ChargeOfferNow.Blocked);
        ulong before = w.ComputeHash();
        Assert.False(s.Act(new BreakCommand(0, "action/charge-buy")).Ok);
        Assert.Equal(before, w.ComputeHash());
    }

    [Fact]
    public void Solo_OnePressBuysIt_AndThePriceRisesForTheNext()
    {
        (RunSession s, World w) = AtBreak(1, 2);
        int charges = w.ReviveCharges, price = w.ChargeOfferNow.Price;
        Assert.True(s.Act(new BreakCommand(0, "action/charge-buy")).Ok);
        Assert.Equal(charges + 1, w.ReviveCharges);
        Assert.Equal(500 - price, w.Currency(0));
        Assert.Null(w.PendingChargeBuy);
    }

    [Fact]
    public void OnlyTheSpecialShopSellsCharges()
    {
        (_, World w) = AtBreak(2, 1); // extra XP branch
        Assert.False(w.ChargeOfferNow.Offered);
    }

    [Fact]
    public void Readying_DoesntCancel_AndAPurchaseReplays()
    {
        (RunSession s, World w) = AtBreak(2, 2);
        s.Act(new BreakCommand(0, "action/charge-buy"));
        s.Act(new BreakCommand(1, "action/ready"));
        s.Step(Idle);
        Assert.NotNull(w.PendingChargeBuy);
        s.Act(new BreakCommand(1, "action/charge-answer", "accept"));
        s.Step(Idle);
        ReplayVerifyResult v = ReplayVerifier.Verify(TestContent.Base, s.BuildReplay());
        Assert.True(v.Ok, v.ToString());
    }
}
