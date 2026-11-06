using Evolve.Core.Debug;
using Evolve.Core.Replay;
using Evolve.Core.Runs;
using Evolve.Core.Simulation;

namespace Evolve.Core.Tests;

/// <summary>Fixes from the M2 QA plan (docs/qa/test-plans/m2-build-craft.md): G02, G03, BUG-0004, BUG-0005 (G01 is in RunLoopTests).</summary>
public class QaPlanFixTests
{
    private static readonly PlayerCommand[] Idle = new PlayerCommand[SimConstants.MaxPlayers];

    private static RunSession AtBreak(int currency = 500, ulong seed = 1)
    {
        var s = new RunSession(TestContent.Base, new WorldSetup { PlayerCount = 1, Run = "run/test-3", Seed = seed, PlayerWeapons = ["weapon/security-smg"] });
        s.Console($"give currency {currency}");
        s.Console("wave win");
        Assert.True(s.World.InBreak);
        return s;
    }

    private static (int Index, ShopOffer Offer) FirstWeaponOffer(World w)
    {
        ReadOnlySpan<ShopOffer?> offers = w.ShopOffers(0);
        for (int i = 0; i < offers.Length; i++)
            if (offers[i] is ShopOffer { Kind: ShopOfferKind.Weapon } o) return (i, o);
        return (-1, default!);
    }

    /// <summary>Fill the loadout to the slot count with weapons other than <paramref name="avoid"/>.</summary>
    private static void FillLoadout(RunSession s, string avoid)
    {
        string[] fillers = ["weapon/railgun", "weapon/flare-pistol", "weapon/cryo-grenade", "weapon/tesla-coil", "weapon/bone-saw"];
        foreach (string f in fillers)
        {
            if (s.World.WeaponCount(0) >= s.World.WeaponSlotCount(0)) break;
            if (f == avoid || Enumerable.Range(0, s.World.WeaponCount(0)).Any(i => s.World.Content.WeaponList[s.World.WeaponAt(0, i).Weapon].Id == f)) continue;
            Assert.True(s.Console($"give weapon {f[7..]} 1").Ok);
        }
        Assert.Equal(s.World.WeaponSlotCount(0), s.World.WeaponCount(0));
    }

    [Fact]
    public void G02_BuyingATwin_WithAFullLoadout_CombinesIntoIt()
    {
        for (ulong seed = 1; seed < 20; seed++)
        {
            RunSession s = AtBreak(seed: seed);
            (int index, ShopOffer o) = FirstWeaponOffer(s.World);
            if (index < 0 || o.Id == "weapon/security-smg") continue;
            Assert.True(s.Console($"give weapon {o.Id[7..]} 1 {o.Tier}").Ok);
            FillLoadout(s, o.Id);
            int twin = s.World.BuyCombinesInto(0, index);
            Assert.True(twin >= 0);
            int count = s.World.WeaponCount(0);
            Assert.True(s.Act(new BreakCommand(0, "action/buy", Index: index)).Ok);
            Assert.Equal(count, s.World.WeaponCount(0)); // no new slot used
            Assert.Equal(o.Tier + 1, s.World.WeaponAt(0, twin).Tier);
            return;
        }
        Assert.Fail("no seed stocked a weapon to test with");
    }

    [Fact]
    public void G02_FullLoadout_WithoutATwin_StillSaysSellFirst_AndChargesNothing()
    {
        RunSession s = AtBreak();
        (int index, ShopOffer o) = FirstWeaponOffer(s.World);
        Assert.True(index >= 0);
        FillLoadout(s, o.Id);
        if (Enumerable.Range(0, s.World.WeaponCount(0)).Any(i => s.World.Content.WeaponList[s.World.WeaponAt(0, i).Weapon].Id == o.Id)) return; // the SMG twin case
        int money = s.World.Currency(0);
        ActionResult r = s.Act(new BreakCommand(0, "action/buy", Index: index));
        Assert.False(r.Ok);
        Assert.Contains("no free weapon slot", r.Reason);
        Assert.Equal(money, s.World.Currency(0));
    }

    [Fact]
    public void Bug0004_ItemThatRaisesMaxHp_RaisesCurrentHpByTheSame()
    {
        var w = new World(TestContent.Base, new WorldSetup { PlayerCount = 1, PlayerLoadouts = [["weapon/railgun"]] });
        w.DamagePlayer(0, 15f);
        float hp = w.Hp(0), max = w.MaxHp(0);
        w.GiveItem(0, "item/riot-vest");
        float gain = w.MaxHp(0) - max;
        Assert.True(gain > 0f);
        Assert.Equal(hp + gain, w.Hp(0), 3);
    }

    [Fact]
    public void G03_WaveEnd_RestartsEffectCooldowns_EndsBuffs_ClearsFocus()
    {
        var s = new RunSession(TestContent.Base, new WorldSetup { PlayerCount = 1, Run = "run/test-3", Seed = 3, PlayerWeapons = ["weapon/railgun"] });
        foreach (string m in new[] { "adrenal-serum", "hypertrophy-serum", "reactive-plating", "targeting-eye" }) Assert.True(s.Console($"give mutation {m}").Ok);
        World w = s.World;
        int AreaHitsAfterHurt()
        {
            (float x, float y) = w.Position(0);
            w.SpawnEnemy("enemy/brute", x + 1.5f, y);
            w.DamagePlayer(0, 5f);
            int hits = 0;
            for (int t = 0; t < 2; t++)
            {
                s.Step(Idle);
                hits += w.Events.ToArray().Count(e => e.Type == SimEventType.Hit && e.Owner == 0 && e.Weapon < 0);
            }
            return hits;
        }
        Assert.True(AreaHitsAfterHurt() > 0); // Myo 3 fires; its 90 f cooldown starts; Reactive Plating buffs armor
        float armorBuffed = w.PlayerStat(0, TestContent.Base.Stats.Get("stat/armor")).Value;
        s.Console("wave win");
        Assert.True(s.Act(new BreakCommand(0, "action/ready")).Ok);
        for (int t = 0; t < 5 && w.InBreak; t++) s.Step(Idle); // a quick ready: well inside 90 f
        Assert.False(w.InBreak);
        Assert.True(w.PlayerStat(0, TestContent.Base.Stats.Get("stat/armor")).Value < armorBuffed, "timed buffs ended at wave end");
        Assert.Null(w.FocusOf(0));
        Assert.True(AreaHitsAfterHurt() > 0, "the cooldown restarted at wave end");
    }

    [Fact]
    public void Bug0005_HelpListsGiveMutation()
    {
        var w = new World(TestContent.Base, new WorldSetup { PlayerCount = 1, PlayerLoadouts = [["weapon/railgun"]] });
        Assert.Contains("give mutation", DebugConsole.Execute(w, "help").Output);
    }
}
