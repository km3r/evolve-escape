using Evolve.Core.Content;
using Evolve.Core.Debug;
using Evolve.Core.Simulation;

namespace Evolve.Core.Tests;

/// <summary>
/// N1 Issue 24, elements pass 1 (interactions.md §16.4–§16.6): the reaction base floor, corrode's per-stack Weaken and
/// its slot cap, the jolt numbers, the ally-combo owner mask, the StatusAdded event and the element-complement affinity.
/// </summary>
public class ElementsPassTests
{
    private static readonly PlayerCommand[] Idle = new PlayerCommand[SimConstants.MaxPlayers];

    private static World Make(params EnemySpawn[] enemies)
    {
        // Players far from the enemies, so only the test's applications act.
        var w = new World(TestContent.Base, new WorldSetup
        {
            PlayerCount = 4, PlayerWeapons = ["weapon/security-smg", "weapon/security-smg", "weapon/security-smg", "weapon/security-smg"], Enemies = enemies,
        });
        for (int p = 0; p < 4; p++) w.SetPlayerPosition(p, -20f + p, -14f);
        return w;
    }

    private static float Hp(World w, int id) => w.FindEnemy(id)!.Value.Hp;
    private const float BruteArmor = 1f - 5f / 20f; // brute armor 5 (the damage formula's armor factor)

    [Fact]
    public void Data_MatchesThe165Proposal()
    {
        ContentSet c = TestContent.Base;
        StatusDef Status(string id) => c.Statuses[c.StatusIndex(id)];
        Assert.Equal(0.10f, Status("status/chill").SlowPerStack, 3);
        Assert.Equal(0.03f, Status("status/corrode").VulnerabilityPerStack, 3);
        Assert.Equal(10f, c.ReactionBaseFloor);
        Assert.Equal(1.0f, c.Reactions.Single(r => r.Id == "reaction/thermal-shock").DamageFraction, 3);
        Assert.All(c.Elements, e => Assert.False(string.IsNullOrWhiteSpace(e.Verb) || string.IsNullOrWhiteSpace(e.Blurb), $"{e.Id} needs verb and blurb"));
    }

    [Fact]
    public void ReactionFloor_LiftsAWeakRootTrigger_ToTheFloor()
    {
        World w = Make(new EnemySpawn("enemy/brute", 15f, 10f));
        int id = w.Enemies[0].Id;
        w.ApplyStatusFromHit(id, "status/burn", owner: 0, stacks: 1, hitDamage: 2f);
        float hp = Hp(w, id);
        w.ApplyStatusFromHit(id, "status/chill", owner: 0, stacks: 1, hitDamage: 2f); // Thermal shock, 1.0 × base
        Assert.Contains(w.Events, e => e.Type == SimEventType.Reaction && w.Content.Reactions[(int)e.Amount].Id == "reaction/thermal-shock");
        Assert.Equal(hp - 1.0f * 10f * BruteArmor, Hp(w, id), 2); // base = max(2, 10 × T1 1.0)
    }

    [Fact]
    public void ReactionFloor_NeverLowersAStrongHit()
    {
        World w = Make(new EnemySpawn("enemy/brute", 15f, 10f));
        int id = w.Enemies[0].Id;
        w.ApplyStatusFromHit(id, "status/burn", owner: 0, stacks: 1, hitDamage: 30f);
        float hp = Hp(w, id);
        w.ApplyStatusFromHit(id, "status/chill", owner: 0, stacks: 1, hitDamage: 30f);
        Assert.Equal(hp - 30f * BruteArmor, Hp(w, id), 2);
    }

    [Fact]
    public void ReactionFloor_ScalesWithTheTriggeringWeaponsTier()
    {
        World w = Make(new EnemySpawn("enemy/brute", 15f, 10f));
        int id = w.Enemies[0].Id;
        while (w.WeaponCount(0) > 0) w.RemoveWeapon(0, 0);
        Assert.True(DebugConsole.Execute(w, "give weapon security-smg 1 3").Ok); // T3: tierDamage[2] = 2.2
        int smg = w.Content.WeaponIndex("weapon/security-smg");
        w.ApplyStatusFromHit(id, "status/burn", owner: 0, stacks: 1, hitDamage: 2f, weapon: smg);
        float hp = Hp(w, id);
        w.ApplyStatusFromHit(id, "status/chill", owner: 0, stacks: 1, hitDamage: 2f, weapon: smg);
        float factor = w.Content.Combat.TierDamage[2];
        Assert.Equal(hp - 10f * factor * BruteArmor, Hp(w, id), 2);
    }

