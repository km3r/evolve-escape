using Evolve.Core.Content;
using Evolve.Core.Simulation;

namespace Evolve.Core.Tests;

/// <summary>M1 Issue 11: chill/freeze, jolt chains, corrode shred, and element statuses applied on hit (interactions.md §4.3).</summary>
public class StatusTests
{
    private static readonly PlayerCommand[] Idle = new PlayerCommand[SimConstants.MaxPlayers];
    private static string BaseRegistry(string file) => File.ReadAllText(Path.Combine(TestContent.ContentRoot, "base", "registries", file));

    private const string Cryo = "\"mode:auto\",\"family:firearm\",\"delivery:projectile\",\"element:cryo\",\"tier:1\"";
    private const string Shock = "\"mode:auto\",\"family:firearm\",\"delivery:projectile\",\"element:shock\",\"tier:1\"";

    /// <summary>Base statuses and elements, plus test weapons and enemies (a walker, a stationary armored dummy, an elite, a boss).</summary>
    private static ContentSet Load(Dictionary<string, string>? extra = null)
    {
        using var temp = new TempContent();
        var files = new Dictionary<string, string>
        {
            ["registries/statuses.json"] = BaseRegistry("statuses.json"),
            ["registries/elements.json"] = BaseRegistry("elements.json"),
            ["weapons/none.json"] = TempContent.Weapon("none", range: 0.1f),
            ["weapons/cryo.json"] = TempContent.Weapon("cryo", tags: Cryo, aps: 6, range: 30),
            ["weapons/cryo2.json"] = TempContent.Weapon("cryo2", tags: Cryo, aps: 6, range: 30).Replace("\"range\":30", "\"range\":30,\"statusStacks\":2"),
            ["weapons/cryo-every3.json"] = TempContent.Weapon("cryo-every3", tags: Cryo, aps: 6, range: 30).Replace("\"range\":30", "\"range\":30,\"statusEvery\":3"),
            ["weapons/cryo-noproc.json"] = TempContent.Weapon("cryo-noproc", tags: Cryo, aps: 6, range: 30).Replace("\"range\":30", "\"range\":30,\"procCoefficient\":0"),
            ["weapons/shock.json"] = TempContent.Weapon("shock", tags: Shock, damage: 10, aps: 1, range: 30),
            ["enemies/walker.json"] = TempContent.Enemy("walker", hp: 1000000).Replace("\"radius\":0.4", "\"radius\":0.4,\"moveSpeed\":3,\"contactDamage\":10"),
            ["enemies/dummy.json"] = TempContent.Enemy("dummy", hp: 1000000).Replace("\"radius\":0.4", "\"radius\":0.4,\"armor\":5"),
            ["enemies/elite.json"] = TempContent.Enemy("elite", hp: 1000000, extra: ",\"tags\":[\"enemy:elite\"]"),
            ["enemies/boss.json"] = TempContent.Enemy("boss", hp: 1000000, extra: ",\"tags\":[\"enemy:boss\"]").Replace("\"radius\":0.4", "\"radius\":0.4,\"moveSpeed\":3"),
        };
        if (extra != null) foreach ((string k, string v) in extra) files[k] = v;
        temp.Pack("base", files);
        LoadResult r = temp.Load();
        Assert.True(r.Ok, r.Report.ToString());
        return r.Content!;
    }

    private static World Make(ContentSet c, string weapon, params EnemySpawn[] enemies) =>
        new(c, new WorldSetup { PlayerCount = 2, PlayerWeapons = [weapon, "weapon/none"], Enemies = enemies });

    private static float Travel(World w, int ticks)
    {
        EnemyState start = w.Enemies[0];
        for (int t = 0; t < ticks; t++) w.Step(Idle);
        EnemyState end = w.Enemies[0];
        return MathF.Sqrt((end.X - start.X) * (end.X - start.X) + (end.Y - start.Y) * (end.Y - start.Y));
    }

