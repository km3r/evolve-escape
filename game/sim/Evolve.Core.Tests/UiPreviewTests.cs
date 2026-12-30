using Evolve.Core.Content;
using Evolve.Core.Replay;
using Evolve.Core.Runs;
using Evolve.Core.Simulation;

namespace Evolve.Core.Tests;

/// <summary>Break-screen previews (ui-ux.md §5.4, §5.8, §9): weapon, combine and fuse previews, and the all-locked reroll (G06).</summary>
public class UiPreviewTests
{
    private static RunSession AtBreak(int currency = 500, params string[] give)
    {
        var s = new RunSession(TestContent.Base, new WorldSetup { PlayerCount = 1, PlayerWeapons = ["weapon/security-smg"], Run = "run/test-3" });
        s.Console($"give currency {currency}");
        s.Console("wave win");
        Assert.True(s.World.InBreak);
        foreach (string line in give) Assert.True(s.Console(line).Ok, line);
        return s;
    }

    [Fact]
    public void Dps_GrowsWithTier_AndWithDamageBonuses()
    {
        RunSession s = AtBreak();
        World w = s.World;
        float t1 = w.EstimateDps(0, "weapon/security-smg", 1), t2 = w.EstimateDps(0, "weapon/security-smg", 2);
        Assert.True(t1 > 0f);
        Assert.True(t2 > t1);
        float before = w.EstimateDps(0, "weapon/security-smg", 1);
        w.GiveItem(0, "item/ballistics-chip"); // firearms +10%
        Assert.True(w.EstimateDps(0, "weapon/security-smg", 1) > before);
    }

    [Fact]
    public void AimedWeapon_IdleDps_IsTheFallbackRate()
    {
        World w = AtBreak().World;
        WeaponPreview p = w.PreviewWeapon(0, "weapon/railgun", 1);
        Assert.Equal(p.Dps * TestContent.Base.Combat.AimFallbackRate, p.IdleDps, 3);
    }

    [Fact]
    public void WeaponPreview_FindsTheTwin_TheBestSameMode_AndOwnedFusionPartners()
    {
        RunSession s = AtBreak(500, "give weapon tesla-coil 1 2");
        WeaponPreview smg = s.World.PreviewWeapon(0, "weapon/security-smg", 1);
        Assert.Equal(0, smg.TwinIndex);
        Assert.False(smg.CombinesOnBuy); // a free slot: it lands as a second copy
        Assert.Contains(smg.BestSameMode, new[] { "Tesla Coil", "Security SMG" }); // an auto weapon you hold
        Assert.True(smg.BestSameModeDps > 0f);

        WeaponPreview rail = s.World.PreviewWeapon(0, "weapon/railgun", 2);
        Assert.Contains(rail.Partners, p => p.PartnerId == "weapon/tesla-coil" && p.OwnedIndex == 1 && p.Recipe.Result == "weapon/coilgun");
        Assert.Equal(-1, rail.TwinIndex);
    }

    [Fact]
    public void WeaponPreview_TwinWithAFullLoadout_CombinesOnBuy()
    {
        RunSession s = AtBreak(500, "give weapon railgun 1", "give weapon tesla-coil 1", "give weapon bone-saw 1");
        Assert.Equal(4, s.World.WeaponCount(0));
        Assert.True(s.World.PreviewWeapon(0, "weapon/security-smg", 1).CombinesOnBuy);
        Assert.False(s.World.PreviewWeapon(0, "weapon/security-smg", 2).CombinesOnBuy); // different tier
    }

    [Fact]
    public void BuildLinks_SayWhatAppliesAndWhyNot()
    {
        RunSession s = AtBreak();
        s.World.GiveItem(0, "item/power-cell");
        s.World.GiveMutation(0, "mutation/hydra-gland");
        IReadOnlyList<BuildLink> drone = s.World.PreviewWeapon(0, "weapon/attack-drone", 1).Links;
        Assert.Contains(drone, l => l.Display == "Power Cell" && l.Applies);
        BuildLink hydra = Assert.Single(drone, l => l.Display == "Hydra Gland");
        Assert.False(hydra.Applies);
        Assert.Contains("aimed", hydra.Reason);
        Assert.Equal("slot:arms", hydra.BodySlot);
    }

    [Fact]
    public void CombinePreview_ShowsTheTierStep_AndBlocksWithoutATwin()
    {
        RunSession s = AtBreak(500, "give weapon security-smg 1");
        CombinePreview c = s.World.PreviewCombine(0, 0);
        Assert.Null(c.Blocked);
        Assert.Equal((1, 2), (c.FromTier, c.ToTier));
        Assert.True(c.DamageRatio > 1f);
        Assert.True(c.SellAfter > c.SellBefore);
        Assert.NotNull(AtBreak().World.PreviewCombine(0, 0).Blocked);
    }

    [Fact]
    public void FusePreview_MatchesTheRealFusion_FeeRefundAndCurrency()
    {
        RunSession s = AtBreak(500, "give weapon railgun 1 4", "give weapon tesla-coil 1 2");
        FusePreview p = s.World.PreviewFuse(0, 1, 2)!;
        Assert.Null(p.Blocked);
        Assert.Equal("weapon/coilgun", p.ResultId);
        Assert.Equal(0, p.Refund); // Q-109: no refund; high-tier parents give feed points instead
        Assert.True(s.Act(new BreakCommand(0, "action/fuse", "2", 1)).Ok);
        Assert.Equal(p.CurrencyAfter, s.World.Currency(0));
    }