    [Fact]
    public void ReactionFloor_SkipsFollowUpTriggers()
    {
        // A follow-up that may react (Volt 3 chain hits, depth > 0) uses its raw hit (§16.9 guard).
        World w = Make(new EnemySpawn("enemy/brute", 15f, 10f));
        int id = w.Enemies[0].Id;
        w.ApplyStatusFromHit(id, "status/burn", owner: 0, stacks: 1, hitDamage: 2f);
        float hp = Hp(w, id);
        w.ApplyStatusFromHit(id, "status/chill", owner: 0, stacks: 1, hitDamage: 2f, depth: 1);
        Assert.Contains(w.Events, e => e.Type == SimEventType.Reaction);
        Assert.Equal(hp - 2f * BruteArmor, Hp(w, id), 2);
    }

    [Fact]
    public void CorrodeWeaken_AddsPerStack_CappedByTheSharedSlot()
    {
        World w = Make(new EnemySpawn("enemy/brute", 15f, 10f));
        int id = w.Enemies[0].Id;
        Assert.Equal(0f, w.VulnerabilityOf(id));
        w.ApplyStatus(id, "status/corrode", owner: 0, stacks: 3);
        Assert.Equal(0.09f, w.VulnerabilityOf(id), 4);
        // Four Toxic players pile on: the slot holds 5 stacks across everyone, so Weaken tops out at +15%.
        for (int p = 0; p < 4; p++) w.ApplyStatus(id, "status/corrode", owner: p, stacks: 3);
        Assert.Equal(5, w.StatusStacks(id, "status/corrode"));
        Assert.Equal(0.15f, w.VulnerabilityOf(id), 4);
        // It joins the one pool with mark (+20%), still under the +60% cap.
        w.ApplyStatus(id, "status/mark", owner: 1);
        Assert.Equal(0.35f, w.VulnerabilityOf(id), 4);
    }

    [Fact]
    public void CorrodeWeaken_AppliesFullyToBosses()
    {
        World w = Make(new EnemySpawn("enemy/warden-unit", 15f, 10f));
        int id = w.Enemies[0].Id;
        w.ApplyStatus(id, "status/corrode", owner: 0, stacks: 5);
        Assert.Equal(0.15f, w.VulnerabilityOf(id), 4);
    }

    [Fact]
    public void Reaction_CarriesTheConsumedStackOwners()
    {
        World w = Make(new EnemySpawn("enemy/brute", 15f, 10f));
        int id = w.Enemies[0].Id;
        w.ApplyStatusFromHit(id, "status/burn", owner: 2, stacks: 1, hitDamage: 10f);
        w.ApplyStatusFromHit(id, "status/burn", owner: 3, stacks: 1, hitDamage: 10f);
        w.ApplyStatusFromHit(id, "status/chill", owner: 0, stacks: 1, hitDamage: 10f);
        SimEvent r = w.Events.Single(e => e.Type == SimEventType.Reaction);
        Assert.Equal(0, r.Owner);
        Assert.Equal((1 << 2) | (1 << 3), r.Flags); // P3 and P4's burn; the trigger's own chill never landed
    }

    [Fact]
    public void StatusAdded_ReportsTheStacksAfter_AndNothingAtTheCap()
    {
        World w = Make(new EnemySpawn("enemy/brute", 15f, 10f));
        int id = w.Enemies[0].Id;
        int jolt = w.Content.StatusIndex("status/jolt");
        w.ApplyStatus(id, "status/jolt", owner: 1, stacks: 3);
        SimEvent e = w.Events.Last(x => x.Type == SimEventType.StatusAdded);
        Assert.Equal((1, id, 3f, jolt), (e.Owner, e.EntityId, e.Amount, e.Flags));
        w.Step(Idle);
        w.ApplyStatus(id, "status/jolt", owner: 1, stacks: 5); // to the cap
        w.Step(Idle);
        w.ApplyStatus(id, "status/jolt", owner: 1, stacks: 1); // at the cap: refresh only, no stacks added
        Assert.DoesNotContain(w.Events, x => x.Type == SimEventType.StatusAdded);
    }

    [Fact]
    public void ElementComplement_MatchesAnotherElement_OnlyWithExactlyOneHeld()
    {
        World One() => new(TestContent.Base, new WorldSetup { PlayerCount = 1, PlayerLoadouts = [["weapon/flare-pistol"]] }); // Thermal
        HashSet<string> thermal = One().OnBuildWeapons(0);
        Assert.Contains("weapon/cryo-grenade", thermal); // Cryo: a second element
        Assert.Contains("weapon/tesla-coil", thermal); // Shock
        Assert.DoesNotContain("weapon/incinerator", thermal); // the same element isn't a complement

        var none = new World(TestContent.Base, new WorldSetup { PlayerCount = 1, PlayerLoadouts = [["weapon/security-smg"]] }).OnBuildWeapons(0);
        Assert.DoesNotContain("weapon/cryo-grenade", none); // 0 elements held: no effect

        var two = new World(TestContent.Base, new WorldSetup { PlayerCount = 1, PlayerLoadouts = [["weapon/flare-pistol", "weapon/tesla-coil"]] }).OnBuildWeapons(0);
        Assert.DoesNotContain("weapon/acid-sprayer", two); // 2 elements held: no effect (and no recipe ties)
    }
}
