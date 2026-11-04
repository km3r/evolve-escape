using Evolve.Core.Content;
using Evolve.Core.Simulation;

namespace Evolve.Core.Tests;

/// <summary>M1 Issues 12–13: the six reactions, priority, cooldowns, consumption, credit, DoT snapshots, add-on reactions.</summary>
public class ReactionTests
{
    private static readonly PlayerCommand[] Idle = new PlayerCommand[SimConstants.MaxPlayers];

    private static World Make(params EnemySpawn[] enemies)
    {
        // Two players far from the enemies, both out of range and set out, so only the test's applications act.
        var w = new World(TestContent.Base, new WorldSetup { PlayerCount = 2, PlayerWeapons = ["weapon/security-smg", "weapon/security-smg"], Enemies = enemies });
        w.SetPlayerPosition(0, -20f, -14f);
        w.SetPlayerPosition(1, -19f, -14f);
        return w;
    }

    private static int Dummy(World w, int i = 0) => w.Enemies[i].Id;

    private static List<SimEvent> Step(World w, int ticks = 1)
    {
        var events = new List<SimEvent>();
        for (int t = 0; t < ticks; t++)
        {
            w.Step(Idle);
            events.AddRange(w.Events);
        }
        return events;
    }

    private static string? ReactionOf(World w, IEnumerable<SimEvent> events) =>
        events.Where(e => e.Type == SimEventType.Reaction).Select(e => w.Content.Reactions[(int)e.Amount].Id).FirstOrDefault();

    private static List<SimEvent> React(World w, Action apply)
    {
        apply();
        return [.. w.Events]; // events from the application (this tick's list grows until the next Step)
    }

    [Fact]
    public void Shatter_NeedsAFrozenTarget_ConsumesBoth_EndsTheFreeze_AndCreditsTheTrigger()
    {
        World w = Make(new EnemySpawn("enemy/brute", 15f, 10f)); // tanky, 5 armor
        int id = Dummy(w);
        // Chill below the threshold + jolt: no reaction (Shatter needs a freeze).
        w.ApplyStatusFromHit(id, "status/chill", owner: 1, stacks: 3, hitDamage: 10f);
        w.ApplyStatusFromHit(id, "status/jolt", owner: 0, stacks: 1, hitDamage: 10f);
        Assert.Null(ReactionOf(w, w.Events));
        Assert.Equal(3, w.StatusStacks(id, "status/chill"));
        Step(w, 130); // let the jolt expire (2 s) so the freeze below doesn't Shatter on the spot; chill (3 s) stays

        // P2 freezes it, P1 shocks it: Shatter, credited to P1.
        w.ApplyStatusFromHit(id, "status/chill", owner: 1, stacks: 2, hitDamage: 10f);
        Assert.True(w.FindEnemy(id)!.Value.FrozenTicks > 0);
        float hp = w.FindEnemy(id)!.Value.Hp;
        w.ProcLog.Enabled = true;
        w.ApplyStatusFromHit(id, "status/jolt", owner: 0, stacks: 1, hitDamage: 20f);
        SimEvent reaction = w.Events.Single(e => e.Type == SimEventType.Reaction);
        Assert.Equal("reaction/shatter", w.Content.Reactions[(int)reaction.Amount].Id);
        Assert.Equal(0, reaction.Owner);
        EnemyState e = w.FindEnemy(id)!.Value;
        Assert.Equal(0, e.FrozenTicks);
        Assert.Equal(0, e.StatusStacks(w.Content.StatusIndex("status/chill")));
        Assert.Equal(0, e.StatusStacks(w.Content.StatusIndex("status/jolt")));
        Assert.Equal(hp - 2.0f * 20f * (1f - 5f / 20f), e.Hp, 2); // 2× the hit, then armor 5
        Assert.Contains(w.ProcLog.Entries, l => l.Text.Contains("reaction/shatter") && l.Text.Contains("from P2"));
    }