    [Fact]
    public void FusePreview_GivesTheReason_BelowTierTwo_AndShortOfTheFee()
    {
        Assert.Contains("T2+", AtBreak(500, "give weapon railgun 1 1", "give weapon tesla-coil 1 2").World.PreviewFuse(0, 1, 2)!.Blocked);
        Assert.Contains("you have 0", AtBreak(0, "give weapon railgun 1 2", "give weapon tesla-coil 1 2").World.PreviewFuse(0, 1, 2)!.Blocked);
        Assert.Null(AtBreak().World.PreviewFuse(0, 0, 0));
    }

    [Fact]
    public void Reroll_WithEveryCardLocked_IsRefused_AndCostsNothing()
    {
        RunSession s = AtBreak();
        for (int i = 0; i < s.World.ShopOffers(0).Length; i++) Assert.True(s.Act(new BreakCommand(0, "action/lock", Index: i)).Ok);
        int before = s.World.Currency(0);
        ulong hash = s.World.ComputeHash();
        ActionResult r = s.Act(new BreakCommand(0, "action/reroll-shop"));
        Assert.False(r.Ok);
        Assert.Equal("all cards locked", r.Reason);
        Assert.Equal(before, s.World.Currency(0));
        Assert.Equal(hash, s.World.ComputeHash());
        Assert.Equal("all cards locked", s.World.WhyCannotRerollShop(0));
        Assert.True(s.Act(new BreakCommand(0, "action/lock", Index: 0)).Ok); // one unlocked card: allowed again
        Assert.Null(s.World.WhyCannotRerollShop(0));
    }
}

/// <summary>The live character select (ui-ux.md §6; Q-089, Q-090).</summary>
public class SelectStateTests
{
    private static SelectState New(params string[] unlocked) =>
        new(TestContent.Base, unlocked.Length > 0 ? unlocked : null, launchSeconds: 3f);

    [Fact]
    public void Roster_HasEveryCharacter_PlusRandom_AndLockedOnesAreRefused()
    {
        SelectState s = New("character/baseline", "character/bulwark");
        Assert.Equal(TestContent.Base.CharacterList.Count + 1, s.Entries);
        int slot = s.Join();
        int locked = s.Roster.ToList().FindIndex(c => s.IsLocked(c));
        Assert.True(locked >= 0);
        for (int k = 0; k < s.Entries && s.Cursor(slot) != locked; k++) s.Move(slot, 1);
        Assert.Equal(locked, s.Cursor(slot));
        Assert.Equal("Locked", s.Confirm(slot).Reason);
        Assert.False(s.IsReady(slot));
    }

    [Fact]
    public void Random_PicksAnUnlockedCharacter()
    {
        SelectState s = New("character/bulwark");
        int slot = s.Join();
        for (int k = 0; k < s.Entries && s.Cursor(slot) != s.RandomIndex; k++) s.Move(slot, 1);
        Assert.Equal(s.RandomIndex, s.Cursor(slot));
        Assert.True(s.Confirm(slot).Ok);
        Assert.Equal(["character/bulwark"], s.Picks);
    }

    [Fact]
    public void Everyone_who_joins_starts_on_a_character_they_can_play()
    {
        SelectState few = New("character/bulwark"), fresh = New();
        for (int p = 0; p < 4; p++)
        {
            Assert.Equal("character/bulwark", few.Shown(few.Join())!.Id);
            Assert.False(fresh.IsLocked(fresh.Shown(fresh.Join())!));
        }
        Assert.Equal(4, Enumerable.Range(0, 4).Select(fresh.Cursor).Distinct().Count());
    }

    [Fact]
    public void Countdown_StartsWhenAllReady_AndAnyChangeCancelsIt()
    {
        SelectState s = New();
        int a = s.Join(), b = s.Join();
        Assert.True(s.Confirm(a).Ok);
        Assert.False(s.Launching);
        Assert.True(s.Confirm(b).Ok);
        Assert.True(s.Launching);
        Assert.False(s.Tick(1f));
        Assert.True(s.Back(b)); // un-ready cancels
        Assert.False(s.Launching);
        Assert.True(s.Confirm(b).Ok);
        s.Join(); // a new join cancels: the newcomer isn't ready
        Assert.False(s.Launching);
        Assert.False(s.SkipCountdown());
    }

    [Fact]
    public void Countdown_RunsOut_AndOnePlayerCanSkipIt()
    {
        SelectState s = New();
        int a = s.Join();
        Assert.True(s.Confirm(a).Ok);
        Assert.False(s.Tick(2.9f));
        Assert.True(s.Tick(0.2f));
        SelectState solo = New();
        solo.Confirm(solo.Join());
        Assert.True(solo.SkipCountdown());
        Assert.True(solo.Tick(0f));
    }

    [Fact]
    public void Leaving_CompactsTheSlots_KeepingPicksAndReady()
    {
        SelectState s = New();
        int a = s.Join(), b = s.Join(), c = s.Join();
        s.Move(c, 1);
        int cursor = s.Cursor(c);
        Assert.True(s.Confirm(c).Ok);
        Assert.True(s.Leave(b));
        Assert.Equal(2, s.Players);
        Assert.True(s.IsReady(1)); // P3 is now P2, still ready on the same character
        Assert.Equal(cursor, s.Cursor(1));
        Assert.False(s.IsJoined(2));
        Assert.Equal(0, a);
    }

    [Fact]
    public void AFifthJoin_IsRefusedWithANotice()
    {
        SelectState s = New();
        for (int i = 0; i < 4; i++) Assert.Equal(i, s.Join());
        Assert.Equal(-1, s.Join());
        Assert.Equal("4 players max", s.Notice);
    }
}
