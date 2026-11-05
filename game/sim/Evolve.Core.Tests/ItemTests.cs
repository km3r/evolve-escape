using Evolve.Core.Content;
using Evolve.Core.Replay;
using Evolve.Core.Runs;
using Evolve.Core.Simulation;

namespace Evolve.Core.Tests;

/// <summary>M2 Issue 9: the 10 shop items (items/*.md) and the pieces rule items need.</summary>
public class ItemTests
{
    private static readonly PlayerCommand[] Idle = new PlayerCommand[SimConstants.MaxPlayers];

    [Fact]
    public void AllTenSpecItems_LoadAndAreStocked_TestItemIsNot()
    {
        string[] spec = ["ballistics-chip", "culture-medium", "power-cell", "surgical-steel", "riot-vest", "magnet-glove", "lockbox", "minimalist-kit", "recipe-scanner", "ricochet-rounds"];
        foreach (string id in spec) Assert.True(TestContent.Base.Item("item/" + id).Price > 0, id);
        Assert.Equal(0, TestContent.Base.Item("item/targeting-chip").Price);
    }

    [Fact]
    public void PlainItems_ApplyTheirStats()
    {
        var w = new World(TestContent.Base, new WorldSetup { PlayerCount = 1, PlayerWeapons = ["weapon/security-smg"] });
        StatDef armor = TestContent.Base.Stats.Get("stat/armor"), hp = TestContent.Base.Stats.Get("stat/max-hp");
        float hp0 = w.PlayerStat(0, hp).Value;
        w.GiveItem(0, "item/riot-vest");
        Assert.Equal(2f, w.PlayerStat(0, armor).Value, 3);
        Assert.Equal(hp0 + 8f, w.PlayerStat(0, hp).Value, 3);
    }

    [Fact]
    public void UniqueItems_AreOfferedOnce()
    {
        for (ulong seed = 1; seed <= 40; seed++)
        {
            var s = new RunSession(TestContent.Base, new WorldSetup { PlayerCount = 1, PlayerWeapons = ["weapon/security-smg"], Run = "run/test-3", Seed = seed });
            s.Console("give item lockbox");
            s.Console("wave win");
            foreach (ShopOffer? o in s.World.ShopOffers(0)) Assert.NotEqual("item/lockbox", o?.Id);
        }
    }

    [Fact]
    public void MinimalistKit_ScalesWithEmptySlots_Live()
    {
        var w = new World(TestContent.Base, new WorldSetup { PlayerCount = 1, PlayerWeapons = ["weapon/security-smg"] });
        w.GiveItem(0, "item/minimalist-kit");
        Assert.Equal(0.30f, w.DamageModifiers(0).Increased, 3); // 4 slots, 1 weapon: 3 empty
        w.AddWeapon(0, "weapon/railgun");
        Assert.Equal(0.20f, w.DamageModifiers(0).Increased, 3);
        w.RemoveWeapon(0, 1);
        Assert.Equal(0.30f, w.DamageModifiers(0).Increased, 3);
    }

    [Fact]
    public void AdaptiveCortex_CountsStrainsHeld()
    {
        var w = new World(TestContent.Base, new WorldSetup { PlayerCount = 1, PlayerCharacters = ["character/baseline"] });
        w.GiveMutation(0, "mutation/adaptive-cortex-serum"); // Neural itself: 1 strain
        Assert.Equal(0.03f, w.DamageModifiers(0).Increased, 3);
        w.GiveMutation(0, "mutation/adrenal-serum"); // + Myo
        w.GiveMutation(0, "mutation/coolant-serum"); // + Cryo
        Assert.Equal(0.09f, w.DamageModifiers(0).Increased, 3);
    }

    [Fact]
    public void Lockbox_PaysInterestAtWaveEnd_Capped()
    {
        var s = new RunSession(TestContent.Base, new WorldSetup { PlayerCount = 1, PlayerWeapons = ["weapon/security-smg"], Run = "run/test-3" });
        s.Console("give item lockbox");
        s.Console("give currency 80");
        s.Console("wave win");
        Assert.Equal(88, s.World.Currency(0)); // 10% of 80
        Assert.True(s.Act(new BreakCommand(0, "action/ready")).Ok);
        s.Step(Idle);
        s.Console("give currency 500");
        s.Console("wave win");
        Assert.Equal(88 + 500 + 15, s.World.Currency(0)); // capped at 15
        Assert.True(ReplayVerifier.Verify(TestContent.Base, s.BuildReplay()).Ok);
    }

    [Fact]
    public void RecipeScanner_CutsTheFusionFee_AndReveals()
    {
        var s = new RunSession(TestContent.Base, new WorldSetup { PlayerCount = 1, PlayerWeapons = ["weapon/security-smg"], Run = "run/test-3" });
        s.Console("wave win");
        int full = s.World.FusionFee(0);
        Assert.False(s.World.RevealsRecipes(0));
        s.Console("give item recipe-scanner");
        Assert.Equal((int)MathF.Round(full * 0.6f), s.World.FusionFee(0));
        Assert.True(s.World.RevealsRecipes(0));
    }

    [Fact]
    public void RicochetRounds_BounceProjectileHits_ToANearbyEnemy()
    {
        int Bounced(bool ricochet)
        {
            var w = new World(TestContent.Base, new WorldSetup { PlayerCount = 1, PlayerWeapons = ["weapon/security-smg"] });
            if (ricochet) w.GiveItem(0, "item/ricochet-rounds");
            (float x, float y) = w.Position(0);
            int a = w.SpawnEnemy("enemy/brute", x + 4f, y), b = w.SpawnEnemy("enemy/brute", x + 6f, y + 2f);
            int hitsOnB = 0;
            for (int t = 0; t < 40; t++)
            {
                w.Step(Idle);
                foreach (SimEvent e in w.Events)
                    if (e.Type == SimEventType.Hit && e.EntityId == b) hitsOnB++;
            }
            return hitsOnB;
        }
        Assert.True(Bounced(true) > Bounced(false));
    }
}
