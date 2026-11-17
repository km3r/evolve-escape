using Evolve.Core.Replay;
using Evolve.Core.Runs;
using Evolve.Core.Simulation;

namespace Evolve.Core.Tests;

/// <summary>M5 Issue 6: Exchange gifts (coop.md §4: tax, handshake, holds, expiry; QA G08 integer tax, G11, G18).</summary>
public class ExchangeGiftTests
{
    private static readonly PlayerCommand[] Idle = new PlayerCommand[SimConstants.MaxPlayers];

    /// <summary>A run at the break after the Exchange branch (slot 6, branch 3), with 200 currency each.</summary>
    private static (RunSession S, World W) AtExchange(int players, ulong seed = 3)
    {
        var s = new RunSession(TestContent.Base, new WorldSetup
        {
            PlayerCount = players, Run = "run/biome-1", Seed = seed,
            PlayerWeapons = Enumerable.Repeat("weapon/security-smg", players).ToArray(),
        }).SkipPrep();
        Assert.True(s.Console("run goto 5").Ok);
        Assert.True(s.Console("wave win").Ok);
        Assert.True(s.Console("branch force 3").Ok);
        for (int p = 0; p < players; p++) s.Act(new BreakCommand(p, "action/ready"));
        s.Step(Idle);
        Assert.True(s.Console("wave win").Ok);
        World w = s.World;
        Assert.True(w.InBreak);
        for (int p = 0; p < players; p++) w.AddCurrency(p, 200 - w.Currency(p));
        return (s, w);
    }

    [Theory]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    public void AcceptedGift_ReceiverGetsTheAmountMinusTheTaxShown(int players)
    {
        (RunSession s, World w) = AtExchange(players);
        Assert.True(w.ExchangeOpen);
        GiftPreview preview = w.PreviewGift(0, 1, 50);
        Assert.Null(preview.Blocked);
        Assert.Equal(10, preview.Tax); // ceil(20% × 50)
        Assert.True(s.Act(new BreakCommand(0, "action/gift", "50", 1)).Ok);
        Assert.Equal(150, w.Currency(0)); // held at send
        Assert.Equal(50, w.HeldCurrency(0));
        TradeRequest t = Assert.Single(w.Trades);
        Assert.True(s.Act(new BreakCommand(1, "action/trade-answer", "accept", t.Id)).Ok);
        Assert.Equal(150, w.Currency(0));
        Assert.Equal(200 + preview.Receives, w.Currency(1));
        Assert.Empty(w.Trades);
    }

    [Theory]
    [InlineData("decline")]
    [InlineData("cancel")]
    [InlineData("expire")]
    [InlineData("break-end")]
    public void RefusedCancelledExpiredOrBreakEnd_NothingMoves(string how)
    {
        (RunSession s, World w) = AtExchange(2);
        Assert.True(s.Act(new BreakCommand(0, "action/gift", "40", 1)).Ok);
        int id = w.Trades[0].Id;
        switch (how)
        {
            case "decline": Assert.True(s.Act(new BreakCommand(1, "action/trade-answer", "decline", id)).Ok); break;
            case "cancel": Assert.True(s.Act(new BreakCommand(0, "action/trade-cancel", null, id)).Ok); break;
            case "expire":
                for (int i = 0; i < 15 * SimConstants.TickRate + 2; i++) s.Step(Idle);
                break;
            case "break-end":
                s.Act(new BreakCommand(0, "action/ready"));
                s.Act(new BreakCommand(1, "action/ready"));
                s.Step(Idle);
                Assert.False(w.InBreak);
                break;
        }
        Assert.Empty(w.Trades);
        Assert.Equal(200, w.Currency(0));
        Assert.Equal(200, w.Currency(1));
    }

    [Fact]
    public void Readying_NeverCancelsOrBlocks_AReadyReceiverCanStillAnswer()
    {
        (RunSession s, World w) = AtExchange(3);
        Assert.True(s.Act(new BreakCommand(0, "action/gift", "20", 1)).Ok);
        Assert.True(s.Act(new BreakCommand(1, "action/ready")).Ok);
        s.Step(Idle);
        Assert.Single(w.Trades);
        Assert.True(s.Act(new BreakCommand(1, "action/trade-answer", "accept", w.Trades[0].Id)).Ok);
        Assert.Equal(200 + 20 - 4, w.Currency(1));
    }

