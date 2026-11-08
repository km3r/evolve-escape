using Evolve.Core.Content;
using Evolve.Core.Effects;
using Evolve.Core.Replay;
using Evolve.Core.Runs;
using Evolve.Core.Simulation;

namespace Evolve.Core.Tests;

/// <summary>M3 Issue 9: choice points, votes, valid branches and branch rewards (branch-rewards.md).</summary>
public class ChoicePointTests
{
    private static readonly PlayerCommand[] Idle = new PlayerCommand[SimConstants.MaxPlayers];

    private static RunSession Biome1(int players = 1, ulong seed = 3)
    {
        var s = new RunSession(TestContent.Base, new WorldSetup { PlayerCount = players, Run = "run/biome-1", Seed = seed,
                                                              PlayerWeapons = Enumerable.Repeat("weapon/security-smg", players).ToArray() });
        s.Console("god all on");
        return s;
    }

    /// <summary>Win the running wave; the break opens.</summary>
    private static void Win(RunSession s)
    {
        Assert.True(s.Console("wave win").Ok);
        Assert.True(s.World.InBreak);
    }

    private static void ReadyAll(RunSession s)
    {
        for (int p = 0; p < SimConstants.MaxPlayers; p++)
            if (s.World.IsActive(p)) Assert.True(s.Act(new BreakCommand(p, "action/ready")).Ok);
        s.Step(Idle);
        Assert.False(s.World.InBreak);
    }

    /// <summary>Play to the break before the first choice slot (slot 2).</summary>
    private static RunSession AtFirstChoice(int players = 1, ulong seed = 3)
    {
        RunSession s = Biome1(players, seed);
        Win(s);
        ReadyAll(s);
        Win(s);
        Assert.Equal(2, s.World.VoteSlot);
        return s;
    }

    /// <summary>Play to the break before the second choice slot (slot 5), the first choice on its default.</summary>
    private static RunSession AtSecondChoice(int players = 1)
    {
        RunSession s = AtFirstChoice(players);
        Assert.True(s.Console("branch force 3").Ok); // everyone votes the default (no 2P+ grace)
        ReadyAll(s);
        for (int i = 0; i < 2; i++) { Win(s); ReadyAll(s); } // slots 2, 3
        Win(s); // slot 4
        Assert.Equal(5, s.World.VoteSlot);
        return s;
    }

    [Fact]
    public void Solo_TheExchangeBranchNeverShows_TwoPlayersSeeIt()
    {
        Assert.Equal([0, 1, 2], AtFirstChoice(1).World.ValidBranches(2)); // Choice 1: Hunt, Lockdown, Survive (containment.md)
        Assert.Equal([0, 1], AtSecondChoice(1).World.ValidBranches(5));   // Choice 2: the Exchange Hunt is 2P+ only
        Assert.Equal([0, 1, 2], AtSecondChoice(2).World.ValidBranches(5));
        RunSession s = AtSecondChoice(1);
        Assert.False(s.Act(new BreakCommand(0, "action/vote", Index: 2)).Ok); // hidden means unvotable
    }

    [Fact]
    public void NoVotes_PlayTheDefaultBranch()
    {
        RunSession s = AtFirstChoice();
        ReadyAll(s);
        Assert.Equal(2, s.World.ChosenBranch(2)); // Survive + Normal is Choice 1's default
        Assert.Equal("wave/cellblock-survive-c1", s.World.Wave!.Value.Id);
    }

    [Fact]
    public void AVote_PicksTheBranch_AndItsRewardIsPaidOnce_WhenTheWaveIsWon()
    {
        RunSession s = AtFirstChoice();
        Assert.True(s.Act(new BreakCommand(0, "action/vote", Index: 1)).Ok);
        Assert.Equal(1, s.World.VoteOf(0));
        ReadyAll(s);
        Assert.Equal(1, s.World.ChosenBranch(2));
        Assert.Equal("wave/checkpoint-lockdown", s.World.Wave!.Value.Id);
        int before = s.World.Currency(0);
        Win(s);
        int amount = GrantCurrencyReward.AmountAt((GrantCurrencyRewardParams)TestContent.Base.BranchReward("branch-reward/extra-money").Params, 3);
        Assert.Equal(25, amount);
        int bonus = 6; // the Lockdown won at once also pays its fast-clear bonus (wave 3, Q-099)
        Assert.Equal(before + amount + bonus, s.World.Currency(0));
        ReadyAll(s);
        Win(s); // the mini-boss slot: no branch reward again (and no time bonus: a boss wave has none)
        Assert.Equal(before + amount + bonus, s.World.Currency(0));
    }

    [Fact]
    public void AWaveFailedAtItsHardLimit_LosesTheReward()
    {
        RunSession s = AtFirstChoice();
        s.Act(new BreakCommand(0, "action/vote", Index: 1)); // Lockdown + Extra money; a 110 s hard limit
        ReadyAll(s);
        Assert.True(s.Console("drop weapon 1").Ok); // unarmed: the vents never shut, so the hard limit hits
        int before = s.World.Currency(0);
        for (int t = 0; t < 120 * SimConstants.TickRate && !s.World.InBreak; t++) s.Step(Idle);
        Assert.True(s.World.InBreak);
        Assert.True(s.World.WaveTimedOut);
        Assert.True(s.World.Currency(0) - before < 25, "no Extra money for a failed wave"); // stray kills (bursts) may drop a little
    }