    [Fact]
    public void FreezeStartingOnAJoltedEnemy_Shatters()
    {
        World w = Make(new EnemySpawn("enemy/brute", 15f, 10f));
        int id = Dummy(w);
        w.ApplyStatusFromHit(id, "status/jolt", owner: 0, stacks: 1, hitDamage: 10f);
        w.ApplyStatusFromHit(id, "status/chill", owner: 0, stacks: 5, hitDamage: 10f);
        Assert.Equal("reaction/shatter", ReactionOf(w, w.Events));
    }

    [Fact]
    public void Priority_PicksOverloadOverThermalShock_AndLeavesTheThirdStatus()
    {
        World w = Make(new EnemySpawn("enemy/brute", 15f, 10f));
        int id = Dummy(w);
        w.ApplyStatusFromHit(id, "status/chill", owner: 0, stacks: 3, hitDamage: 10f);
        w.ApplyStatusFromHit(id, "status/jolt", owner: 0, stacks: 1, hitDamage: 10f);
        w.ApplyStatusFromHit(id, "status/burn", owner: 0, stacks: 1, hitDamage: 10f);
        Assert.Equal("reaction/overload", ReactionOf(w, w.Events));
        Assert.Equal(3, w.StatusStacks(id, "status/chill"));
        Assert.Equal(0, w.StatusStacks(id, "status/burn")); // the applied element adds no stacks
    }

    [Fact]
    public void SameType_OnCooldown_JustAddsTheStatus_ButADifferentTypeFires()
    {
        World w = Make(new EnemySpawn("enemy/brute", 15f, 10f));
        int id = Dummy(w);
        w.ApplyStatusFromHit(id, "status/burn", owner: 0, stacks: 1, hitDamage: 10f);
        w.ApplyStatusFromHit(id, "status/corrode", owner: 0, stacks: 1, hitDamage: 10f);
        Assert.Equal("reaction/combust", ReactionOf(w, w.Events));
        Step(w);
        w.ApplyStatusFromHit(id, "status/burn", owner: 0, stacks: 1, hitDamage: 10f);
        w.ApplyStatusFromHit(id, "status/corrode", owner: 0, stacks: 1, hitDamage: 10f);
        Assert.Null(ReactionOf(w, w.Events)); // Combust is cooling down on this target
        Assert.Equal(1, w.StatusStacks(id, "status/corrode"));
        w.ApplyStatusFromHit(id, "status/chill", owner: 0, stacks: 1, hitDamage: 10f);
        Assert.Equal("reaction/thermal-shock", ReactionOf(w, w.Events)); // a different type isn't blocked
        Step(w, 31);
        w.ApplyStatusFromHit(id, "status/burn", owner: 0, stacks: 1, hitDamage: 10f);
        Assert.Equal("reaction/combust", ReactionOf(w, w.Events)); // 0.5 s later it can fire again
    }

    [Fact]
    public void Combust_HitsThePack_SpreadsBurn_ButSpreadsNeverReact()
    {
        World w = Make(new EnemySpawn("enemy/brute", 15f, 10f), new EnemySpawn("enemy/brute", 16.5f, 10f), new EnemySpawn("enemy/brute", 19f, 10f));
        int a = Dummy(w, 0), b = Dummy(w, 1), far = Dummy(w, 2);
        w.ApplyStatusFromHit(b, "status/corrode", owner: 0, stacks: 1, hitDamage: 10f); // a neighbour holding Toxic
        w.ApplyStatusFromHit(a, "status/burn", owner: 0, stacks: 1, hitDamage: 10f);
        w.ApplyStatusFromHit(a, "status/corrode", owner: 0, stacks: 1, hitDamage: 10f);
        Assert.Equal(1, w.Events.Count(e => e.Type == SimEventType.Reaction)); // the spread burn on b didn't Combust it
        Assert.True(w.StatusStacks(b, "status/burn") > 0);
        Assert.Equal(1, w.StatusStacks(b, "status/corrode"));
        Assert.Equal(0, w.StatusStacks(far, "status/burn"));
        Assert.True(w.FindEnemy(b)!.Value.Hp < 200f);
        Assert.Equal(200f, w.FindEnemy(far)!.Value.Hp);
    }