    [Fact]
    public void Chill_SlowsByItsDataAmount()
    {
        ContentSet c = Load();
        World plain = Make(c, "weapon/none", new EnemySpawn("enemy/walker", 18f, 10f));
        World chilled = Make(c, "weapon/none", new EnemySpawn("enemy/walker", 18f, 10f));
        chilled.ApplyStatus(chilled.Enemies[0].Id, "status/chill", owner: 0, stacks: 2);
        float slow = c.Statuses[c.StatusIndex("status/chill")].SlowPerStack;
        Assert.InRange(Travel(chilled, 30) / Travel(plain, 30), 1f - 2 * slow - 0.02f, 1f - 2 * slow + 0.02f); // flow steps aren't perfectly straight
    }

    [Fact]
    public void FullChill_Freezes_ConsumesTheStacks_AndStopsMovementAttacksAndAnimation()
    {
        ContentSet c = Load();
        World w = Make(c, "weapon/none", new EnemySpawn("enemy/walker", 0.8f, 0f)); // touching P1
        int id = w.Enemies[0].Id;
        w.ApplyStatus(id, "status/chill", owner: 0, stacks: 5);
        Assert.Equal(5, w.StatusStacks(id, "status/chill")); // stacks stay while frozen (§4.4)
        int frozen = w.FindEnemy(id)!.Value.FrozenTicks;
        Assert.Equal(60, frozen); // freezeFrames 60

        int anim = w.FindEnemy(id)!.Value.AnimTicks;
        float x = w.Enemies[0].X;
        var hurt = 0;
        for (int t = 0; t < frozen - 1; t++)
        {
            w.Step(Idle);
            hurt += w.Events.Count(e => e.Type == SimEventType.PlayerHurt);
        }
        Assert.Equal(x, w.Enemies[0].X);
        Assert.Equal(anim, w.Enemies[0].AnimTicks);
        Assert.Equal(0, hurt);
        Assert.Equal(100f, w.Hp(0));
        w.SetPlayerOut(0, true); // keep the thawed walker from attacking while we check the lockout
        w.Step(Idle);
        Assert.Equal(0, w.StatusStacks(id, "status/chill")); // thawed: the chill slot empties

        // Re-freeze lockout: chill is held one short of the threshold, then the next application freezes.
        w.ApplyStatus(id, "status/chill", owner: 0, stacks: 5);
        Assert.Equal(0, w.FindEnemy(id)!.Value.FrozenTicks);
        Assert.Equal(4, w.StatusStacks(id, "status/chill"));
        for (int t = 0; t < 90; t++) w.Step(Idle);
        w.ApplyStatus(id, "status/chill", owner: 0, stacks: 1);
        Assert.True(w.FindEnemy(id)!.Value.FrozenTicks > 0);
    }

    [Fact]
    public void Elites_FreezeForHalf_BossesNeverFreeze_AndCapTheirSlow()
    {
        ContentSet c = Load();
        World w = Make(c, "weapon/none", new EnemySpawn("enemy/elite", 15f, 10f), new EnemySpawn("enemy/boss", -15f, 10f));
        int elite = w.Enemies[0].Id, boss = w.Enemies[1].Id;
        w.ApplyStatus(elite, "status/chill", owner: 0, stacks: 5);
        w.ApplyStatus(boss, "status/chill", owner: 0, stacks: 5);
        Assert.Equal(30, w.FindEnemy(elite)!.Value.FrozenTicks); // 60 × 0.5
        Assert.Equal(0, w.FindEnemy(boss)!.Value.FrozenTicks);
        Assert.Equal(5, w.StatusStacks(boss, "status/chill")); // stays at max chill

        World chilledBoss = Make(c, "weapon/none", new EnemySpawn("enemy/boss", -15f, 10f));
        chilledBoss.ApplyStatus(chilledBoss.Enemies[0].Id, "status/chill", owner: 0, stacks: 5);
        World free = Make(c, "weapon/none", new EnemySpawn("enemy/boss", -15f, 10f));
        Assert.InRange(Travel(chilledBoss, 30) / Travel(free, 30), 0.68f, 0.72f); // 5 stacks would be -50%; bosses cap at -30%
    }

    [Fact]
    public void Corrode_FromTwoPlayers_SumsInOnePool_AndArmorNeverGoesBelowZero()
    {
        ContentSet c = Load();
        World w = Make(c, "weapon/none", new EnemySpawn("enemy/dummy", 15f, 10f));
        int id = w.Enemies[0].Id;
        Assert.Equal(5f, w.EnemyArmor(id));
        w.ApplyStatus(id, "status/corrode", owner: 0, stacks: 1);
        Assert.Equal(3f, w.EnemyArmor(id));
        w.ApplyStatus(id, "status/corrode", owner: 1, stacks: 1);
        Assert.Equal(1f, w.EnemyArmor(id));
        w.ApplyStatus(id, "status/corrode", owner: 1, stacks: 3);
        Assert.Equal(0f, w.EnemyArmor(id));
    }

