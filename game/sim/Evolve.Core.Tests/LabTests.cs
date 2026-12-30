using Evolve.Core.Content;
using Evolve.Core.Profile;

namespace Evolve.Core.Tests;

/// <summary>M4 Issue 7: the Lab's purchase rule (<see cref="ProfileRules.Buy"/>), the catalogue, the next goal and NEW (TP-m4-35–41, E10).</summary>
public class LabTests
{
    private static ContentSet C => TestContent.Base;

    private static ProfileData With(int research, params string[] unlocks) => new() { ResearchData = research, Unlocks = unlocks };

    [Fact]
    public void Buy_DeductsUnlocksAndMarksNew()
    {
        BuyResult r = ProfileRules.Buy(With(129), "character/triage", C);
        Assert.True(r.Ok);
        Assert.Equal(80, r.Cost);
        Assert.Equal(49, r.Profile.ResearchData);
        Assert.Contains("character/triage", r.Profile.Unlocks);
        Assert.Contains("character/triage", r.Profile.NewUnlocks);
        Assert.Contains("character/triage", UnlockRules.Available(C, r.Profile)); // selectable next run
        Assert.Contains("mutation/stim-injectors", UnlockRules.Available(C, r.Profile)); // the exclusive follows
    }

    [Fact]
    public void Buy_ExactBalance_LeavesZero_OneShortIsRefused()
    {
        BuyResult exact = ProfileRules.Buy(With(30), "weapon/auto-shotgun", C);
        Assert.True(exact.Ok);
        Assert.Equal(0, exact.Profile.ResearchData);
        ProfileData before = With(29);
        BuyResult shy = ProfileRules.Buy(before, "weapon/auto-shotgun", C);
        Assert.Equal(BuyStatus.Short, shy.Status);
        Assert.Equal(1, shy.Need);
        Assert.Equal("Need 1 more research data", shy.Reason);
        Assert.Same(before, shy.Profile); // nothing changes, never negative
    }

    [Fact]
    public void Buy_RefusesWithTheReason()
    {
        ProfileData p = With(500, "weapon/auto-shotgun", "item/not-installed");
        Assert.Equal(BuyStatus.AlreadyUnlocked, ProfileRules.Buy(p, "weapon/auto-shotgun", C).Status);
        Assert.Equal(BuyStatus.ChallengeOnly, ProfileRules.Buy(p, "character/sightline", C).Status);
        Assert.Equal(BuyStatus.ChallengeOnly, ProfileRules.Buy(p, "mutation/hypothermic-serum", C).Status);
        Assert.Equal("Unlocked by a challenge · see CHALLENGES", ProfileRules.Buy(p, "character/sightline", C).Reason);
        Assert.Equal(BuyStatus.Unknown, ProfileRules.Buy(p, "item/not-installed", C).Status); // dormant (Q-102)
        Assert.Equal(BuyStatus.Unknown, ProfileRules.Buy(p, "item/nothing", C).Status);
        Assert.Equal(BuyStatus.Unknown, ProfileRules.Buy(p, "challenge/cold-storage", C).Status); // not lockable content
        Assert.Equal(BuyStatus.StartsUnlocked, ProfileRules.Buy(p, "character/baseline", C).Status);
        Assert.Equal(BuyStatus.StartsUnlocked, ProfileRules.Buy(p, "mutation/stim-injectors", C).Status); // follows Triage, not bought
        Assert.Equal(BuyStatus.ReadOnly, ProfileRules.Buy(p, "character/triage", C, readOnly: true).Status);
        Assert.All(new[] { "weapon/auto-shotgun", "character/sightline", "item/nothing", "character/baseline" },
            id => Assert.Equal(500, ProfileRules.Buy(p, id, C).Profile.ResearchData));
    }

    [Fact]
    public void TwoDevicesConfirmingTheSameCard_BuyOnce()
    {
        BuyResult first = ProfileRules.Buy(With(100), "item/minimalist-kit", C);
        BuyResult second = ProfileRules.Buy(first.Profile, "item/minimalist-kit", C);
        Assert.True(first.Ok);
        Assert.Equal(BuyStatus.AlreadyUnlocked, second.Status);
        Assert.Equal(65, second.Profile.ResearchData);
    }

    [Fact]
    public void Purchase_IsAtomic_ASaveFailureSpendsNothing()
    {
        ProfileData p = With(100);
        ProfileData? stored = null;
        BuyResult ok = LabRules.Purchase(C, p, "item/ricochet-rounds", next => { stored = next; return true; });
        Assert.True(ok.Ok);
        Assert.Same(ok.Profile, stored);
        Assert.Equal(55, stored!.ResearchData);

        BuyResult refused = LabRules.Purchase(C, p, "item/ricochet-rounds", _ => false);
        Assert.Equal(BuyStatus.SaveFailed, refused.Status);
        Assert.Same(p, refused.Profile);
        Assert.Equal("Couldn't save · nothing was spent", refused.Reason);
        BuyResult thrown = LabRules.Purchase(C, p, "item/ricochet-rounds", _ => throw new IOException("disk full"));
        Assert.Equal(BuyStatus.SaveFailed, thrown.Status);
        Assert.Same(p, thrown.Profile);
        bool called = false;
        Assert.Equal(BuyStatus.Short, LabRules.Purchase(C, With(1), "item/ricochet-rounds", _ => called = true).Status);
        Assert.False(called); // a refused purchase never saves
    }

