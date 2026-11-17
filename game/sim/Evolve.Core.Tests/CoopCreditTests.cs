using Evolve.Core.Simulation;

namespace Evolve.Core.Tests;

/// <summary>
/// M5 Issue 4: cross-player reaction credit and the proc-chain log (coop.md "Credit details", interactions.md §5.7, §15.2).
/// Two players far from the enemies; statuses are applied by hand, so only the test's applications act.
/// </summary>
public class CoopCreditTests
{
    private static readonly PlayerCommand[] Idle = new PlayerCommand[SimConstants.MaxPlayers];

    private static World Make(int players, params EnemySpawn[] enemies)
    {
        var w = new World(TestContent.Base, new WorldSetup
        {
            PlayerCount = players, PlayerWeapons = Enumerable.Repeat("weapon/security-smg", players).ToArray(), Enemies = enemies,
        });
        for (int p = 0; p < players; p++) w.SetPlayerPosition(p, -20f + p, -14f);
        w.ProcLog.Enabled = true;
        return w;
    }

    private static List<SimEvent> Run(World w, int ticks)
    {
        var events = new List<SimEvent>();
        for (int t = 0; t < ticks; t++)
        {
            w.Step(Idle);
            events.AddRange(w.Events);
        }
        return events;
    }

    [Theory]
    [InlineData(2)]
    [InlineData(4)]
    public void P1sElement_P2sTrigger_CreditsP2_AndLogsApplierTriggerAndCredit(int players)
    {
        World w = Make(players, new EnemySpawn("enemy/brute", 15f, 10f));
        int id = w.Enemies[0].Id;
        w.ApplyStatusFromHit(id, "status/burn", owner: 0, stacks: 3, hitDamage: 10f);
        w.ApplyStatusFromHit(id, "status/jolt", owner: 1, stacks: 1, hitDamage: 10f);
        SimEvent reaction = w.Events.ToArray().Single(e => e.Type == SimEventType.Reaction);
        Assert.Equal(1, reaction.Owner); // credit and trigger:on-reaction go to the triggering player
        Assert.Contains(w.ProcLog.Entries, l => l.Text.Contains("status/burn from P1") && l.Text.Contains("trigger P2") && l.Text.Contains("credit P2") && l.Text.Contains("ally first"));
    }

    [Fact]
    public void OwnElementAndOwnTrigger_IsNotAllyFirst()
    {
        World w = Make(2, new EnemySpawn("enemy/brute", 15f, 10f));
        int id = w.Enemies[0].Id;
        w.ApplyStatusFromHit(id, "status/burn", owner: 1, stacks: 3, hitDamage: 10f);
        w.ApplyStatusFromHit(id, "status/jolt", owner: 1, stacks: 1, hitDamage: 10f);
        Assert.Contains(w.ProcLog.Entries, l => l.Text.Contains("credit P2"));
        Assert.DoesNotContain(w.ProcLog.Entries, l => l.Text.Contains("ally first"));
    }

    [Fact]
    public void MixedAppliers_AnyAllyStack_IsAllyFirst()
    {
        World w = Make(3, new EnemySpawn("enemy/brute", 15f, 10f));
        int id = w.Enemies[0].Id;
        w.ApplyStatusFromHit(id, "status/burn", owner: 2, stacks: 2, hitDamage: 10f);
        w.ApplyStatusFromHit(id, "status/burn", owner: 2, stacks: 1, hitDamage: 10f);
        w.ApplyStatusFromHit(id, "status/burn", owner: 0, stacks: 1, hitDamage: 10f);
        w.ApplyStatusFromHit(id, "status/jolt", owner: 2, stacks: 1, hitDamage: 10f);
        Assert.Equal(2, w.Events.ToArray().Single(e => e.Type == SimEventType.Reaction).Owner);
        Assert.Contains(w.ProcLog.Entries, l => l.Text.Contains("credit P3") && l.Text.Contains("ally first"));
    }

    [Fact]
    public void ReactionKill_CreditsTheTriggeringPlayer()
    {
        World w = Make(2, new EnemySpawn("enemy/crawler", 15f, 10f));
        int id = w.Enemies[0].Id;
        w.ApplyStatusFromHit(id, "status/burn", owner: 0, stacks: 3, hitDamage: 1f);
        w.ApplyStatusFromHit(id, "status/jolt", owner: 1, stacks: 1, hitDamage: 500f);
        List<SimEvent> events = [.. w.Events]; // the reaction resolves inside the hit
        events.AddRange(Run(w, 2));
        SimEvent kill = events.First(e => e.Type == SimEventType.Kill);
        Assert.Equal(1, kill.Owner);
        Assert.Contains(w.ProcLog.Entries, l => l.Text.StartsWith($"kill enemy#{id}", StringComparison.Ordinal) && l.Text.Contains("credit P2"));
    }

    [Theory]
    [InlineData(2)]
    [InlineData(4)]
    public void DotKill_AfterTheApplierIsOut_CreditsTheApplier(int players)
    {
        World w = Make(players, new EnemySpawn("enemy/crawler", 20f, 0f));
        int id = w.Enemies[0].Id;
        w.ApplyStatus(id, "status/burn", owner: 0, stacks: 5);
        w.SetPlayerOut(0, true);
        List<SimEvent> events = Run(w, 240);
        Assert.Equal(0, events.Single(e => e.Type == SimEventType.Kill && e.EntityId == id).Owner);
        Assert.Contains(w.ProcLog.Entries, l => l.Text.Contains("tick kills") && l.Text.Contains("credit P1 (out)"));
        Assert.Contains(w.ProcLog.Entries, l => l.Text.StartsWith($"kill enemy#{id}", StringComparison.Ordinal) && l.Text.Contains("via DoT"));
    }

    [Fact]
    public void TheProcLog_NeverChangesTheStateHash()
    {
        ulong Hash(bool log)
        {
            World w = Make(2, new EnemySpawn("enemy/brute", 15f, 10f));
            w.ProcLog.Enabled = log;
            int id = w.Enemies[0].Id;
            w.ApplyStatusFromHit(id, "status/burn", owner: 0, stacks: 3, hitDamage: 10f);
            w.ApplyStatusFromHit(id, "status/jolt", owner: 1, stacks: 1, hitDamage: 10f);
            Run(w, 30);
            return w.ComputeHash();
        }
        Assert.Equal(Hash(false), Hash(true));
    }
}
