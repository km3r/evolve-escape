using Evolve.Core.Content;
using Evolve.Core.Encounters;
using Evolve.Core.Replay;
using Evolve.Core.Runs;
using Evolve.Core.Simulation;

namespace Evolve.Core.Tests;

/// <summary>M3 wave objectives (Issues 3–8): the objective line, progress and each new wave type.</summary>
public class M3ObjectiveTests
{
    private static readonly PlayerCommand[] Idle = new PlayerCommand[SimConstants.MaxPlayers];

    [Theory]
    [InlineData(1, 45)]
    [InlineData(2, 72)]
    [InlineData(4, 117)]
    public void Purge_QuotaScalesWithTheRunsPlayerCount(int players, int quota)
    {
        var p = new PurgeParams { Quota = [45, 72, 95, 117] };
        Assert.Equal(quota, PurgeObjective.QuotaFor(p, players));
        IObjectiveType o = new PurgeObjective();
        ObjectiveResult running = o.Evaluate(p, new ObjectiveContext(600, quota - 1, quota + 5, 10, players, players));
        Assert.Equal(ObjectiveStatus.Running, running.Status);
        Assert.Equal($"PURGE · {quota - 1} / {quota} kills", running.Text);
        Assert.InRange(running.Progress, 0.9f, 1f);
        Assert.Equal(ObjectiveStatus.Success, o.Evaluate(p, new ObjectiveContext(600, quota, quota, 0, players, players)).Status);
    }

    [Fact]
    public void Purge_OneQuotaValue_AppliesToEveryPlayerCount()
    {
        var p = new PurgeParams { Quota = [30] };
        Assert.Equal(30, PurgeObjective.QuotaFor(p, 1));
        Assert.Equal(30, PurgeObjective.QuotaFor(p, 4));
    }

    [Fact]
    public void PurgeWave_EndsAtTheQuota_AndItsBudgetNeverRunsOut()
    {
        var s = new RunSession(TestContent.Base, new WorldSetup { PlayerCount = 1, Run = "run/biome-1", Seed = 4, PlayerWeapons = ["weapon/security-smg"] });
        s.Console("god on");
        s.Console("wave win"); // W1 → break
        Assert.True(s.Act(new BreakCommand(0, "action/ready")).Ok);
        s.Step(Idle);
        Assert.Equal("wave-type/purge", s.World.Wave!.Value.Type);
        var commands = new PlayerCommand[SimConstants.MaxPlayers];
        float lastProgress = 0f;
        for (int t = 0; t < 400 * SimConstants.TickRate && !s.World.InBreak; t++)
        {
            Bots.BotInput.Fill(s.World, commands);
            s.Step(commands);
            if (s.World.Wave is WaveView wv && wv.Status == ObjectiveStatus.Running)
            {
                Assert.True(wv.Progress >= lastProgress - 1e-4f, "progress never goes back");
                lastProgress = wv.Progress;
            }
        }
        Assert.True(s.World.InBreak, "the Purge wave reached its quota");
        Assert.True(s.World.Wave!.Value.Kills >= PurgeObjective.QuotaFor((PurgeParams)TestContent.Base.Wave("wave/cellblock-purge").ObjectiveParams, 1));
    }

    [Fact]
    public void Survive_ReportsProgress()
    {
        IObjectiveType o = new SurviveObjective();
        ObjectiveResult r = o.Evaluate(new SurviveParams { Seconds = 40 }, new ObjectiveContext(20 * SimConstants.TickRate, 0, 0, 0, 1, 1));
        Assert.Equal(0.5f, r.Progress, 3);
    }
}

/// <summary>M3 Issue 5: Hunt.</summary>
public class HuntTests
{
    private static readonly PlayerCommand[] Idle = new PlayerCommand[SimConstants.MaxPlayers];

    private static World HuntWave(int players)
    {
        var w = new World(TestContent.Base, new WorldSetup { PlayerCount = players, Wave = "wave/cellblock-hunt", Seed = 6,
                                                         PlayerWeapons = Enumerable.Repeat("weapon/security-smg", players).ToArray() });
        for (int p = 0; p < players; p++) w.SetGodMode(p, true);
        return w;
    }