    [Fact]
    public void Purchase_ThroughTheStore_SavesAtOnce()
    {
        string dir = Path.Combine(Path.GetTempPath(), "evolve-lab-" + Guid.NewGuid().ToString("N"));
        string path = Path.Combine(dir, "profile.json");
        try
        {
            BuyResult r = LabRules.Purchase(C, With(90), "character/triage", next => ProfileStore.Save(path, next));
            Assert.True(r.Ok);
            ProfileData loaded = ProfileStore.Load(path, C).Profile;
            Assert.Equal(10, loaded.ResearchData);
            Assert.Contains("character/triage", loaded.Unlocks);
            Assert.Contains("character/triage", loaded.NewUnlocks);
        }
        finally
        {
            if (Directory.Exists(dir)) Directory.Delete(dir, true);
        }
    }

    [Fact]
    public void Catalog_TabsInKindOrder_SortedAffordableShortChallengeUnlocked()
    {
        ProfileData p = With(40, "item/minimalist-kit") with { NewUnlocks = ["item/minimalist-kit"] };
        IReadOnlyList<LabTab> tabs = LabRules.Catalog(C, p);
        Assert.Equal(LabRules.Kinds, tabs.Select(t => t.Kind));
        LabTab subjects = tabs[0];
        Assert.Equal(["character/meltdown", "character/triage", "character/twin", "character/swarm-host", "character/breaker", "character/carrier", "character/sightline", "character/the-gambler"], subjects.Entries.Select(e => e.Id));
        Assert.Equal((LabState.Short, 40), (subjects.Entries[0].State, subjects.Entries[0].Need));
        Assert.Equal(Enumerable.Repeat(LabState.Challenge, 4), subjects.Entries.Skip(4).Select(e => e.State));
        Assert.Equal("challenge/steady-hand", subjects.Entries[6].Challenge);
        LabTab mutations = tabs[2];
        Assert.Equal(8, mutations.Locked); // seven 25s + Hypothermic; exclusives follow their character (no cards)
        Assert.Equal(LabState.Challenge, mutations.Entries[^1].State);
        Assert.DoesNotContain(mutations.Entries, e => e.Id is "mutation/stim-injectors" or "mutation/spotter-lens");
        LabTab items = tabs[3];
        Assert.Equal(["item/ricochet-rounds", "item/minimalist-kit"], items.Entries.Select(e => e.Id)); // short before unlocked
        Assert.Equal((LabState.Unlocked, true), (items.Entries[1].State, items.Entries[1].IsNew));
        Assert.Equal(1, items.Locked);
        Assert.Equal(8, LabRules.Affordable(C, p)); // auto-shotgun 30 + the seven 25 serums
        Assert.Equal(18, LabRules.Locked(C, p)); // 8 subjects + 1 weapon + 8 mutations + 1 item
    }

    [Fact]
    public void Catalog_FreshProfile_EveryCardNeedsResearch_DormantInvisible()
    {
        IReadOnlyList<LabTab> tabs = LabRules.Catalog(C, With(0, "weapon/gone"));
        Assert.All(tabs.SelectMany(t => t.Entries), e => Assert.True(e.State is LabState.Short or LabState.Challenge));
        Assert.DoesNotContain(tabs.SelectMany(t => t.Entries), e => e.Id == "weapon/gone");
        Assert.Equal(0, LabRules.Affordable(C, With(0)));
        Assert.Equal(19, LabRules.Locked(C, With(0))); // 8 subjects, 1 weapon, 8 mutations, 2 items
    }

    [Fact]
    public void NextGoal_CheapestAffordable_ElseNearest_ElseNothing()
    {
        NextGoal afford = LabRules.Next(C, With(25))!;
        Assert.True(afford.Affordable);
        Assert.StartsWith("Next: ", afford.Text);
        Assert.EndsWith("· ready in the LAB (and 6 more)", afford.Text); // the seven 25 serums
        NextGoal shy = LabRules.Next(C, With(10))!;
        Assert.False(shy.Affordable);
        Assert.EndsWith(", 15 more", shy.Text);
        string[] everything = [.. LabRules.Catalog(C, With(0)).SelectMany(t => t.Entries).Where(e => e.Cost > 0).Select(e => e.Id)];
        Assert.Null(LabRules.Next(C, With(0, everything)));
    }

    [Fact]
    public void MarkSeen_ClearsOnlyThoseIds()
    {
        ProfileData p = new() { NewUnlocks = ["character/triage", "item/gone", "weapon/auto-shotgun"] };
        ProfileData seen = LabRules.MarkSeen(p, ["character/triage"]);
        Assert.Equal(["item/gone", "weapon/auto-shotgun"], seen.NewUnlocks);
        Assert.Same(seen, LabRules.MarkSeen(seen, ["character/triage"]));
        Assert.Equal(["weapon/auto-shotgun"], LabRules.NewInstalled(C, seen)); // a dormant NEW is kept but never shown
    }
}
