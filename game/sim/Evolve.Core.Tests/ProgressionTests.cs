using Evolve.Core.Content;
using Evolve.Core.Replay;
using Evolve.Core.Simulation;

namespace Evolve.Core.Tests;

/// <summary>M2 Issue 3: kill XP to every player, currency pickups, levels and queued picks (core-loop.md, coop.md, Q-052).</summary>
public class ProgressionTests
{
    private static readonly PlayerCommand[] Idle = new PlayerCommand[SimConstants.MaxPlayers];
    private static ProgressionRulesDef Rules => TestContent.Base.Progression;

    private static World Make(int players) => new(TestContent.Base, new WorldSetup
    {
        PlayerCount = players, PlayerWeapons = Enumerable.Repeat("weapon/security-smg", players).ToArray(), Arena = "arena/cellblock-a",
    });

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(4)]
    public void Kill_GivesEveryPlayerScaledXp(int players)
    {
        World w = Make(players);
        int id = w.SpawnEnemy("enemy/brute", 0f, 8f);
        w.KillEnemy(id);
        float expected = TestContent.Base.Enemy("enemy/brute").ThreatCost * Rules.XpPerThreat * Rules.XpMultiplier[players - 1];
        for (int p = 0; p < players; p++) Assert.Equal(expected, w.Xp(p), 3);
    }

    [Fact]
    public void Kill_DropsScaledCurrency_AndTheFractionCarries()
    {
        World w = Make(2); // ×1.25 per kill: crawlers (threat 1) drop 1, 1, 1, 2 … over time
        float total = 0f;
        int dropped = 0;
        for (int i = 0; i < 8; i++)
        {
            w.KillEnemy(w.SpawnEnemy("enemy/crawler", 0f, 9f));
            total += Rules.CurrencyPerThreat * Rules.CurrencyMultiplier[1];
        }
        foreach (PickupState k in w.Pickups) dropped += k.Amount;
        Assert.Equal((int)total, dropped);
    }

    [Fact]
    public void Pickup_GoesToTheNearestPlayer_WhoTouchesIt()
    {
        World w = Make(2);
        (float x0, float y0) = w.Position(0);
        w.SetPlayerPosition(1, x0 + 10f, y0);
        w.KillEnemy(w.SpawnEnemy("enemy/brute", x0 + 1.5f, y0)); // inside P1's magnet, far from P2
        int amount = w.Pickups[0].Amount;
        for (int t = 0; t < 60 && w.Pickups.Length > 0; t++) w.Step(Idle);
        Assert.Empty(w.Pickups.ToArray());
        Assert.Equal(amount, w.Currency(0));
        Assert.Equal(0, w.Currency(1));
    }

    [Fact]
    public void Levels_QueueStatOnOdd_MutationOnEven_InOrder()
    {
        World w = Make(1);
        Assert.Equal(Rules.LevelXpBase, w.XpToNext(0), 3);
        float need = 0f;
        for (int l = 0; l < 3; l++) need += Rules.LevelXpBase + Rules.LevelXpStep * l;
        w.GiveXp(0, need + 1f);
        Assert.Equal(3, w.Level(0));
        Assert.Equal(new[] { new PendingPick(1, PickKind.Stat), new PendingPick(2, PickKind.Mutation), new PendingPick(3, PickKind.Stat) }, w.PendingPicks(0));
        Assert.Equal(1f, w.Xp(0), 3);
    }

    [Fact]
    public void Elites_GiveTripleRewards()
    {
        World a = Make(1), b = Make(1);
        a.KillEnemy(a.SpawnEnemy("enemy/lunger", 0f, 8f));
        b.KillEnemy(b.SpawnElite("enemy/lunger", "elite-trait/armored", 0f, 8f));
        Assert.Equal(a.Xp(0) * Rules.EliteRewardMultiplier, b.Xp(0), 3);
    }

    [Fact]
    public void WaveEnd_PullsInFloorCurrency_SplitEvenly()
    {
        using var c = new TempContent().Pack("p", new()
        {
            ["weapons/w.json"] = TempContent.Weapon("w", damage: 0.01f),
            ["enemies/dummy.json"] = TempContent.Enemy("dummy", extra: ",\"threatCost\":1,\"currency\":7"),
            ["registries/wave-types.json"] = File.ReadAllText(Path.Combine(TestContent.ContentRoot, "base", "registries", "wave-types.json")),
            ["waves/w.json"] = "{\"id\":\"wave/w\",\"display\":\"w\",\"type\":\"wave-type/survive\",\"params\":{\"seconds\":1},"
                + "\"spawns\":{\"pool\":[\"enemy/dummy\"],\"startDelaySeconds\":0,\"minPlayerDistance\":2,\"budget\":{\"threat\":0.001,\"seconds\":1,\"curve\":[0,1],\"eliteChance\":0}}}",
            ["runs/r.json"] = "{\"id\":\"run/r\",\"display\":\"r\",\"waves\":[\"wave/w\",\"wave/w\"]}",
        });
        LoadResult r = c.Load();
        Assert.True(r.Ok, r.Report.ToString());
        var w = new World(r.Content!, new WorldSetup { PlayerCount = 3, PlayerWeapons = ["weapon/w", "weapon/w", "weapon/w"], Run = "run/r" });
        w.KillEnemy(w.SpawnEnemy("enemy/dummy", 15f, 0f)); // 7 × 1.43 = 10 on the floor, far from everyone
        int floor = w.Pickups[0].Amount;
        Assert.True(w.EndWaveNow(win: true));
        Assert.Empty(w.Pickups.ToArray());
        Assert.Equal(floor, w.Currency(0) + w.Currency(1) + w.Currency(2));
        Assert.True(w.Currency(0) - w.Currency(2) is 0 or 1); // even split, the remainder in slot order
    }

    [Fact]
    public void FloorPickups_AreCapped_ByMergingIntoTheOldest()
    {
        World w = Make(1);
        for (int i = 0; i < Rules.MaxFloorPickups + 20; i++) w.KillEnemy(w.SpawnEnemy("enemy/brute", 20f, 12f));
        Assert.Equal(Rules.MaxFloorPickups, w.Pickups.Length);
        int total = 0;
        foreach (PickupState k in w.Pickups) total += k.Amount;
        Assert.Equal((int)((Rules.MaxFloorPickups + 20) * TestContent.Base.Enemy("enemy/brute").ThreatCost * Rules.CurrencyPerThreat * Rules.CurrencyMultiplier[0]), total);
    }

    [Fact]
    public void Console_GivesXpCurrencyAndLevels_AndReplays()
    {
        var s = new RunSession(TestContent.Base, new WorldSetup { PlayerCount = 1, PlayerWeapons = ["weapon/security-smg"] });
        Assert.True(s.Console("give currency 25").Ok);
        Assert.True(s.Console("level").Ok);
        Assert.True(s.Console("give xp 500").Ok);
        Assert.False(s.Console("give xp lots").Ok);
        Assert.Equal(25, s.World.Currency(0));
        Assert.True(s.World.Level(0) >= 2);
        for (int t = 0; t < 30; t++) s.Step(Idle);
        Assert.True(ReplayVerifier.Verify(TestContent.Base, s.BuildReplay()).Ok);
    }
}