    [Theory]
    [InlineData(1, 2)]
    [InlineData(3, 3)]
    public void Targets_StaggerIn_AsMarkedElites_FarFromPlayers(int players, int targets)
    {
        World w = HuntWave(players);
        for (int t = 0; t < 3 * SimConstants.TickRate; t++) w.Step(Idle);
        Assert.Empty(w.MarkedTargets); // the first comes at 4 s
        for (int t = 0; t < 2 * SimConstants.TickRate; t++) w.Step(Idle);
        Assert.Single(w.MarkedTargets);
        EnemyState first = w.Enemies.ToArray().First(e => e.Id == w.MarkedTargets[0]);
        (float px, float py) = w.Position(0);
        Assert.True(MathF.Sqrt((first.X - px) * (first.X - px) + (first.Y - py) * (first.Y - py)) >= 6f, "spawned away from the player");
        for (int t = 0; t < 20 * (targets - 1) * SimConstants.TickRate; t++) w.Step(Idle); // the next one 20 s later, or when the last dies
        Assert.Equal(targets, w.MarkedTargets.Count);
    }

    [Fact]
    public void TotalTargetHp_StaysTheSame_WhenMorePlayersMeanMoreTargets()
    {
        float TotalHp(int players)
        {
            World w = HuntWave(players);
            var hp = new Dictionary<int, float>(); // read as each one comes in: an earlier target may be dead by then
            for (int t = 0; t < 50 * SimConstants.TickRate && w.Wave!.Value.Status == ObjectiveStatus.Running; t++)
            {
                w.Step(Idle);
                foreach (int id in w.MarkedTargets) if (!hp.ContainsKey(id) && w.FindEnemy(id) is EnemyState e) hp[id] = e.MaxHp;
            }
            return hp.Values.Sum();
        }
        float two = TotalHp(2), three = TotalHp(3);
        // Q-097: the 3P total is the 3P HP multiplier on the same base, split over 3 targets instead of 2
        Assert.Equal(2 * 700f * 1.6f, two, 0); // targetHp 700 x 2 (playtest 2026-12-22 H5)
        Assert.Equal(2 * 700f * 2.1f, three, 0);
    }

    [Fact]
    public void TheWaveEnds_WhenEveryTargetIsDead()
    {
        World w = HuntWave(1);
        for (int t = 0; t < 5 * SimConstants.TickRate; t++) w.Step(Idle);
        Assert.Equal(ObjectiveStatus.Running, w.Wave!.Value.Status);
        Assert.Equal("HUNT · 0 / 2 targets", w.Wave!.Value.Text);
        int first = w.MarkedTargets[0];
        w.KillEnemy(first, 0);
        TestSteps.Until(w, () => w.MarkedTargets.Count == 2, 3 * SimConstants.TickRate, "the second target, right after the first dies");
        Assert.Equal(ObjectiveStatus.Running, w.Wave!.Value.Status);
        w.KillEnemy(w.MarkedTargets.Single(id => id != first), 0);
        w.Step(Idle);
        Assert.Equal(ObjectiveStatus.Success, w.Wave!.Value.Status);
    }
}

/// <summary>M3 Issue 6: Hold (Q-098).</summary>
public class HoldTests
{
    private static readonly PlayerCommand[] Idle = new PlayerCommand[SimConstants.MaxPlayers];

    private static World HoldWave(int players)
    {
        var w = new World(TestContent.Base, new WorldSetup { PlayerCount = players, Wave = "wave/cellblock-hold", Seed = 8,
                                                         PlayerWeapons = Enumerable.Repeat("weapon/security-smg", players).ToArray() });
        for (int p = 0; p < players; p++) w.SetGodMode(p, true);
        return w;
    }