    [Fact]
    public void ATie_IsRandom_ButTheSameForTheSameSeed()
    {
        int Chosen(ulong seed)
        {
            RunSession s = AtFirstChoice(2, seed);
            s.Act(new BreakCommand(0, "action/vote", Index: 0));
            s.Act(new BreakCommand(1, "action/vote", Index: 1));
            ReadyAll(s);
            return s.World.ChosenBranch(2);
        }
        var results = new HashSet<int>();
        for (ulong seed = 1; seed <= 12; seed++)
        {
            int a = Chosen(seed);
            Assert.Equal(a, Chosen(seed));
            results.Add(a);
        }
        Assert.Equal([0, 1], results.OrderBy(x => x));
    }

    [Fact]
    public void ExtraXp_AndBonusItem_PayAfterTheirWave()
    {
        RunSession s = AtFirstChoice();
        Assert.True(s.Act(new BreakCommand(0, "action/vote", Index: 0)).Ok); // Choice 1: Hunt + Bonus item
        ReadyAll(s);
        int items = s.World.Items(0).Count;
        Win(s);
        // the item pick waits after any level-ups
        for (int guard = 0; guard < 10 && s.World.CurrentOffer(0) is PickOffer o && o.Kind != PickKind.Item; guard++)
            Assert.True(s.Act(new BreakCommand(0, "action/pick", Index: 0)).Ok);
        PickOffer offer = s.World.CurrentOffer(0)!;
        Assert.Equal(PickKind.Item, offer.Kind);
        Assert.Equal(3, offer.Cards.Count);
        Assert.False(s.Act(new BreakCommand(0, "action/reroll-pick")).Ok);
        Assert.True(s.Act(new BreakCommand(0, "action/pick", Index: 0)).Ok);
        Assert.Equal(items + 1, s.World.Items(0).Count);
    }

    [Fact]
    public void BonusItemCards_AlwaysIncludeAnUncommonOrBetter()
    {
        for (ulong seed = 1; seed <= 25; seed++)
        {
            RunSession s = AtFirstChoice(1, seed);
            s.Act(new BreakCommand(0, "action/vote", Index: 0)); // Hunt + Bonus item
            ReadyAll(s);
            Win(s);
            for (int guard = 0; guard < 10 && s.World.CurrentOffer(0) is PickOffer o && o.Kind != PickKind.Item; guard++)
                s.Act(new BreakCommand(0, "action/pick", Index: 0));
            PickOffer offer = s.World.CurrentOffer(0)!;
            Assert.Equal(PickKind.Item, offer.Kind);
            Assert.Contains(offer.Cards, c => TestContent.Base.Item(c.Id).Rarity >= 2);
        }
    }

    [Fact]
    public void ExtraXp_GrantsAShareOfTheNextLevel()
    {
        RunSession s = AtFirstChoice();
        ReadyAll(s);
        for (int i = 0; i < 2; i++) { Win(s); ReadyAll(s); }
        Win(s);
        ReadyAll(s); // slot 5 default = Extra XP
        int level = s.World.Level(0);
        float xp = s.World.Xp(0), toNext = s.World.XpToNext(0);
        Win(s);
        float gained = s.World.Level(0) > level ? toNext - xp + s.World.Xp(0) : s.World.Xp(0) - xp;
        Assert.True(gained >= 0.6f * toNext - 1f, $"gained {gained} of {toNext}");
    }

    [Fact]
    public void ChoiceRun_ReplaysBitForBit()
    {
        RunSession s = AtFirstChoice(2);
        s.Act(new BreakCommand(0, "action/vote", Index: 1));
        s.Act(new BreakCommand(1, "action/vote", Index: 2));
        ReadyAll(s);
        for (int t = 0; t < 200; t++) s.Step(Idle);
        Win(s);
        ReplayVerifyResult v = ReplayVerifier.Verify(TestContent.Base, s.BuildReplay());
        Assert.True(v.Ok, v.ToString());
    }

    [Fact]
    public void EveryRewardAndCondition_PassesItsContract()
    {
        PluginRegistry plugins = PluginRegistry.CreateDefault();
        Assert.Contains(plugins.BranchRewards, r => r.Id == "reward/grant-currency");
        foreach (CompiledBranchReward r in TestContent.Base.BranchRewardList)
        {
            Assert.StartsWith("branch-reward/", r.Def.Id);
            Assert.StartsWith("reward/", r.Logic.Id);
            Assert.IsType(r.Logic.ParamsType, r.Params);
        }
        Assert.False(TestContent.Base.BranchReward("branch-reward/exchange").ValidFor(1));
        Assert.True(TestContent.Base.BranchReward("branch-reward/exchange").ValidFor(2));
    }