    [Theory]
    [InlineData("weapon/cryo", 1)]
    [InlineData("weapon/cryo2", 2)]
    public void ElementalHits_ApplyTheirStatus_WithNoEffectInData(string weapon, int perHit)
    {
        ContentSet c = Load();
        World w = Make(c, weapon, new EnemySpawn("enemy/dummy", 4f, 0f));
        int id = w.Enemies[0].Id;
        for (int t = 0; t < 400 && !w.Events.Any(e => e.Type == SimEventType.Hit); t++) w.Step(Idle);
        Assert.Equal(perHit, w.StatusStacks(id, "status/chill"));
    }

    [Fact]
    public void StatusEvery_Throttles_AndProcZero_AppliesNothing()
    {
        ContentSet c = Load();
        int StacksAfterHits(string weapon, int hits)
        {
            World w = Make(c, weapon, new EnemySpawn("enemy/dummy", 4f, 0f));
            int seen = 0;
            for (int t = 0; t < 2000 && seen < hits; t++)
            {
                w.Step(Idle);
                seen += w.Events.Count(e => e.Type == SimEventType.Hit);
            }
            return w.StatusStacks(w.Enemies[0].Id, "status/chill");
        }
        Assert.Equal(1, StacksAfterHits("weapon/cryo-every3", 3));
        Assert.Equal(0, StacksAfterHits("weapon/cryo-every3", 2));
        Assert.Equal(0, StacksAfterHits("weapon/cryo-noproc", 4));
    }

    [Fact]
    public void ExplicitOwnElementStatus_IsALoadError()
    {
        using var temp = new TempContent();
        temp.Pack("base", new()
        {
            ["registries/statuses.json"] = BaseRegistry("statuses.json"),
            ["registries/elements.json"] = BaseRegistry("elements.json"),
            ["weapons/double.json"] = TempContent.Weapon("double", tags: Cryo, extra:
                ",\"effects\":[{\"on\":\"trigger:on-hit\",\"do\":[{\"verb\":\"verb/apply-status\",\"status\":\"status/chill\"}]}]"),
        });
        LoadResult r = temp.Load();
        Assert.False(r.Ok);
        Assert.Contains(r.Report.Errors, e => e.Message.Contains("element status"));
    }

    [Fact]
    public void Jolt_ChainsToNeighbours_AsDeferredHits_UntilTheDepthLimit()
    {
        ContentSet c = Load();
        // Four dummies 2 u apart on a line; the shock gun hits the first.
        World w = Make(c, "weapon/shock",
            new EnemySpawn("enemy/dummy", 6f, 0f), new EnemySpawn("enemy/dummy", 8f, 0f), new EnemySpawn("enemy/dummy", 10f, 0f), new EnemySpawn("enemy/dummy", 12f, 0f));
        w.ProcLog.Enabled = true;
        int a = w.Enemies[0].Id, b = w.Enemies[1].Id, cc = w.Enemies[2].Id, d = w.Enemies[3].Id;
        var hits = new List<SimEvent>();
        for (int t = 0; t < 40; t++)
        {
            w.Step(Idle);
            hits.AddRange(w.Events.Where(e => e.Type == SimEventType.Hit));
        }
        Assert.True(w.StatusStacks(b, "status/jolt") > 0, "the jolt should chain to the second dummy");
        Assert.True(w.StatusStacks(cc, "status/jolt") > 0, "jumps: 2 (§16.5): the chain reaches the third dummy");
        Assert.Equal(0, w.StatusStacks(d, "status/jolt")); // and stops there
        Assert.Contains(hits, h => h.EntityId == b && h.Amount < 10f); // a chain hit is a share of the hit
        Assert.Contains(w.ProcLog.Entries, e => e.Text.Contains("chain hit"));
        Assert.True(w.StatusStacks(a, "status/jolt") > 0);
    }
}