    [Fact]
    public void ThermalShock_BreaksArmor_StrongestOnly_ThenItWearsOff()
    {
        World w = Make(new EnemySpawn("enemy/brute", 15f, 10f));
        int id = Dummy(w);
        w.ApplyStatusFromHit(id, "status/chill", owner: 0, stacks: 1, hitDamage: 10f);
        w.ApplyStatusFromHit(id, "status/burn", owner: 1, stacks: 1, hitDamage: 10f);
        Assert.Equal("reaction/thermal-shock", ReactionOf(w, w.Events));
        Assert.Equal(0f, w.EnemyArmor(id)); // 5 − 5
        Step(w, 4 * SimConstants.TickRate + 1);
        Assert.Equal(5f, w.EnemyArmor(id));
    }

    [Fact]
    public void Conduct_JumpsCorrode_ToJoltedNeighboursFirst()
    {
        World w = Make(new EnemySpawn("enemy/brute", 15f, 10f), new EnemySpawn("enemy/brute", 16f, 10f), new EnemySpawn("enemy/brute", 17.5f, 10f),
                       new EnemySpawn("enemy/brute", 14f, 11f), new EnemySpawn("enemy/brute", 14f, 9f));
        int target = Dummy(w, 0), jolted = Dummy(w, 2);
        w.ApplyStatus(jolted, "status/jolt", owner: 0); // farther away but jolted: it gets a jump first
        w.ApplyStatusFromHit(target, "status/corrode", owner: 0, stacks: 1, hitDamage: 10f);
        w.ApplyStatusFromHit(target, "status/jolt", owner: 1, stacks: 1, hitDamage: 10f);
        Assert.Equal("reaction/conduct", ReactionOf(w, w.Events));
        Assert.Equal(2, w.StatusStacks(jolted, "status/corrode"));
        int corroded = w.Enemies.ToArray().Count(e => e.Id != target && e.StatusStacks(w.Content.StatusIndex("status/corrode")) > 0);
        Assert.Equal(3, corroded);
    }

    [Fact]
    public void Overload_StripsShields_AndStuns_EliteHalf_BossNone()
    {
        World w = Make(new EnemySpawn("enemy/shield-projector", 14f, 10f), new EnemySpawn("enemy/brute", 15f, 10f));
        w.SetPlayerOut(0, false);
        Step(w); // the projector bubbles the brute
        int brute = Dummy(w, 1);
        Assert.True(w.FindEnemy(brute)!.Value.ShieldHp > 0f);
        w.ApplyStatusFromHit(brute, "status/burn", owner: 0, stacks: 1, hitDamage: 10f);
        w.ApplyStatusFromHit(brute, "status/jolt", owner: 0, stacks: 1, hitDamage: 10f);
        Assert.Equal("reaction/overload", ReactionOf(w, w.Events));
        EnemyState b = w.FindEnemy(brute)!.Value;
        Assert.Equal(0f, b.ShieldHp);
        Assert.Equal(45, b.StunTicks);
        Assert.Equal(0f, w.FindEnemy(Dummy(w, 0))!.Value.ShieldHp);
    }

