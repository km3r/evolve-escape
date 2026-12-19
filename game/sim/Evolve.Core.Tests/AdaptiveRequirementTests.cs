using Evolve.Core.Encounters;
using Evolve.Core.Replay;
using Evolve.Core.Simulation;

namespace Evolve.Core.Tests;

/// <summary>
/// M5 Issue 5: mechanic requirements follow the players up (Q-060, Q-155 b; levels-and-bosses.md "Co-op mechanics when
/// players are out"), while HP and spawns keep the run's player count.
/// </summary>
public class AdaptiveRequirementTests
{
    private static readonly PlayerCommand[] Idle = new PlayerCommand[SimConstants.MaxPlayers];

    /// <summary>A 4P run at the Hold wave (slot 5), everyone god-moded and parked far from the zones.</summary>
    private static (RunSession S, World W, ObjectiveZone A) Hold(int players = 4)
    {
        var s = new RunSession(TestContent.Base, new WorldSetup
        {
            PlayerCount = players, Run = "run/biome-1", Seed = 4,
            PlayerWeapons = Enumerable.Repeat("weapon/security-smg", players).ToArray(),
        }).SkipPrep();
        Assert.True(s.Console("run goto 5").Ok);
        s.Console("god all on");
        World w = s.World;
        s.Step(Idle);
        ObjectiveZone a = w.ObjectiveZones[0];
        for (int p = 0; p < players; p++) w.SetPlayerPosition(p, a.X + 30f, a.Y); // nobody in a zone
        return (s, w, a);
    }

