using Evolve.Core.Encounters;
using Evolve.Core.Replay;
using Evolve.Core.Runs;
using Evolve.Core.Simulation;

namespace Evolve.Core.Tests;

/// <summary>M3 Issue 13: the boss framework and the Warden Unit (warden-unit.md).</summary>
public class BossTests
{
    private static readonly PlayerCommand[] Idle = new PlayerCommand[SimConstants.MaxPlayers];

    private static World WardenWave(int players = 1)
    {
        var w = new World(TestContent.Base, new WorldSetup { PlayerCount = players, Wave = "wave/warden-unit", Seed = 12,
                                                         PlayerWeapons = Enumerable.Repeat("weapon/security-smg", players).ToArray() });
        for (int p = 0; p < players; p++) w.SetGodMode(p, true);
        w.Step(Idle);
        return w;
    }

    private static EnemyState Boss(World w) => w.Enemies.ToArray().First(e => e.Id == w.BossBar!.Value.EnemyId);

    [Theory]
    [InlineData(1, 1f)]
    [InlineData(4, 3.3f)]
    public void BossHp_ScalesByThePlayerCount(int players, float scale)
    {
        World w = WardenWave(players);
        Assert.Equal(2400f * scale, w.BossBar!.Value.MaxHp, 0); // warden-unit.json (human-strength retune 2026-11-13)
        Assert.Equal([0.65f, 0.35f], w.BossBar!.Value.Thresholds); // phase 3 from 35% (warden-unit.md 2026-11-13)
    }

    [Fact]
    public void ABigHit_ClampsAtTheThreshold_ThenTheBreatherShieldsIt()
    {
        World w = WardenWave();
        int id = w.BossBar!.Value.EnemyId;
        float max = w.BossBar!.Value.MaxHp;
        w.DamageEnemyForTest(id, max * 2f); // far more than its HP
        Assert.Equal(max * 0.65f, Boss(w).Hp, 1);
        Assert.Equal(1, Boss(w).BossPhase);
        Assert.True(w.BossBar!.Value.Breather);
        w.DamageEnemyForTest(id, 500f);
        Assert.Equal(max * 0.65f, Boss(w).Hp, 1); // shielded
        for (int t = 0; t < 125; t++) w.Step(Idle);
        Assert.False(w.BossBar!.Value.Breather);
        w.DamageEnemyForTest(id, max * 2f);
        Assert.Equal(2, Boss(w).BossPhase); // the next threshold, not dead
    }

    [Fact]
    public void ThePhaseSetsTheArmor()
    {
        World w = WardenWave();
        int id = w.BossBar!.Value.EnemyId;
        w.DamageEnemyForTest(id, 1e6f);
        for (int t = 0; t < 125; t++) w.Step(Idle);
        w.DamageEnemyForTest(id, 1e6f);
        Assert.Equal(2, Boss(w).BossPhase); // phase 3: armor 2 (from data), not the body's 6
    }

    [Fact]
    public void TheWave_EndsWhenTheBossDies_InItsLastPhase()
    {
        World w = WardenWave();
        int id = w.BossBar!.Value.EnemyId;
        for (int k = 0; k < 3; k++)
        {
            w.DamageEnemyForTest(id, 1e6f);
            for (int t = 0; t < 125; t++) w.Step(Idle);
        }
        Assert.Equal(ObjectiveStatus.Success, w.Wave!.Value.Status);
    }

    [Fact]
    public void TheWarden_DeploysSentries_ThenAttacksWithTelegraphs_AndOverheats()
    {
        World w = WardenWave();
        int sentry = TestContent.Base.EnemyIndex("enemy/sentry");
        bool arc = false, line = false, sentries = false, overheat = false;
        for (int t = 0; t < 20 * SimConstants.TickRate; t++)
        {
            w.Step(Idle);
            foreach (TelegraphState tg in w.Telegraphs)
            {
                arc |= tg.Shape == TelegraphShape.Arc;
                line |= tg.Shape == TelegraphShape.Line;
            }
            sentries |= w.Enemies.ToArray().Any(e => e.Def == sentry && !e.Dead);
            overheat |= Boss(w).VulnBonus > 0f;
        }
        Assert.True(sentries, "phase 1 starts with a Sentry deploy");
        Assert.True(line, "charges and beams show lanes");
        Assert.True(arc || overheat, "it sweeps (the sector) or overheats after one");
    }

    [Fact]
    public void TheHardLimit_TheWardenWithdraws_TheWaveFails_TheRunGoesOn()
    {
        var s = new RunSession(TestContent.Base, new WorldSetup { PlayerCount = 1, Run = "run/biome-1", Seed = 4, PlayerWeapons = ["weapon/security-smg"] });
        s.Console("god on");
        for (int slot = 0; slot < 3; slot++)
        {
            Assert.True(s.Console("wave win").Ok);
            Assert.True(s.Act(new BreakCommand(0, "action/ready")).Ok);
            s.Step(Idle);
        }
        Assert.Equal("slot-role/mini-boss", s.World.Run!.Value.Role);
        Assert.True(s.Console("drop weapon 1").Ok); // it can't be beaten unarmed
        for (int t = 0; t < 160 * SimConstants.TickRate && !s.World.InBreak; t++) s.Step(Idle);
        Assert.True(s.World.InBreak, "the run goes on");
        Assert.True(s.World.WaveTimedOut);
        Assert.Null(s.World.BossBar); // it left
    }

    /// <summary>XP gained across one call, allowing one level-up in between.</summary>
    private static float XpGained(World w, int p, Action act)
    {
        int level = w.Level(p);
        float xp = w.Xp(p), toNext = w.XpToNext(p);
        act();
        return w.Level(p) == level ? w.Xp(p) - xp : toNext - xp + w.Xp(p);
    }

    [Fact]
    public void ABossPaysEachPlayer_AboutTheSoloReward_AtEveryPlayerCount()
    {
        // Q-152 (a): rewardByPlayers [1, 1.4, 1.75, 2.1] (= N / currencyMultiplier) cancels the per-kill division by the player count (Q-052).
        float Gain(int players)
        {
            World w = WardenWave(players);
            int id = w.BossBar!.Value.EnemyId;
            for (int k = 0; k < 2; k++)
            {
                w.DamageEnemyForTest(id, 1e6f);
                for (int t = 0; t < 125; t++) w.Step(Idle);
            }
            return XpGained(w, 0, () => w.DamageEnemyForTest(id, 1e6f)); // the killing blow, last phase
        }
        float solo = Gain(1);
        Assert.True(solo > 0f);
        for (int n = 2; n <= 4; n++) Assert.InRange(Gain(n), solo * 0.9f, solo * 1.1f);
    }
}