    [Fact]
    public void Frostbite_LeavesAFriendlyPatch_ThatSlowsAndCorrodesEnemies_TwoPerPlayer()
    {
        World w = Make(new EnemySpawn("enemy/brute", 15f, 10f), new EnemySpawn("enemy/brute", 5f, 10f), new EnemySpawn("enemy/brute", -5f, 10f));
        for (int i = 0; i < 3; i++)
        {
            int id = Dummy(w, i);
            w.ApplyStatusFromHit(id, "status/chill", owner: 0, stacks: 1, hitDamage: 10f);
            w.ApplyStatusFromHit(id, "status/corrode", owner: 0, stacks: 1, hitDamage: 10f);
        }
        ZoneState[] zones = w.Zones.ToArray();
        Assert.Equal(2, zones.Length); // cap 2 per player: the oldest ended
        Assert.All(zones, z => Assert.False(z.Hostile));
        Step(w, 2);
        Assert.True(w.StatusStacks(Dummy(w, 2), "status/corrode") > 0); // the patch ticks corrode
        Assert.Equal(100f, w.Hp(0));
    }

    [Fact]
    public void PerVictimCap_OneBlastOfEachTypePerVictimPerHalfSecond()
    {
        World w = Make(new EnemySpawn("enemy/brute", 15f, 10f), new EnemySpawn("enemy/brute", 16f, 10f), new EnemySpawn("enemy/brute", 15.5f, 11f));
        int a = Dummy(w, 0), b = Dummy(w, 1), victim = Dummy(w, 2);
        w.ApplyStatusFromHit(a, "status/burn", owner: 0, stacks: 1, hitDamage: 10f);
        w.ApplyStatusFromHit(a, "status/corrode", owner: 0, stacks: 1, hitDamage: 10f);
        float after1 = w.FindEnemy(victim)!.Value.Hp;
        w.ApplyStatusFromHit(b, "status/corrode", owner: 1, stacks: 1, hitDamage: 10f); // b already burns from the spread
        Assert.Equal(2, w.Events.Count(e => e.Type == SimEventType.Reaction));
        Assert.Equal(after1, w.FindEnemy(victim)!.Value.Hp); // the second blast skipped it
    }

    [Fact]
    public void BurnSnapshots_TheApplyingHit_AndAStrongerStackReplacesTheWeakestAtTheCap()
    {
        World w = Make(new EnemySpawn("enemy/brute", 15f, 10f));
        int id = Dummy(w);
        for (int i = 0; i < 5; i++) w.ApplyStatusFromHit(id, "status/burn", owner: 0, stacks: 1, hitDamage: 10f);
        EnemyState e = w.FindEnemy(id)!.Value;
        int burn = w.Content.StatusIndex("status/burn");
        Assert.All(e.Status(burn)!.Stacks, s => Assert.Equal(1f, s.DamagePerSecond, 3)); // 10% of 10
        w.ApplyStatusFromHit(id, "status/burn", owner: 1, stacks: 1, hitDamage: 50f);
        e = w.FindEnemy(id)!.Value;
        Assert.Equal(5, e.StatusStacks(burn));
        Assert.Contains(e.Status(burn)!.Stacks, s => s.Owner == 1 && MathF.Abs(s.DamagePerSecond - 5f) < 1e-3f);
        w.ApplyStatusFromHit(id, "status/burn", owner: 1, stacks: 1, hitDamage: 1f); // weaker: only refreshes
        Assert.Equal(1, w.FindEnemy(id)!.Value.Status(burn)!.Stacks.Count(s => s.Owner == 1));
    }

    [Fact]
    public void AddonReaction_WorksWithNoCodeChange()
    {
        ContentSet c = AddonContent.Set;
        Assert.Contains(c.Reactions, r => r.Id == "reaction/resonant-shock");
        var w = new World(c, new WorldSetup { PlayerCount = 1, PlayerWeapons = ["weapon/security-smg"], Enemies = [new EnemySpawn("enemy/brute", 15f, 10f)] });
        int id = w.Enemies[0].Id;
        w.ApplyStatusFromHit(id, "status/resonance", owner: 0, stacks: 1, hitDamage: 10f);
        w.ApplyStatusFromHit(id, "status/jolt", owner: 0, stacks: 1, hitDamage: 10f);
        Assert.Equal("reaction/resonant-shock", ReactionOf(w, w.Events));
    }
}
