using Evolve.Core.Content;
using Evolve.Core.Input;
using Evolve.Core.Simulation;

namespace Evolve.Core.Tests;

/// <summary>The M2 pending engine pieces (interactions.md §10.5) and the specs they unlock.</summary>
public class PendingPieceTests
{
    private static readonly PlayerCommand[] Idle = new PlayerCommand[SimConstants.MaxPlayers];
    private static StatDef Stat(string id) => TestContent.Base.Stats.Get(id);

    private static World Solo(params string[] loadout) =>
        new(TestContent.Base, new WorldSetup { PlayerCount = 1, PlayerLoadouts = [loadout.Length > 0 ? loadout : ["weapon/railgun"]] });

    [Fact]
    public void FocusSerum_AppliesOnlyWhileAimingByHand()
    {
        World w = Solo("weapon/railgun");
        w.GiveMutation(0, "mutation/focus-serum");
        float baseCrit = Stat("stat/crit-chance").Default;
        w.Step(Idle); // not aiming: fallback
        Assert.Equal(baseCrit, w.PlayerStat(0, Stat("stat/crit-chance")).Value, 3);
        var aim = new PlayerCommand[SimConstants.MaxPlayers];
        aim[0] = new PlayerCommand(0f, 0f, 1f, 0f, 0);
        w.Step(aim);
        Assert.Equal(baseCrit + 0.08f, w.PlayerStat(0, Stat("stat/crit-chance")).Value, 3);
    }

    [Fact]
    public void OverclockSerum_FlipsAtHalfHp()
    {
        World w = Solo();
        w.GiveMutation(0, "mutation/overclock-serum");
        w.Step(Idle);
        Assert.Equal(0.25f, w.PlayerStat(0, Stat("stat/attack-speed")).Value, 3);
        w.DamagePlayer(0, w.Hp(0) * 0.6f);
        w.Step(Idle);
        Assert.Equal(-0.15f, w.PlayerStat(0, Stat("stat/attack-speed")).Value, 3);
    }

    [Fact]
    public void SynapseRelay_AndVoltSets_RaiseChainStats()
    {
        World w = Solo();
        w.GiveMutation(0, "mutation/synapse-relay");
        Assert.Equal(1f, w.PlayerStat(0, Stat("stat/chain-jumps")).Value, 3);
        w.GiveMutation(0, "mutation/ionized-serum"); // Volt 2: +1 jump
        Assert.Equal(2f, w.PlayerStat(0, Stat("stat/chain-jumps")).Value, 3);
        w.GiveMutation(0, "mutation/galvanic-serum"); // Volt 3: chains can react
        Assert.Equal(1f, w.PlayerStat(0, Stat("stat/chain-can-react")).Value, 3);
    }

    [Fact]
    public void MoreChainJumps_MeansMoreChainHits()
    {
        int ChainHits(bool relay)
        {
            World w = Solo("weapon/tesla-coil");
            if (relay) w.GiveMutation(0, "mutation/synapse-relay");
            (float x, float y) = w.Position(0);
            for (int i = 0; i < 6; i++) w.SpawnEnemy("enemy/brute", x + 2.5f + i * 1.4f, y);
            int hits = 0;
            for (int t = 0; t < 120; t++)
            {
                w.Step(Idle);
                foreach (SimEvent e in w.Events) if (e.Type == SimEventType.Hit) hits++;
            }
            return hits;
        }
        Assert.True(ChainHits(true) > ChainHits(false));
    }

    [Fact]
    public void ConditionalModifiers_AreRemovedWithTheirMutation()
    {
        World w = Solo();
        w.GiveMutation(0, "mutation/overclock-serum");
        w.Step(Idle);
        Assert.True(w.RemoveMutation(0, "mutation/overclock-serum"));
        w.Step(Idle);
        Assert.Equal(0f, w.PlayerStat(0, Stat("stat/attack-speed")).Value, 3);
    }

    // ---------------------------------------------------------------- batch B: cooldowns, dash end, vent, effect zones, knockback

    private static PlayerCommand[] Press(uint buttons, float mx = 0f, float my = 0f)
    {
        var c = new PlayerCommand[SimConstants.MaxPlayers];
        c[0] = new PlayerCommand(mx, my, 0f, 0f, buttons);
        return c;
    }

    private static int AreaHits(World w) => w.Events.ToArray().Count(e => e.Type == SimEventType.Hit && e.Owner == 0 && e.Weapon < 0);
    private static EnemyState Enemy(World w, int id) => w.Enemies.ToArray().First(e => e.Id == id);

    [Fact]
    public void Myo3_ShockwaveOnHurt_HasA90FrameCooldown()
    {
        World w = Solo();
        foreach (string m in new[] { "adrenal-serum", "hypertrophy-serum", "reactive-plating" }) w.GiveMutation(0, "mutation/" + m);
        (float x, float y) = w.Position(0);
        w.SpawnEnemy("enemy/brute", x + 1.5f, y);
        int Hurt()
        {
            w.DamagePlayer(0, 5f);
            int hits = 0;
            for (int t = 0; t < 2; t++) { w.Step(Idle); hits += AreaHits(w); }
            return hits;
        }
        Assert.Equal(1, Hurt());
        for (int t = 0; t < 40; t++) w.Step(Idle);
        Assert.Equal(0, Hurt()); // inside the 90 f cooldown
        for (int t = 0; t < 60; t++) w.Step(Idle);
        Assert.Equal(1, Hurt());
    }

