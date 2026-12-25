using Evolve.Core.Content;
using Evolve.Core.Replay;
using Evolve.Core.Simulation;

namespace Evolve.Core.Tests;

/// <summary>
/// M5 (Issue 5 rest): revive across doors in the Lockdown AI fight (lockdown-ai.md, levels-and-bosses.md). When a 2P+
/// player goes out with a charge left, the segment between their marker and the nearest up teammate opens after the
/// 60 f warning, and rises again when the revive ends or after reviveDoorSeconds. The overlay lives in the objective's
/// meters, which the state hash mixes, so replays cover it (these tests set the fight up by hand, so they don't replay).
/// </summary>
public class ReviveDoorTests
{
    private static readonly PlayerCommand[] Idle = new PlayerCommand[SimConstants.MaxPlayers];
    private const int Warn = 60;

    private static void Steps(RunSession s, int n) { for (int t = 0; t < n; t++) s.Step(Idle); }

    private static EnemyState Core(World w) => w.Enemies.ToArray().First(e => e.Id == w.BossBar!.Value.EnemyId);
    private static int[] Lit(World w) => w.Enemies.ToArray().Where(e => !e.Dead && w.Content.EnemyList[e.Def].Id == "enemy/terminal").Select(e => e.Id).ToArray();

    /// <summary>A run at the Lockdown AI in phase 2 (one door line), everyone god-moded, the line fully up.</summary>
    private static (RunSession S, World W, bool Horizontal) Phase2(bool pattern, int players)
    {
        var s = new RunSession(TestContent.Lockdown(pattern), new WorldSetup
        {
            PlayerCount = players, Run = "run/biome-1", Seed = 13,
            PlayerWeapons = Enumerable.Repeat("weapon/railgun", players).ToArray(),
        }).SkipPrep();
        Assert.True(s.Console("run goto 7").Ok);
        s.Console("god all on");
        World w = s.World;
        for (int p = 1; p <= players; p++) Assert.True(s.Console($"drop weapon 1 {p}").Ok); // only scripted kills arm terminals
        Steps(s, (int)(8.2f * SimConstants.TickRate));
        w.KillEnemy(Lit(w)[0], 0); // phase 1: one terminal opens the core
        s.Step(Idle);
        w.DamageEnemyForTest(Core(w).Id, 1e6f); // into phase 2: the door line rises in the breather
        Steps(s, 92 + (int)(3.2f * SimConstants.TickRate));
        Assert.Equal(4, w.Walls.Count);
        bool horizontal = w.Walls[0].MaxX - w.Walls[0].MinX > w.Walls[0].MaxY - w.Walls[0].MinY;
        return (s, w, horizontal);
    }

    /// <summary>P1 and P2 on opposite sides of the line, near its outer end (a marker never sits on a door).</summary>
    private static void Across(World w, bool horizontal)
    {
        if (horizontal) { w.SetPlayerPosition(0, 10f, 5f); w.SetPlayerPosition(1, 10f, -5f); }
        else { w.SetPlayerPosition(0, 5f, 8f); w.SetPlayerPosition(1, -5f, 8f); }
    }

    [Theory]
    [InlineData(2, false)]
    [InlineData(4, false)]
    [InlineData(2, true)]
    [InlineData(4, true)]
    public void ADownAcrossTheLine_OpensOneSegment_ThenItRisesAfterTheHold(int players, bool pattern)
    {
        (RunSession s, World w, bool horizontal) = Phase2(pattern, players);
        for (int p = 2; p < players; p++) w.SetPlayerOut(p, true); // only P1 and P2 matter here
        Across(w, horizontal);
        Assert.True(s.Console("out 2").Ok);
        s.Step(Idle);
        Assert.Equal(4, w.Walls.Count); // the drop warning: still closed
        Assert.NotEmpty(w.FeatureAreas(EngineFeatures.Door, warned: true));
        Steps(s, Warn);
        Assert.Equal(3, w.Walls.Count); // open: P1 can reach the marker
        Steps(s, 6 * SimConstants.TickRate - 5);
        Assert.Equal(3, w.Walls.Count); // still held (the revive hasn't ended)
        Steps(s, 10 + Warn);
        Assert.Equal(4, w.Walls.Count); // 6 s passed: it rose again after its warning
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TheDoorRises_WhenTheReviveEnds(bool pattern)
    {
        (RunSession s, World w, bool horizontal) = Phase2(pattern, 2);
        Across(w, horizontal);
        s.Console("out 2");
        Steps(s, Warn + 2);
        Assert.Equal(3, w.Walls.Count);
        Assert.True(s.Console("revive 2").Ok); // the revive ends (here at once)
        Steps(s, 2);
        Assert.NotEmpty(w.FeatureAreas(EngineFeatures.Door, warned: true)); // the rise warning
        Steps(s, Warn);
        Assert.Equal(4, w.Walls.Count);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void NoChargesLeft_OrTheSameSide_OpensNothing(bool pattern)
    {
        (RunSession s, World w, bool horizontal) = Phase2(pattern, 2);
        Across(w, horizontal);
        s.Console("charges 0");
        s.Console("out 2");
        Steps(s, Warn + 5);
        Assert.Equal(4, w.Walls.Count); // nobody can be revived: nothing to open for
        s.Console("revive 2");
        s.Console("charges 2");
        if (horizontal) w.SetPlayerPosition(1, 6f, 5f); else w.SetPlayerPosition(1, 5f, 4f); // P2 on P1's side
        s.Console("out 2");
        Steps(s, Warn + 5);
        Assert.Equal(4, w.Walls.Count);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Phase3_OppositeQuadrants_OpenOneSegmentOnEachArmOfTheShortWay(bool pattern)
    {
        (RunSession s, World w, _) = Phase2(pattern, 2);
        // Into phase 3 with P2 parked out (no charges, so no revive doors yet): the sync need drops to 1 (Q-060).
        s.Console("charges 0");
        w.SetPlayerOut(1, true);
        for (int t = 0; t < 12 * SimConstants.TickRate && Lit(w).Length == 0; t++) s.Step(Idle);
        w.KillEnemy(Lit(w)[0], 0);
        Steps(s, 2);
        w.DamageEnemyForTest(Core(w).Id, 1e6f);
        Steps(s, 125 + 92);
        Assert.Equal(8, w.Walls.Count); // the full cross, before the first pattern (8-12 s)
        w.SetPlayerOut(1, false);
        s.Console("charges 2");
        w.SetPlayerPosition(0, 8f, 6f);  // NE
        w.SetPlayerPosition(1, -8f, -6f); // SW: the opposite quadrant
        s.Console("out 2");
        Steps(s, Warn + 2);
        Assert.Equal(6, w.Walls.Count); // one segment on each of the two arms between them
    }
}
