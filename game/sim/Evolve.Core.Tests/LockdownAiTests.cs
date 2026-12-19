using Evolve.Core.Content;
using Evolve.Core.Encounters;
using Evolve.Core.Simulation;

namespace Evolve.Core.Tests;

/// <summary>M3 Issues 14–15: the Lockdown AI (lockdown-ai.md): core shell, terminals, doors, sync.</summary>
public class LockdownAiTests
{
    private static readonly PlayerCommand[] Idle = new PlayerCommand[SimConstants.MaxPlayers];
    private static int Seconds(float s) => (int)(s * SimConstants.TickRate);

    private static World Fight(bool pattern, int players = 1)
    {
        var w = new World(TestContent.Lockdown(pattern), new WorldSetup { PlayerCount = players, Wave = "wave/lockdown-ai", Seed = 13,
                                                         PlayerWeapons = Enumerable.Repeat("weapon/railgun", players).ToArray() });
        for (int p = 0; p < players; p++) w.SetGodMode(p, true);
        w.Step(Idle);
        return w;
    }

    private static EnemyState Core(World w) => w.Enemies.ToArray().First(e => e.Id == w.BossBar!.Value.EnemyId);
    private static bool Shelled(World w) => w.IsShelled(w.BossBar!.Value.EnemyId);
    private static int[] Lit(World w) => w.Enemies.ToArray().Where(e => !e.Dead && w.Content.EnemyList[e.Def].Id == "enemy/terminal").Select(e => e.Id).ToArray();
    private static void Steps(World w, int n) { for (int t = 0; t < n; t++) w.Step(Idle); }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TheCore_IsShelled_UntilATerminalIsArmed_ThenOpensForItsWindow(bool pattern)
    {
        World w = Fight(pattern);
        Assert.True(Shelled(w));
        float hp = Core(w).Hp;
        w.DamageEnemyForTest(Core(w).Id, 500f);
        Assert.Equal(hp, Core(w).Hp); // the shell takes nothing
        Steps(w, Seconds(8.2f)); // the intro
        int[] lit = Lit(w);
        Assert.Single(lit); // phase 1: one terminal at a time
        w.KillEnemy(lit[0], 0); // armed
        w.Step(Idle);
        Assert.False(Shelled(w));
        Steps(w, Seconds(7.1f)); // windowSeconds 7 (human-strength retune 2026-11-13)
        Assert.True(Shelled(w)); // the window closed
        Steps(w, Seconds(2.1f)); // relightSeconds 2
        Assert.Single(Lit(w)); // the next one, clockwise
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Phase2_RaisesADoorLine_ThatBlocksBodies_ButNotShots(bool pattern)
    {
        World w = Fight(pattern);
        Steps(w, Seconds(8.2f));
        w.KillEnemy(Lit(w)[0], 0);
        w.Step(Idle);
        w.DamageEnemyForTest(Core(w).Id, 1e6f); // to the 70% threshold
        Assert.Equal(1, Core(w).BossPhase);
        w.Step(Idle); // the director sees the new phase
        Assert.NotEmpty(w.FeatureAreas(EngineFeatures.Door, warned: true));
        Assert.Empty(w.Walls);
        w.SetPlayerPosition(0, 10f, 0.1f); // standing on the line as it rises
        Steps(w, 91);
        Assert.Equal(4, w.Walls.Count); // the line's 4 segments
        Assert.True(MathF.Abs(w.Position(0).Y) > 0.4f, "pushed out of the rising door");
        Assert.True(w.Arena.Blocked(10f, 0f, 0.2f));
        Assert.True(w.Arena.ShotClear(10f, 5f, 10f, -5f), "shots pass through doors");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Solo_Phase2_OneTerminalOpensTheCore(bool pattern)
    {
        World w = Fight(pattern);
        Steps(w, Seconds(8.2f));
        w.KillEnemy(Lit(w)[0], 0);
        w.Step(Idle);
        w.DamageEnemyForTest(Core(w).Id, 1e6f);
        Steps(w, 92 + Seconds(3.2f)); // doors up, then relight
        Assert.Equal(4, Lit(w).Length); // phases 2–3 light every terminal
        Assert.Equal(1, Encounters.Patterns.TerminalSyncPiece.Needed(1, 2, false, 0));
        w.KillEnemy(Lit(w)[0], 0);
        w.Step(Idle);
        w.Step(Idle);
        Assert.False(Shelled(w));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TwoPlayers_NeedTwoSectors_AFailedSyncResets_AndThreeFailsDropTheNeed(bool pattern)
    {
        World w = Fight(pattern, players: 2);
        for (int p = 1; p <= 2; p++) Assert.True(Debug.DebugConsole.Execute(w, $"drop weapon 1 {p}").Ok); // only scripted kills arm terminals
        Steps(w, Seconds(8.2f));
        w.KillEnemy(Lit(w)[0], 0);
        w.Step(Idle);
        w.DamageEnemyForTest(Core(w).Id, 1e6f);
        Steps(w, 92 + Seconds(3.2f));
        Assert.Equal(2, Encounters.Patterns.TerminalSyncPiece.Needed(2, 2, false, 0));
        for (int fail = 0; fail < 3; fail++)
        {
            Assert.Equal(4, Lit(w).Length);
            w.KillEnemy(Lit(w)[0], 0); // one sector only
            Steps(w, Seconds(3f + fail + 0.3f)); // the sync window, 1 s wider each fail
            Assert.True(Shelled(w), $"fail {fail + 1}: still shelled");
            Steps(w, Seconds(2.2f)); // relight
        }
        Assert.Equal(1, Encounters.Patterns.TerminalSyncPiece.Needed(2, 2, false, 1)); // anti-stall: one terminal fewer
        w.KillEnemy(Lit(w)[0], 0);
        w.Step(Idle);
        w.Step(Idle);
        Assert.False(Shelled(w));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TheFight_EndsWhenTheCoreDies(bool pattern)
    {
        World w = Fight(pattern);
        Steps(w, Seconds(8.2f));
        for (int phase = 0; phase < 3; phase++)
        {
            for (int t = 0; t < Seconds(8) && Lit(w).Length == 0; t++) w.Step(Idle);
            w.KillEnemy(Lit(w)[0], 0);
            w.Step(Idle);
            w.Step(Idle);
            w.DamageEnemyForTest(Core(w).Id, 1e6f);
            if (phase < 2) Steps(w, 125 + 92);
        }
        // Meltdown (10%): no terminals; after the breather the core stays open.
        Steps(w, 125);
        Assert.False(Shelled(w));
        Assert.Equal("CORE EXPOSED", w.Wave!.Value.Text);
        Assert.Empty(Lit(w));
        w.DamageEnemyForTest(Core(w).Id, 1e6f);
        w.Step(Idle);
        Assert.Equal(ObjectiveStatus.Success, w.Wave!.Value.Status);
    }
}

public class LockdownAiBotTests
{
    [Theory]
    [InlineData(1, false)]
    [InlineData(2, false)]
    [InlineData(1, true)]
    [InlineData(2, true)]
    public void Bots_FinishTheFight_BeforeTheHardLimit(int players, bool pattern)
    {
        var w = new World(TestContent.Lockdown(pattern), new WorldSetup { PlayerCount = players, Wave = "wave/lockdown-ai", Seed = 13,
                                                         PlayerWeapons = Enumerable.Repeat("weapon/railgun", players).ToArray() });
        for (int p = 0; p < players; p++)
        {
            w.SetGodMode(p, true);
            // A W5-like build (the spec assumes ~140 single-target DPS per player by the boss).
            w.RemoveWeapon(p, 0);
            foreach (string wpn in new[] { "weapon/railgun", "weapon/flare-pistol", "weapon/security-smg", "weapon/cryo-grenade" }) w.AddWeapon(p, wpn, 3);
        }
        var commands = new PlayerCommand[SimConstants.MaxPlayers];
        var log = new System.Text.StringBuilder();
        string lastText = "";
        for (int t = 0; t < 240 * SimConstants.TickRate && w.Wave!.Value.Status == ObjectiveStatus.Running; t++)
        {
            Bots.BotInput.Fill(w, commands);
            w.Step(commands);
            if (w.Wave!.Value.Text != lastText && log.Length < 1500) { lastText = w.Wave!.Value.Text; log.Append($"{t / 60}s {lastText} [{w.BossBar?.Hp:0} p{w.BossBar?.Phase}]; "); }
        }
        Assert.True(w.Wave!.Value.Status == ObjectiveStatus.Success, log.ToString());
    }
}

public class LockdownAiAttackTests
{
    private static readonly PlayerCommand[] Idle = new PlayerCommand[SimConstants.MaxPlayers];
    private static int Seconds(float s) => (int)(s * SimConstants.TickRate);

    private static (World W, int Core) ToPhase(bool pattern, int phase)
    {
        var w = new World(TestContent.Lockdown(pattern), new WorldSetup { PlayerCount = 1, Wave = "wave/lockdown-ai", Seed = 21, PlayerWeapons = ["weapon/railgun"] });
        w.SetGodMode(0, true);
        w.Step(Idle);
        int core = w.BossBar!.Value.EnemyId;
        for (int k = 0; k < phase; k++)
        {
            for (int t = 0; t < Seconds(12) && !w.Enemies.ToArray().Any(e => !e.Dead && w.Content.EnemyList[e.Def].Id == "enemy/terminal"); t++) w.Step(Idle);
            w.KillEnemy(w.Enemies.ToArray().First(e => !e.Dead && w.Content.EnemyList[e.Def].Id == "enemy/terminal").Id, 0);
            w.Step(Idle);
            w.Step(Idle);
            w.DamageEnemyForTest(core, 1e6f);
            for (int t = 0; t < 125 + 92; t++) w.Step(Idle);
        }
        return (w, core);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TheCore_Sweeps_AndDeploysTurrets(bool pattern)
    {
        (World w, _) = ToPhase(pattern, 0);
        bool arc = false, sentry = false;
        for (int t = 0; t < Seconds(25); t++)
        {
            w.Step(Idle);
            arc |= w.Telegraphs.ToArray().Any(tg => tg.Shape == TelegraphShape.Arc);
            sentry |= w.Enemies.ToArray().Any(e => !e.Dead && w.Content.EnemyList[e.Def].Id == "enemy/sentry");
        }
        Assert.True(arc, "a sweep laser");
        Assert.True(sentry, "a turret deploy");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Phase2_TheNextDoorLine_RunsTheOtherWay(bool pattern)
    {
        (World w, _) = ToPhase(pattern, 1);
        Assert.Equal(1, w.BossBar!.Value.Phase);
        static bool Horizontal(Rect r) => r.MaxX - r.MinX > r.MaxY - r.MinY;
        Assert.NotEmpty(w.Walls);
        Assert.All(w.Walls, d => Assert.True(Horizontal(d), "phase 2 opens with the horizontal line"));
        for (int t = 0; t < Seconds(12) && !w.Enemies.ToArray().Any(e => !e.Dead && w.Content.EnemyList[e.Def].Id == "enemy/terminal"); t++) w.Step(Idle);
        w.KillEnemy(w.Enemies.ToArray().First(e => !e.Dead && w.Content.EnemyList[e.Def].Id == "enemy/terminal").Id, 0); // solo: 1 needed
        bool vertical = false;
        for (int t = 0; t < Seconds(20) && !vertical; t++)
        {
            w.Step(Idle);
            vertical = w.Walls.Count > 0 && w.Walls.All(d => !Horizontal(d));
        }
        Assert.True(vertical, "after the window the line drops and the vertical line seals");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Phase3_SegmentsDrop_AndTheFloorGoesLive(bool pattern)
    {
        (World w, _) = ToPhase(pattern, 2);
        Assert.Equal(2, w.BossBar!.Value.Phase);
        int most = 8, hostile = 0;
        for (int t = 0; t < Seconds(30); t++)
        {
            w.Step(Idle);
            most = Math.Min(most, w.Walls.Count);
            hostile = Math.Max(hostile, w.Zones.ToArray().Count(z => z.Hostile));
        }
        Assert.True(most is >= 4 and < 8, $"door patterns drop 1-4 segments at once (fewest up: {most})");
        Assert.True(hostile >= 2, "live floor bands");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Phase3_APurgeRing_FollowsTheWindow(bool pattern)
    {
        (World w, int core) = ToPhase(pattern, 2);
        for (int t = 0; t < Seconds(12) && !w.Enemies.ToArray().Any(e => !e.Dead && w.Content.EnemyList[e.Def].Id == "enemy/terminal"); t++) w.Step(Idle);
        w.KillEnemy(w.Enemies.ToArray().First(e => !e.Dead && w.Content.EnemyList[e.Def].Id == "enemy/terminal").Id, 0);
        w.Step(Idle);
        for (int t = 0; t < Seconds(6) && !w.IsShelled(core); t++) w.Step(Idle);
        bool ring = false;
        for (int t = 0; t < Seconds(4) && !ring; t++)
        {
            w.Step(Idle);
            ring = w.Telegraphs.ToArray().Any(tg => tg.Shape == TelegraphShape.Circle && tg.Length >= 20f);
        }
        Assert.True(ring, "the purge ring after the window");
    }

    // ---- 2026-11-16 lockdown boss pass (playtest M4 F2): the moves that didn't work or didn't show ----

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ThePurgeRing_ShowsWhereTheRingIs_AndHitsAPlayerItReaches(bool pattern)
    {
        (World w, int core) = ToPhase(pattern, 2);
        for (int t = 0; t < Seconds(12) && !w.Enemies.ToArray().Any(e => !e.Dead && w.Content.EnemyList[e.Def].Id == "enemy/terminal"); t++) w.Step(Idle);
        w.KillEnemy(w.Enemies.ToArray().First(e => !e.Dead && w.Content.EnemyList[e.Def].Id == "enemy/terminal").Id, 0);
        w.Step(Idle);
        for (int t = 0; t < Seconds(9) && !w.IsShelled(core); t++) w.Step(Idle);
        TelegraphState ring = default;
        for (int t = 0; t < Seconds(4) && ring.Id == 0; t++)
        {
            w.Step(Idle);
            ring = w.Telegraphs.ToArray().FirstOrDefault(tg => tg.Shape == TelegraphShape.Circle && tg.Length >= 20f);
        }
        Assert.True(ring.Id != 0, "a purge ring after the window");
        Assert.Equal(2f, ring.Ring, 0.01f); // the wind-up shows the ring charging at its start radius, not a full-arena disc
        w.SetPlayerPosition(0, 9f, 3f);      // ~9.5 u out: the ring reaches it ~0.6 s after impact
        float last = ring.Ring;
        bool grew = false, hit = false;
        for (int t = 0; t < Seconds(3) && w.Telegraphs.ToArray().Any(tg => tg.Id == ring.Id); t++)
        {
            w.SetPlayerPosition(0, 9f, 3f);
            w.Step(Idle);
            TelegraphState now = w.Telegraphs.ToArray().FirstOrDefault(tg => tg.Id == ring.Id);
            if (now.Id == 0) break;
            grew |= now.Ring > last + 1f;
            hit |= w.Events.Any(e => e.Type == SimEventType.PlayerHurt && e.EntityId == core);
        }
        Assert.True(grew, "the ring's radius travels outward (the client draws the band there)");
        Assert.True(hit, "the ring hits a player it passes");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ATurretDeploy_MarksThePodsImpactRing_ThenTheSentryLandsInIt(bool pattern)
    {
        (World w, _) = ToPhase(pattern, 0);
        TelegraphState pod = default;
        for (int t = 0; t < Seconds(25) && pod.Id == 0; t++)
        {
            w.Step(Idle);
            pod = w.Telegraphs.ToArray().FirstOrDefault(tg => tg.Shape == TelegraphShape.Circle && tg.EnemyId < 0 && tg.Length < 2f);
        }
        Assert.True(pod.Id != 0, "a pod impact ring (r 1.2) before the Sentry lands");
        Assert.True(pod.ImpactTick - pod.StartTick >= 45, "the pod's wind-up is the deploy wind-up");
        for (int t = 0; t < 50; t++) w.Step(Idle);
        Assert.Contains(w.Enemies.ToArray(), e => !e.Dead && w.Content.EnemyList[e.Def].Id == "enemy/sentry"
                                                 && MathF.Abs(e.X - pod.X) < 1.2f && MathF.Abs(e.Y - pod.Y) < 1.2f);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ADoorRisingUnderAPlayer_PushesThemOut_WithALightHit(bool pattern)
    {
        (World w, int core) = ToPhase(pattern, 0);
        for (int t = 0; t < Seconds(12) && !w.Enemies.ToArray().Any(e => !e.Dead && w.Content.EnemyList[e.Def].Id == "enemy/terminal"); t++) w.Step(Idle);
        w.KillEnemy(w.Enemies.ToArray().First(e => !e.Dead && w.Content.EnemyList[e.Def].Id == "enemy/terminal").Id, 0);
        w.Step(Idle);
        w.Step(Idle);
        w.DamageEnemyForTest(core, 1e6f); // 70%: phase 2's horizontal line rises in the breather (90 f)
        bool pushedHit = false;
        for (int t = 0; t < 120 && w.Walls.Count == 0; t++)
        {
            w.SetPlayerPosition(0, 6f, 0f); // standing on the line (E inner segment)
            w.Step(Idle);
            pushedHit |= w.Events.Any(e => e.Type == SimEventType.PlayerHurt && e.EntityId < 0);
        }
        Assert.NotEmpty(w.Walls);
        Assert.True(MathF.Abs(w.Position(0).Y) > 0.25f, "pushed off the line");
        Assert.True(pushedHit, "the push-out is a light hit");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ALiveFloor_StillRunningWhenMeltdownStarts_EndsAtOnce(bool pattern)
    {
        (World w, int core) = ToPhase(pattern, 2);
        static bool LiveFloor(World w) => w.Zones.ToArray().Any(z => z.Hostile && z.HurtsEnemies);
        bool crossed = false;
        for (int cycle = 0; cycle < 6 && !crossed; cycle++)
        {
            // Open a window, then wait inside it for a live floor (its warning or the live bands) and cross into Meltdown.
            for (int t = 0; t < Seconds(12) && !w.Enemies.ToArray().Any(e => !e.Dead && w.Content.EnemyList[e.Def].Id == "enemy/terminal"); t++) w.Step(Idle);
            w.KillEnemy(w.Enemies.ToArray().First(e => !e.Dead && w.Content.EnemyList[e.Def].Id == "enemy/terminal").Id, 0);
            w.Step(Idle);
            w.Step(Idle);
            for (int t = 0; t < Seconds(10) && !w.IsShelled(core); t++)
            {
                w.Step(Idle);
                if (!LiveFloor(w)) continue;
                w.DamageEnemyForTest(core, 1e6f); // 10%: Meltdown
                crossed = true;
                break;
            }
        }
        Assert.True(crossed, "a live floor ran during a window");
        w.Step(Idle);
        w.Step(Idle);
        Assert.Equal(3, w.BossBar!.Value.Phase);
        Assert.False(LiveFloor(w), "Meltdown has no live floor: the one still running ends");
        Assert.DoesNotContain(w.Telegraphs.ToArray(), t => t.EnemyId == core); // nor any band still in its warning
        for (int t = 0; t < Seconds(8); t++)
        {
            w.Step(Idle);
            Assert.False(LiveFloor(w), $"no live floor in Meltdown (tick {t})");
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Meltdown_ShutsTheShellForTheBreather_ThenStaysOpen_WithNoClosingWarning(bool pattern)
    {
        (World w, int core) = ToPhase(pattern, 3);
        Assert.Equal(3, w.BossBar!.Value.Phase);
        Assert.False(w.IsShelled(core)); // the breather is over: open for good
        Assert.True(float.IsPositiveInfinity(w.Wave!.Value.Sync!.OpenLeft), "no window timer: the core never closes again");
        (World w2, int core2) = ToPhase(pattern, 2);
        for (int t = 0; t < Seconds(12) && !w2.Enemies.ToArray().Any(e => !e.Dead && w2.Content.EnemyList[e.Def].Id == "enemy/terminal"); t++) w2.Step(Idle);
        w2.KillEnemy(w2.Enemies.ToArray().First(e => !e.Dead && w2.Content.EnemyList[e.Def].Id == "enemy/terminal").Id, 0);
        w2.Step(Idle);
        w2.Step(Idle);
        w2.DamageEnemyForTest(core2, 1e6f); // 10%: Meltdown's breather
        w2.Step(Idle);
        Assert.True(w2.IsShelled(core2), "the shell shuts for the breather, then blows open");
    }
}
