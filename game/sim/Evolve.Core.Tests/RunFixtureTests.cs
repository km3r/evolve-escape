using Evolve.Core.Content;
using Evolve.Core.Replay;
using Evolve.Core.Runs;
using Evolve.Core.Simulation;

namespace Evolve.Core.Tests;

/// <summary>
/// A test run over the base content (QA review: the Special shop's "this break only" and the wave-end reward order
/// can't be reached in Biome 1, where the boss follows the Special shop). Slots: Survive → choice (Purge + Special shop,
/// default · Survive + Extra money) → Survive → Survive.
/// </summary>
public class RunFixtureTests
{
    private static readonly PlayerCommand[] Idle = new PlayerCommand[SimConstants.MaxPlayers];

    private static readonly Lazy<ContentSet> Content = new(() =>
    {
        string root = Path.Combine(Path.GetTempPath(), "evolve-tests", "runfix-" + Guid.NewGuid().ToString("N"));
        string from = Path.Combine(TestContent.ContentRoot, "base");
        foreach (string file in Directory.GetFiles(from, "*", SearchOption.AllDirectories))
        {
            string dest = Path.Combine(root, "base", Path.GetRelativePath(from, file));
            Directory.CreateDirectory(Path.GetDirectoryName(dest)!);
            File.Copy(file, dest);
        }
        string pack = Path.Combine(root, "test-run");
        Directory.CreateDirectory(Path.Combine(pack, "biomes"));
        Directory.CreateDirectory(Path.Combine(pack, "runs"));
        File.WriteAllText(Path.Combine(pack, "pack.json"), "{\"id\":\"test-run\",\"version\":\"0.1.0\",\"contentFormat\":1,\"dependsOn\":[\"base\"]}");
        File.WriteAllText(Path.Combine(pack, "biomes", "fixture.json"),
            "{\"id\":\"biome/fixture\",\"display\":\"Fixture\",\"arena\":\"arena/cellblock-a\",\"slots\":[" +
            "{\"wave\":\"wave/cellblock-survive\"}," +
            "{\"branches\":[{\"wave\":\"wave/cellblock-purge\",\"reward\":\"branch-reward/special-shop\",\"default\":true}," +
            "{\"wave\":\"wave/cellblock-survive\",\"reward\":\"branch-reward/extra-money\"}]}," +
            "{\"wave\":\"wave/cellblock-survive\"},{\"wave\":\"wave/cellblock-survive\"}]}");
        File.WriteAllText(Path.Combine(pack, "runs", "fixture.json"), "{\"id\":\"run/fixture\",\"display\":\"Fixture\",\"biomes\":[\"biome/fixture\"]}");
        File.WriteAllText(Path.Combine(root, "manifest.json"), "{\"format\":1,\"packs\":[\"base\",\"test-run\"]}");
        LoadResult r = ContentLoader.Load(root);
        if (!r.Ok) throw new InvalidOperationException("fixture failed to load:\n" + r.Report);
        return r.Content!;
    });

    private static RunSession Run()
    {
        var s = new RunSession(Content.Value, new WorldSetup { PlayerCount = 1, Run = "run/fixture", Seed = 5, PlayerWeapons = ["weapon/security-smg"] });
        s.Console("god all on");
        return s;
    }

    private static void ReadyAndStep(RunSession s)
    {
        Assert.True(s.Act(new BreakCommand(0, "action/ready")).Ok);
        s.Step(Idle);
        Assert.False(s.World.InBreak);
    }