    [Fact]
    public void Myo3_ShockwaveScalesWithArmor_AndPushesEnemies()
    {
        World w = Solo();
        foreach (string m in new[] { "adrenal-serum", "hypertrophy-serum", "reactive-plating" }) w.GiveMutation(0, "mutation/" + m);
        (float x, float y) = w.Position(0);
        int id = w.SpawnEnemy("enemy/brute", x + 1.5f, y);
        float before = Enemy(w, id).X;
        w.DamagePlayer(0, 5f);
        w.Step(Idle);
        SimEvent hit = w.Events.ToArray().First(e => e.Type == SimEventType.Hit && e.Weapon < 0);
        Assert.True(hit.Amount > 10f, $"armor should add damage, got {hit.Amount}");
        Assert.True(Enemy(w, id).X > before + 0.5f, "the shockwave pushes away from the player");
    }

    [Fact]
    public void SpringTendons_ShockwaveLandsWhereTheDashEnds_AndPushes_ButNotTheSentry()
    {
        World w = Solo();
        w.GiveMutation(0, "mutation/spring-tendons");
        (float x, float y) = w.Position(0);
        float d = TestContent.Base.Combat.DashDistance;
        int start = w.SpawnEnemy("enemy/brute", x - 1.5f, y);
        int end = w.SpawnEnemy("enemy/brute", x + d + 1.5f, y + 0.3f);
        int sentry = w.SpawnEnemy("enemy/sentry", x + d, y - 1.5f);
        float endX = Enemy(w, end).X;
        (float sx, float sy) = (Enemy(w, sentry).X, Enemy(w, sentry).Y);
        w.Step(Press((uint)CommandButtons.Dash, 1f, 0f));
        var areaHit = new HashSet<int>();
        for (int t = 0; t < TestContent.Base.Combat.DashTicks + 2; t++)
        {
            w.Step(Idle);
            foreach (SimEvent e in w.Events) if (e.Type == SimEventType.Hit && e.Weapon < 0) areaHit.Add(e.EntityId);
        }
        Assert.Contains(end, areaHit);
        Assert.Contains(sentry, areaHit);
        Assert.DoesNotContain(start, areaHit); // nothing where the dash started
        Assert.True(Enemy(w, end).X > endX + 0.5f, "pushed away");
        Assert.Equal(sx, Enemy(w, sentry).X, 3); // resist.displace: immune
        Assert.Equal(sy, Enemy(w, sentry).Y, 3);
    }

    [Fact]
    public void DischargeCoil_PulsesWhenTheVentStarts()
    {
        var w = new World(TestContent.Base, new WorldSetup { PlayerCount = 1, PlayerCharacters = ["character/overclocked"] });
        w.GiveMutation(0, "mutation/discharge-coil");
        (float x, float y) = w.Position(0);
        int id = w.SpawnEnemy("enemy/brute", x + 2.5f, y);
        w.SetMechanicGaugeForTest(0, 0.99f);
        int ventTick = -1, firstArea = -1;
        for (int t = 0; t < 400 && (ventTick < 0 || firstArea < 0); t++)
        {
            w.Step(Idle);
            foreach (SimEvent e in w.Events)
                if (e.Type == SimEventType.Mechanic && e.Owner == 0 && (int)e.Amount == (int)Characters.MechanicSignal.ActiveStart && ventTick < 0) ventTick = w.Tick;
            if (firstArea < 0 && AreaHits(w) > 0) firstArea = w.Tick;
        }
        Assert.True(ventTick > 0, "the vent never started");
        Assert.InRange(firstArea - ventTick, 0, 1);
    }

    [Fact]
    public void FrostTreads_LeavesChillingPatches_CappedAtTwo()
    {
        World w = Solo();
        w.GiveMutation(0, "mutation/frost-treads");
        (float x, float y) = w.Position(0);
        int id = w.SpawnEnemy("enemy/brute", x, y + 1f);
        int Patches() => w.Zones.ToArray().Count(z => z.Owner == 0 && !z.Hostile && z.Weapon < 0);
        w.Step(Press((uint)CommandButtons.Dash, 1f, 0f));
        Assert.Equal(1, Patches());
        w.Step(Idle);
        Assert.True(w.StatusStacks(id, "status/chill") >= 1, "the patch chills enemies inside");
        for (int i = 0; i < 3; i++)
        {
            for (int t = 0; t < 100; t++) w.Step(Idle); // past the dash cooldown
            w.Step(Press((uint)CommandButtons.Dash, i % 2 == 0 ? -1f : 1f, 0f));
        }
        Assert.Equal(2, Patches());
    }
}