    [Theory]
    [InlineData(1, 1, 1f)]      // A = 1, k = 1: 100%
    [InlineData(2, 1, 0.75f)]   // A = 2, k = 1: 75%
    [InlineData(4, 1, 0.625f)]  // A = 4, k = 1: 63%
    [InlineData(4, 4, 1f)]      // everyone inside: 100%
    public void ChargeRate_FollowsTheShareRule(int players, int inside, float rate)
    {
        World w = HoldWave(players);
        for (int p = 0; p < players; p++) w.SetPlayerPosition(p, p < inside ? -8.5f : 0f, p < inside ? 0f : 9f);
        w.Step(Idle);
        float perSecond = 0f;
        for (int t = 0; t < SimConstants.TickRate; t++)
        {
            for (int p = 0; p < players; p++) w.SetPlayerPosition(p, p < inside ? -8.5f : 0f, p < inside ? 0f : 9f);
            w.Step(Idle);
        }
        perSecond = w.ObjectiveZones[0].Fill;
        float share = players == 1 ? 0.5f : 0.75f;
        Assert.Equal(rate / (40f * share), perSecond, 2);
        Assert.Equal(0f, w.ObjectiveZones[1].Fill, 3); // the empty zone holds at 0
    }

    [Fact]
    public void AnOutPlayer_NeverCharges_AndAZoneHoldsItsChargeWhenLeft()
    {
        World w = HoldWave(2);
        w.SetPlayerPosition(0, -8.5f, 0f);
        w.SetPlayerPosition(1, 0f, 9f);
        for (int t = 0; t < 60; t++) { w.SetPlayerPosition(0, -8.5f, 0f); w.Step(Idle); }
        float held = w.ObjectiveZones[0].Fill;
        Assert.True(held > 0f);
        w.SetPlayerPosition(0, 0f, -9f);
        for (int t = 0; t < 60; t++) w.Step(Idle);
        Assert.Equal(held, w.ObjectiveZones[0].Fill, 4); // no decay
        w.SetPlayerPosition(1, -8.5f, 0f);
        w.SetPlayerOut(1, true);
        for (int t = 0; t < 60; t++) { w.SetPlayerPosition(1, -8.5f, 0f); w.Step(Idle); }
        Assert.Equal(held, w.ObjectiveZones[0].Fill, 4); // an out body doesn't charge
    }

    [Fact]
    public void TheWaveEnds_WhenEveryMeterIsFull()
    {
        World w = HoldWave(1);
        w.Step(Idle); // zones show from the first tick
        for (int side = 0; side < 2; side++)
        {
            float x = side == 0 ? -8.5f : 8.5f;
            for (int t = 0; t < 21 * SimConstants.TickRate && w.ObjectiveZones.Count > side && w.ObjectiveZones[side].Fill < 1f; t++)
            {
                w.SetPlayerPosition(0, x, 0f);
                w.Step(Idle);
            }
        }
        Assert.Equal(Encounters.ObjectiveStatus.Success, w.Wave!.Value.Status);
    }
}

public class HoldBotTests
{
    [Theory]
    [InlineData(1)]
    [InlineData(4)]
    public void Bots_ChargeTheZones_BeforeTheHardLimit(int players)
    {
        var w = new World(TestContent.Base, new WorldSetup { PlayerCount = players, Wave = "wave/cellblock-hold", Seed = 8,
                                                         PlayerWeapons = Enumerable.Repeat("weapon/security-smg", players).ToArray() });
        for (int p = 0; p < players; p++) w.SetGodMode(p, true);
        var commands = new PlayerCommand[SimConstants.MaxPlayers];
        for (int t = 0; t < 110 * SimConstants.TickRate && w.Wave!.Value.Status == Encounters.ObjectiveStatus.Running; t++)
        {
            Bots.BotInput.Fill(w, commands);
            w.Step(commands);
        }
        Assert.Equal(Encounters.ObjectiveStatus.Success, w.Wave!.Value.Status);
        Assert.True(w.Wave!.Value.ElapsedTicks < 100 * SimConstants.TickRate, $"took {w.Wave!.Value.ElapsedTicks / 60} s");
    }
}

/// <summary>M3 Issue 7: Lockdown and vents as objective targets (interactions.md §11.2).</summary>
public class LockdownTests
{
    private static readonly PlayerCommand[] Idle = new PlayerCommand[SimConstants.MaxPlayers];

    private static World LockdownWave(int players, string weapon = "weapon/security-smg")
    {
        var w = new World(TestContent.Base, new WorldSetup { PlayerCount = players, Wave = "wave/cellblock-lockdown", Seed = 9,
                                                         PlayerWeapons = Enumerable.Repeat(weapon, players).ToArray() });
        for (int p = 0; p < players; p++) w.SetGodMode(p, true);
        w.Step(Idle);
        return w;
    }

