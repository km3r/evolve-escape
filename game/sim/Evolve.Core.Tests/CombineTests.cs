using Evolve.Core.Replay;
using Evolve.Core.Runs;
using Evolve.Core.Simulation;

namespace Evolve.Core.Tests;

/// <summary>M2 Issue 10: the shared tier damage curve and combining two copies into one tier higher.</summary>
public class CombineTests
{
    private static readonly PlayerCommand[] Idle = new PlayerCommand[SimConstants.MaxPlayers];

    private static float FirstHit(int tier)
    {
        var w = new World(TestContent.Base, new WorldSetup { PlayerCount = 1, PlayerWeapons = ["weapon/security-smg"] });
        w.RemoveWeapon(0, 0);
        w.AddWeapon(0, "weapon/security-smg", tier);
        (float x, float y) = w.Position(0);
        w.SpawnEnemy("enemy/brute", x + 3f, y);
        for (int t = 0; t < 120; t++)
        {
            w.Step(Idle);
            foreach (SimEvent e in w.Events)
                if (e.Type == SimEventType.Hit && e.Amount > 0f) return e.Amount;
        }
        throw new Xunit.Sdk.XunitException("no hit");
    }

    [Fact]
    public void HigherTiers_HitHarder_OnTheSharedCurve()
    {
        float[] curve = TestContent.Base.Combat.TierDamage;
        float t1 = FirstHit(1);
        for (int tier = 2; tier <= 4; tier++)
            Assert.Equal(curve[tier - 1] / curve[0], FirstHit(tier) / t1, 2);
    }

    private static RunSession AtBreak()
    {
        var s = new RunSession(TestContent.Base, new WorldSetup { PlayerCount = 1, PlayerWeapons = ["weapon/security-smg"], Run = "run/test-3" });
        s.Console("wave win");
        return s;
    }

    [Fact]
    public void Combine_TwoCopies_MakesOneTierHigher_AndFreesASlot()
    {
        RunSession s = AtBreak();
        s.Console("give weapon security-smg");
        Assert.Equal(2, s.World.WeaponCount(0));
        Assert.Equal(1, s.World.CombinePartner(0, 0));
        Assert.True(s.Act(new BreakCommand(0, "action/combine", Index: 0)).Ok);
        Assert.Equal(1, s.World.WeaponCount(0));
        Assert.Equal(2, s.World.WeaponAt(0, 0).Tier);
    }

    [Fact]
    public void Combine_FailsWithoutATwin_OrAtTierFour()
    {
        RunSession s = AtBreak();
        s.Console("give weapon railgun");
        ActionResult none = s.Act(new BreakCommand(0, "action/combine", Index: 0));
        Assert.False(none.Ok);
        Assert.Contains("needs a second", none.Reason);

        s.World.AddWeapon(0, "weapon/flare-pistol", 4);
        s.World.AddWeapon(0, "weapon/flare-pistol", 4);
        ActionResult max = s.Act(new BreakCommand(0, "action/combine", Index: 2));
        Assert.False(max.Ok);
        Assert.Contains("already tier 4", max.Reason);
    }

    [Fact]
    public void Combine_AndSellValue_FollowTheTier_AndReplay()
    {
        RunSession s = AtBreak();
        s.Console("give weapon security-smg");
        s.Console("give weapon railgun");
        int t1 = s.World.SellValue(0, 0);
        Assert.True(s.Act(new BreakCommand(0, "action/combine", Index: 0)).Ok);
        Assert.True(s.World.SellValue(0, 0) > t1);
        Assert.True(s.Act(new BreakCommand(0, "action/ready")).Ok);
        for (int t = 0; t < 120; t++) s.Step(Idle);
        Assert.True(ReplayVerifier.Verify(TestContent.Base, s.BuildReplay()).Ok);
    }
}