    [Fact]
    public void TheSpecialShop_LastsOneBreak_AndALockedFifthCardDoesNotCarryOver()
    {
        RunSession s = Run();
        Assert.True(s.Console("wave win").Ok); // break before the choice
        int normalOffers = s.World.ShopOffers(0).Length;
        Assert.True(s.Act(new BreakCommand(0, "action/vote", Index: 0)).Ok); // Purge + Special shop
        ReadyAndStep(s);
        Assert.True(s.Console("wave win").Ok);
        Assert.True(s.World.SpecialShopOpen);
        Assert.Equal(normalOffers + 1, s.World.ShopOffers(0).Length);
        int specialFee = s.World.FusionFee(0);
        Assert.True(s.Act(new BreakCommand(0, "action/lock", Index: s.World.ShopOffers(0).Length - 1)).Ok);
        ReadyAndStep(s);
        Assert.True(s.Console("wave win").Ok); // the next, ordinary break
        Assert.False(s.World.SpecialShopOpen);
        Assert.Equal(normalOffers, s.World.ShopOffers(0).Length);
        Assert.True(s.World.FusionFee(0) > specialFee, "the fusion discount is gone");
    }

    [Fact]
    public void AFailedSpecialShopWave_OpensTheNormalShop()
    {
        RunSession s = Run();
        Assert.True(s.Console("wave win").Ok);
        s.Act(new BreakCommand(0, "action/vote", Index: 0));
        ReadyAndStep(s);
        Assert.True(s.Console("drop weapon 1").Ok);
        Assert.True(s.Console("wave time 99.9").Ok); // the Purge's hard limit is 100 s
        TestSteps.Until(s, () => s.World.InBreak, 60, "the hard limit");
        Assert.True(s.World.WaveTimedOut);
        Assert.False(s.World.SpecialShopOpen);
    }

    [Fact]
    public void WaveEndOrder_LockboxInterestSeesTheBranchReward()
    {
        RunSession s = Run();
        Assert.True(s.Console("give item lockbox").Ok);
        Assert.True(s.Console("wave win").Ok);
        Assert.True(s.Act(new BreakCommand(0, "action/vote", Index: 1)).Ok); // Survive + Extra money
        ReadyAndStep(s);
        int need = 105 - s.World.Currency(0);
        if (need > 0) Assert.True(s.Console($"give currency {need}").Ok);
        int before = s.World.Currency(0);
        int amount = GrantCurrencyReward.AmountAt((GrantCurrencyRewardParams)Content.Value.BranchReward("branch-reward/extra-money").Params, s.World.PriceWave);
        Assert.True(s.Console("wave win").Ok);
        int interest = Math.Min(15, (int)MathF.Floor((before + amount) * 0.1f)); // step 5 (on-wave-end) after step 2b
        Assert.Equal(before + amount + interest, s.World.Currency(0));
    }

    [Fact]
    public void TheSpecialShop_AlwaysOffersAnUncommonItem_WhenItOffersItems()
    {
        int shopsWithItems = 0;
        for (ulong seed = 1; seed <= 30; seed++)
        {
            var s = new RunSession(Content.Value, new WorldSetup { PlayerCount = 1, Run = "run/fixture", Seed = seed, PlayerWeapons = ["weapon/security-smg"] });
            s.Console("god all on");
            s.Console("wave win");
            s.Act(new BreakCommand(0, "action/vote", Index: 0));
            ReadyAndStep(s);
            s.Console("wave win");
            Assert.True(s.World.SpecialShopOpen);
            var items = s.World.ShopOffers(0).ToArray().Where(o => o is ShopOffer { Kind: ShopOfferKind.Item }).Select(o => Content.Value.Item(o!.Value.Id)).ToList();
            if (items.Count == 0) continue;
            shopsWithItems++;
            Assert.Contains(items, it => it.Rarity >= 2);
        }
        Assert.True(shopsWithItems > 0);
    }

    [Fact]
    public void TheFixtureRun_ReplaysBitForBit()
    {
        RunSession s = Run();
        s.Console("wave win");
        s.Act(new BreakCommand(0, "action/vote", Index: 0));
        ReadyAndStep(s);
        for (int t = 0; t < 600; t++) s.Step(Idle);
        ReplayVerifyResult v = ReplayVerifier.Verify(Content.Value, s.BuildReplay());
        Assert.True(v.Ok, v.ToString());
    }
}