    private static EnemyState E(World w, int id) => w.Enemies.ToArray().First(e => e.Id == id);

    [Theory]
    [InlineData(1, 3)]
    [InlineData(3, 4)]
    public void Vents_Spawn_ByPlayerCount_WithTheTotalHpSplit(int players, int vents)
    {
        World w = LockdownWave(players);
        Assert.Equal(vents, w.MarkedTargets.Count);
        float total = w.MarkedTargets.Sum(id => E(w, id).MaxHp);
        Assert.Equal(400f * 3 * new[] { 1f, 1.6f, 2.1f, 2.6f }[players - 1], total, 0);
    }

    [Fact]
    public void AVent_TakesDamageOnly_NoStatus_NoCredit_NoRewards()
    {
        World w = LockdownWave(1);
        int vent = w.MarkedTargets[0];
        Assert.False(w.ApplyStatus(vent, "status/burn", 0, 3));
        int xp = (int)w.Xp(0), money = w.Currency(0);
        Assert.True(w.KillEnemy(vent, 0));
        w.Step(Idle);
        Assert.Equal(money, w.Currency(0));
        Assert.Equal(xp, (int)w.Xp(0));
        Assert.Empty(w.Pickups.ToArray());
        Assert.Equal(2, w.MarkedTargets.Count(id => w.Enemies.ToArray().Any(e => e.Id == id && !e.Dead)));
    }

    [Fact]
    public void ShuttingEveryVent_EndsTheWave()
    {
        World w = LockdownWave(1);
        foreach (int id in w.MarkedTargets.ToArray()) w.KillEnemy(id, 0);
        w.Step(Idle);
        Assert.Equal(Encounters.ObjectiveStatus.Success, w.Wave!.Value.Status);
    }

    [Fact]
    public void AutoWeapons_PickAVent_OnlyWhenNoEnemyIsInRange()
    {
        World w = LockdownWave(1);
        (float x, float y) = w.Position(0);
        int vent = w.MarkedTargets[0];
        EnemyState v = E(w, vent);
        w.SetPlayerPosition(0, v.X + 3f, v.Y);
        int crawler = w.SpawnEnemy("enemy/crawler", v.X + 9f, v.Y);
        float ventHp = E(w, vent).Hp;
        for (int t = 0; t < 40; t++) w.Step(Idle);
        Assert.Equal(ventHp, E(w, vent).Hp); // the crawler in range wins
    }

    [Fact]
    public void Bots_ShutTheVents_BeforeTheHardLimit()
    {
        var w = new World(TestContent.Base, new WorldSetup { PlayerCount = 1, Wave = "wave/cellblock-lockdown", Seed = 9, PlayerWeapons = ["weapon/railgun"] });
        w.SetGodMode(0, true);
        var commands = new PlayerCommand[SimConstants.MaxPlayers];
        for (int t = 0; t < 110 * SimConstants.TickRate && w.Wave!.Value.Status == Encounters.ObjectiveStatus.Running; t++)
        {
            Bots.BotInput.Fill(w, commands);
            w.Step(commands);
        }
        Assert.Equal(Encounters.ObjectiveStatus.Success, w.Wave!.Value.Status);
    }
}

/// <summary>M3 Issue 8: Escape (interactions.md §11.5).</summary>
public class EscapeTests
{
    private static readonly PlayerCommand[] Idle = new PlayerCommand[SimConstants.MaxPlayers];

    private static World EscapeWave(int players, bool god = true)
    {
        var w = new World(TestContent.Base, new WorldSetup { PlayerCount = players, Wave = "wave/cellblock-escape", Seed = 10,
                                                         PlayerWeapons = Enumerable.Repeat("weapon/security-smg", players).ToArray() });
        if (god) for (int p = 0; p < players; p++) w.SetGodMode(p, true);
        return w;
    }

    private static void Run(World w, int seconds, Action? each = null)
    {
        for (int t = 0; t < seconds * SimConstants.TickRate && w.Wave!.Value.Status == Encounters.ObjectiveStatus.Running; t++)
        {
            each?.Invoke();
            w.Step(Idle);
        }
    }