    private static float Charge(RunSession s, World w, int ticks)
    {
        float before = w.ObjectiveZones[0].Fill;
        for (int t = 0; t < ticks; t++) s.Step(Idle);
        return w.ObjectiveZones[0].Fill - before;
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void Hold_OnePlayerInAZone_ChargesFaster_AsTeammatesGoDown(int outCount)
    {
        (RunSession s, World w, ObjectiveZone a) = Hold();
        w.SetPlayerPosition(0, a.X, a.Y);
        float allUp = Charge(s, w, 60);
        for (int p = 1; p <= outCount; p++) w.SetPlayerOut(p, true);
        float fewerUp = Charge(s, w, 60);
        Assert.True(fewerUp > allUp * 1.05f, $"A {4 - outCount}: {fewerUp} vs all up {allUp}");
        if (outCount == 3) Assert.True(fewerUp >= allUp * 1.9f, "alone: full rate and the 1P zone share"); // (1 / 0.5) ÷ (0.625 / 0.75)
    }

    [Fact]
    public void Hold_ADownedBodyInAZone_NeverCounts()
    {
        (RunSession s, World w, ObjectiveZone a) = Hold();
        w.SetPlayerPosition(0, a.X, a.Y);
        w.SetPlayerOut(0, true);
        Assert.Equal(0f, Charge(s, w, 60));
    }

    [Fact]
    public void Hold_ARevivedPlayer_CountsInAOnlyAfterTheGrace()
    {
        (RunSession s, World w, ObjectiveZone a) = Hold(2);
        int grace = 5 * SimConstants.TickRate;
        Assert.Equal(2, w.PlayersUpFor(grace));
        w.SetGodMode(1, false);
        w.DamagePlayer(1, 100000f);
        (float x, float y) = w.Position(1);
        w.SetPlayerPosition(0, x + 0.5f, y); // P1 revives P2
        for (int t = 0; t < 125 && w.IsOut(1); t++) s.Step(Idle);
        Assert.False(w.IsOut(1));
        Assert.Equal(1, w.PlayersUpFor(grace)); // P2 is up but not settled
        for (int t = 0; t < grace; t++) s.Step(Idle);
        Assert.Equal(2, w.PlayersUpFor(grace));
    }

    [Fact]
    public void Hold_HpAndSpawnsKeepTheRunCount()
    {
        (RunSession s, World w, _) = Hold();
        float budget = w.WaveThreatTarget;
        w.SetPlayerOut(1, true);
        w.SetPlayerOut(2, true);
        s.Step(Idle);
        Assert.Equal(4, w.Setup.PlayerCount);
        Assert.True(w.WaveThreatTarget >= budget); // the budget curve still reads N = 4 (it only rises over time)
    }

    // ---------------------------------------------------------------- Lockdown AI sync need

    private static World Lockdown(int players)
    {
        var w = new World(TestContent.Base, new WorldSetup { PlayerCount = players, Wave = "wave/lockdown-ai", Seed = 13,
                                                         PlayerWeapons = Enumerable.Repeat("weapon/railgun", players).ToArray() });
        for (int p = 0; p < players; p++) w.SetGodMode(p, true);
        w.Step(Idle);
        for (int p = 1; p <= players; p++) Assert.True(Debug.DebugConsole.Execute(w, $"drop weapon 1 {p}").Ok);
        Steps(w, (int)(8.2f * SimConstants.TickRate));
        w.KillEnemy(Lit(w)[0], 0); // phase 1: one terminal opens the core
        w.Step(Idle);
        w.DamageEnemyForTest(Core(w).Id, 1e6f); // into phase 2
        Steps(w, 92 + (int)(3.2f * SimConstants.TickRate));
        return w;
    }

    private static EnemyState Core(World w) => w.Enemies.ToArray().First(e => e.Id == w.BossBar!.Value.EnemyId);
    private static int[] Lit(World w) => w.Enemies.ToArray().Where(e => !e.Dead && TestContent.Base.EnemyList[e.Def].Id == "enemy/terminal").Select(e => e.Id).ToArray();
    private static void Steps(World w, int n) { for (int t = 0; t < n; t++) w.Step(Idle); }

    [Theory]
    [InlineData(3)]
    [InlineData(4)]
    public void Lockdown_TheSyncNeed_DropsToThePlayersUp(int players)
    {
        World w = Lockdown(players);
        Assert.Equal(4, Lit(w).Length);
        for (int p = 1; p < players; p++) w.SetPlayerOut(p, true); // only P1 up
        w.Step(Idle);
        Assert.Equal(1, w.Wave!.Value.Sync!.Needed);
        w.KillEnemy(Lit(w)[0], 0);
        w.Step(Idle);
        w.Step(Idle);
        Assert.False(w.IsShelled(Core(w).Id)); // one terminal is enough for one player up
    }

    [Fact]
    public void Lockdown_ARevive_NeverRaisesTheNeedMidCycle()
    {
        World w = Lockdown(3);
        w.SetPlayerOut(1, true);
        w.SetPlayerOut(2, true);
        w.Step(Idle);
        Assert.Equal(1, w.Wave!.Value.Sync!.Needed);
        w.SetPlayerOut(1, false); // back up mid-cycle
        w.SetPlayerOut(2, false);
        w.Step(Idle);
        Assert.Equal(1, w.Wave!.Value.Sync!.Needed); // latched until the next Light
    }

    // ---------------------------------------------------------------- Warden charge targets

    /// <summary>The player a charge telegraph points at: the one whose direction from the boss matches the line best.</summary>
    private static List<int> ChargeTargets(World w, int ticks)
    {
        var seen = new HashSet<int>();
        var targets = new List<int>();
        for (int t = 0; t < ticks; t++)
        {
            w.Step(Idle);
            foreach (TelegraphState tg in w.Telegraphs)
            {
                if (tg.Shape != TelegraphShape.Line || tg.Width < 1.5f || !seen.Add(tg.Id)) continue; // a charge lane (2.4 wide; sweep beams are 0.6)
                int best = -1;
                float bestDot = 0.9f;
                for (int p = 0; p < SimConstants.MaxPlayers; p++)
                {
                    if (!w.IsActive(p) || w.IsOut(p)) continue;
                    (float px, float py) = w.Position(p);
                    float dx = px - tg.X, dy = py - tg.Y, d = MathF.Sqrt(dx * dx + dy * dy);
                    float dot = d < 1e-3f ? 0f : (dx * tg.DirX + dy * tg.DirY) / d;
                    if (dot > bestDot) (best, bestDot) = (p, dot);
                }
                if (best >= 0) targets.Add(best);
            }
        }
        return targets;
    }

    [Theory]
    [InlineData(2, false)]
    [InlineData(4, false)]
    [InlineData(2, true)]
    [InlineData(4, true)]
    public void Warden_NeverChargesTheSamePlayerTwiceInARow(int players, bool pattern) // N1 Issue 8: also the pattern Warden (target/not-last)
    {
        var w = new World(TestContent.Warden(pattern), new WorldSetup { PlayerCount = players, Wave = "wave/warden-unit", Seed = 12,
                                                         PlayerWeapons = Enumerable.Repeat("weapon/security-smg", players).ToArray() });
        for (int p = 0; p < players; p++) w.SetGodMode(p, true);
        w.Step(Idle);
        // The players stand spread out around the arena centre, so each charge lane points at one of them.
        float[][] spots = [[-10f, -6f], [10f, -6f], [-10f, 6f], [10f, 6f]];
        for (int p = 0; p < players; p++) w.SetPlayerPosition(p, spots[p][0], spots[p][1]);
        List<int> targets = ChargeTargets(w, 60 * SimConstants.TickRate);
        Assert.True(targets.Count >= 3, $"the Warden charged {targets.Count} times");
        for (int i = 1; i < targets.Count; i++) Assert.True(targets[i - 1] != targets[i], string.Join(",", targets));
    }
}