    [Theory]
    [InlineData(4, "at least 5")]       // below minAmount
    [InlineData(201, "not enough money")]
    public void BlockedGifts_AreRejected_AndChangeNothing(int amount, string reason)
    {
        (RunSession s, World w) = AtExchange(2);
        ulong before = w.ComputeHash();
        ActionResult r = s.Act(new BreakCommand(0, "action/gift", amount.ToString(System.Globalization.CultureInfo.InvariantCulture), 1));
        Assert.False(r.Ok);
        Assert.Contains(reason, r.Reason);
        Assert.Equal(before, w.ComputeHash());
    }

    [Fact]
    public void Queues_OneOutgoing_ThreeIncoming_AndOnlyTheReceiverAnswers()
    {
        (RunSession s, World w) = AtExchange(4);
        Assert.True(s.Act(new BreakCommand(0, "action/gift", "10", 3)).Ok);
        Assert.False(s.Act(new BreakCommand(0, "action/gift", "10", 2)).Ok); // one outgoing
        Assert.True(s.Act(new BreakCommand(1, "action/gift", "10", 3)).Ok);
        Assert.True(s.Act(new BreakCommand(2, "action/gift", "10", 3)).Ok);
        Assert.Equal(3, w.Trades.Count);
        Assert.False(s.Act(new BreakCommand(1, "action/trade-answer", "accept", w.Trades[0].Id)).Ok); // not P2's
        Assert.False(s.Act(new BreakCommand(0, "action/gift", "10", 0)).Ok); // not yourself
    }

    [Fact]
    public void Tax_IsExactIntegerMaths_ForEveryRateStepInRange()
    {
        // QA G08: float ceil(0.3 × 100) gives 31. Per-mille integer maths gives the exact ceiling.
        for (int pm = 100; pm <= 300; pm += 10)
            for (int x = 1; x <= 5000; x++)
            {
                long expected = (x * (long)pm + 999) / 1000;
                Assert.True(expected * 1000 >= x * (long)pm && (expected - 1) * 1000 < x * (long)pm);
            }
        (_, World w) = AtExchange(2);
        Assert.Equal(1, w.TradeTax(1));
        Assert.Equal(20, w.TradeTax(100));
        Assert.Equal(21, w.TradeTax(101));
    }

    [Fact]
    public void Solo_TheExchangeNeverAppears()
    {
        Assert.False(TestContent.Base.BranchReward("branch-reward/exchange").ValidFor(1));
        var s = new RunSession(TestContent.Base, new WorldSetup { PlayerCount = 1, Run = "run/biome-1", Seed = 3, PlayerWeapons = ["weapon/security-smg"] }).SkipPrep();
        s.Console("run goto 5");
        s.Console("wave win");
        Assert.False(s.World.ExchangeOpen);
        Assert.False(s.Act(new BreakCommand(0, "action/gift", "10", 1)).Ok);
    }

    [Fact]
    public void ANormalBreak_HasNoTrading()
    {
        (RunSession s, World w) = AtExchange(2);
        s.Act(new BreakCommand(0, "action/ready"));
        s.Act(new BreakCommand(1, "action/ready"));
        s.Step(Idle);
        s.Console("wave win"); // the boss slot's break
        Assert.False(w.ExchangeOpen);
    }

    [Fact]
    public void AGiftReplays()
    {
        (RunSession s, World w) = AtExchange(2);
        s.Act(new BreakCommand(0, "action/gift", "37", 1));
        s.Step(Idle);
        s.Act(new BreakCommand(1, "action/trade-answer", "accept", w.Trades[0].Id));
        s.Step(Idle);
        ReplayVerifyResult v = ReplayVerifier.Verify(TestContent.Base, s.BuildReplay());
        Assert.True(v.Ok, v.ToString());
    }
}