    [Theory]
    [InlineData("{\"wave\":\"wave/w\",\"reward\":\"branch-reward/nope\"},{\"wave\":\"wave/w\"}", "unknown branch reward")]
    [InlineData("{\"wave\":\"wave/w\",\"reward\":\"branch-reward/normal\"},{\"wave\":\"wave/w\",\"reward\":\"branch-reward/normal\"}", "same reward")]
    [InlineData("{\"wave\":\"wave/w\",\"default\":true},{\"wave\":\"wave/w\",\"default\":true}", "one default")]
    public void BadChoiceSlots_AreListed(string branches, string expected)
    {
        using var c = new TempContent().Pack("p", new()
        {
            ["weapons/w.json"] = TempContent.Weapon("w"),
            ["enemies/dummy.json"] = TempContent.Enemy("dummy"),
            ["registries/wave-types.json"] = File.ReadAllText(Path.Combine(TestContent.ContentRoot, "base", "registries", "wave-types.json")),
            ["registries/branch-rewards.json"] = File.ReadAllText(Path.Combine(TestContent.ContentRoot, "base", "registries", "branch-rewards.json")),
            ["waves/w.json"] = "{\"id\":\"wave/w\",\"display\":\"w\",\"type\":\"wave-type/survive\",\"params\":{\"seconds\":1},"
                + "\"spawns\":{\"pool\":[\"enemy/dummy\"],\"budget\":{\"threat\":1,\"seconds\":1,\"curve\":[0,1]}}}",
            ["biomes/b.json"] = "{\"id\":\"biome/b\",\"display\":\"b\",\"slots\":[{\"wave\":\"wave/w\"},{\"branches\":[" + branches + "]}]}",
            ["runs/r.json"] = "{\"id\":\"run/r\",\"display\":\"r\",\"biomes\":[\"biome/b\"]}",
        });
        LoadResult r = c.Load();
        Assert.False(r.Ok);
        Assert.Contains(expected, r.Report.ToString());
    }

    [Fact]
    public void TwoPlayers_ReadyWithAMissingVote_GetTheGrace_ThenItResolves()
    {
        RunSession s = AtFirstChoice(2);
        s.Act(new BreakCommand(0, "action/vote", Index: 1));
        s.Act(new BreakCommand(0, "action/ready"));
        s.Act(new BreakCommand(1, "action/ready")); // P2 readies without voting
        s.Step(Idle);
        Assert.True(s.World.InBreak, "the grace holds the break");
        Assert.True(s.World.VoteGraceTicksLeft > 0);
        int grace = (int)(TestContent.Base.Run("run/biome-1").VoteGraceSeconds * SimConstants.TickRate);
        for (int t = 0; t < grace + 2 && s.World.InBreak; t++) s.Step(Idle);
        Assert.False(s.World.InBreak);
        Assert.Equal(1, s.World.ChosenBranch(2)); // P1's vote is the only one cast
    }

    [Fact]
    public void TheGrace_EndsAsSoonAsEveryoneHasVoted()
    {
        RunSession s = AtFirstChoice(2);
        s.Act(new BreakCommand(0, "action/ready"));
        s.Act(new BreakCommand(1, "action/ready"));
        s.Step(Idle);
        Assert.True(s.World.InBreak);
        s.Act(new BreakCommand(0, "action/vote", Index: 1));
        s.Act(new BreakCommand(1, "action/vote", Index: 1));
        s.Step(Idle);
        Assert.False(s.World.InBreak);
        Assert.Equal(1, s.World.ChosenBranch(2));
    }

    [Fact]
    public void Solo_HasNoGrace()
    {
        RunSession s = AtFirstChoice(1);
        s.Act(new BreakCommand(0, "action/ready"));
        s.Step(Idle);
        Assert.False(s.World.InBreak);
    }

    [Fact]
    public void SpecialShop_HasMoreCards_ARecipeCard_AndCheaperFusion_ForThatBreakOnly()
    {
        RunSession s = AtSecondChoice();
        int normalFee = s.World.FusionFee(0);
        Assert.Equal(4, s.World.ShopOffers(0).Length);
        Assert.True(s.Act(new BreakCommand(0, "action/vote", Index: 1)).Ok); // Lockdown (hardened) + Special shop
        ReadyAll(s);
        Assert.True(s.Console("give weapon railgun 1 2").Ok); // a tier-2 Railgun: its partner (Tesla Coil) should be stocked
        Win(s);
        Assert.True(s.World.SpecialShopOpen);
        Assert.Equal(5, s.World.ShopOffers(0).Length);
        Assert.Contains(s.World.ShopOffers(0).ToArray(), o => o is ShopOffer { Id: "weapon/tesla-coil" } so && so.Tier >= 2);
        Assert.True(s.World.FusionFee(0) < normalFee); // inflation rises a little; the discount is much bigger
        ReadyAll(s);
        Assert.True(s.Console("wave win").Ok); // the boss slot: the run is won, no break
        Assert.Equal(RunPhase.Won, s.World.Run!.Value.Phase);
        Assert.False(s.World.SpecialShopOpen);
    }
}