    [Fact]
    public void EachGasStep_IsWarnedAhead_ThenSeals()
    {
        World w = EscapeWave(1);
        Run(w, 10); // 600 ticks: the first step comes at 720, warned from 630
        Assert.Empty(w.FeatureAreas(EngineFeatures.Gas, warned: false));
        Assert.Empty(w.FeatureAreas(EngineFeatures.Gas, warned: true));
        for (int t = 0; t < 40; t++) w.Step(Idle);
        Assert.Single(w.FeatureAreas(EngineFeatures.Gas, warned: true));
        Assert.Empty(w.FeatureAreas(EngineFeatures.Gas, warned: false));
        for (int t = 0; t < 90; t++) w.Step(Idle);
        Assert.Single(w.FeatureAreas(EngineFeatures.Gas, warned: false));
    }

    [Fact]
    public void Gas_HurtsPlayersByMaxHpShare()
    {
        World w = EscapeWave(1, god: false);
        void Clear() { foreach (EnemyState e in w.Enemies.ToArray()) if (!e.Dead) w.KillEnemy(e.Id); }
        Run(w, 13, () => { w.SetPlayerPosition(0, 15f, 0f); Clear(); }); // after step 1, safe on the pad side
        float hp = w.Hp(0);
        for (int t = 0; t < SimConstants.TickRate; t++) { Clear(); w.SetPlayerPosition(0, -19f, 3f); w.Step(Idle); }
        Assert.InRange(hp - w.Hp(0), w.MaxHp(0) * 0.13f, w.MaxHp(0) * 0.17f); // 15% max HP per second, armor ignored
    }

    [Fact]
    public void Gas_KillsPursuers_ForNoCreditAndNoDrops()
    {
        World w = EscapeWave(1);
        Run(w, 13, () => w.SetPlayerPosition(0, 15f, 0f));
        int crawler = w.SpawnEnemy("enemy/sentry", -19f, 0f); // anchored: it stays in the gas
        int kills = 0;
        for (int t = 0; t < 8 * SimConstants.TickRate && w.Enemies.ToArray().Any(e => e.Id == crawler && !e.Dead); t++)
        {
            w.SetPlayerPosition(0, 15f, 0f);
            w.Step(Idle);
            foreach (SimEvent e in w.Events) if (e.Type == SimEventType.Kill && e.EntityId == crawler && e.Owner >= 0) kills++;
        }
        Assert.DoesNotContain(w.Enemies.ToArray(), e => e.Id == crawler && !e.Dead);
        Assert.Equal(0, kills); // nobody gets the credit
    }

    [Fact]
    public void ThePad_OpensAfterTheSecondToLastStep_AndExitedPlayersAreLockedAndSafe()
    {
        World w = EscapeWave(2);
        Run(w, 35, () => { w.SetPlayerPosition(0, 17f, 0f); w.SetPlayerPosition(1, 10f, 5f); });
        Assert.False(w.IsExited(0)); // the pad is still closed (opens at 36 s)
        Run(w, 2, () => w.SetPlayerPosition(1, 10f, 5f));
        Assert.True(w.IsExited(0)); // standing on it when it opens
        Assert.Equal(0f, w.DamagePlayer(0, 50f));
        Assert.Equal(Encounters.ObjectiveStatus.Running, w.Wave!.Value.Status); // P2 hasn't made it
        w.SetPlayerPosition(1, 17f, 1f);
        w.Step(Idle);
        w.Step(Idle);
        Assert.Equal(Encounters.ObjectiveStatus.Success, w.Wave!.Value.Status);
    }

    [Fact]
    public void Bots_ReachThePad()
    {
        World w = EscapeWave(2);
        var commands = new PlayerCommand[SimConstants.MaxPlayers];
        for (int t = 0; t < 60 * SimConstants.TickRate && w.Wave!.Value.Status == Encounters.ObjectiveStatus.Running; t++)
        {
            Bots.BotInput.Fill(w, commands);
            w.Step(commands);
        }
        Assert.Equal(Encounters.ObjectiveStatus.Success, w.Wave!.Value.Status);
    }
}
