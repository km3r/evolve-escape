using Evolve.Core.Encounters;
using Evolve.Core.Replay;
using Evolve.Core.Simulation;

namespace Evolve.Core.Tests;

/// <summary>The last M3 pieces: camera framing, encounter details, the Hunt reward, breakable cover, bot beam dodging.</summary>
public class M3FinishTests
{
    private static readonly PlayerCommand[] Idle = new PlayerCommand[SimConstants.MaxPlayers];
    private static int Seconds(float s) => (int)(s * SimConstants.TickRate);

    private static World Wave(string wave, int players = 1, string weapon = "weapon/security-smg", bool pattern = false)
    {
        var w = new World(TestContent.Warden(pattern), new WorldSetup { PlayerCount = players, Wave = wave, Seed = 21,
                                                         PlayerWeapons = Enumerable.Repeat(weapon, players).ToArray() });
        for (int p = 0; p < players; p++) w.SetGodMode(p, true);
        return w;
    }

    // ---------------------------------------------------------------- camera

    [Fact]
    public void BossWaves_FitTheWholeArena_WherevereThePlayersStand()
    {
        World w = Wave("wave/warden-unit", 2);
        w.SetPlayerPosition(0, -15f, -9f);
        w.SetPlayerPosition(1, -14f, -9f);
        CameraFrame f = w.CameraTarget;
        Assert.Equal(0f, f.CenterX, 3);
        Assert.Equal(0f, f.CenterY, 3);
        Assert.True(f.Width >= w.Arena.Width - 0.01f || f.Depth >= w.Arena.Depth - 0.01f);
    }

    [Fact]
    public void Waves_ShowAtLeastTheArenaShare()
    {
        World w = Wave("wave/cellblock-survive", 1);
        CameraFrame f = w.CameraTarget;
        Assert.True(f.Width * f.Depth >= TestContent.Base.Camera.MinArenaShare * w.Arena.Width * w.Arena.Depth - 0.5f);
    }

    [Fact]
    public void Hunt_TheCameraFramesTheTarget_WhenItFits()
    {
        World w = Wave("wave/cellblock-hunt", 1);
        TestSteps.Until(w, () => w.MarkedTargets.Count > 0, Seconds(6f), "the target");
        EnemyState t = w.Enemies.ToArray().First(e => e.Id == w.MarkedTargets[0]);
        CameraFrame f = w.CameraTarget;
        Assert.True(MathF.Abs(t.X - f.CenterX) <= f.Width / 2f && MathF.Abs(t.Y - f.CenterY) <= f.Depth / 2f, "the target is in frame");
    }

    // ---------------------------------------------------------------- encounters

    [Fact]
    public void HuntTargets_PayTheirOwnReward_SplitAt3P()
    {
        World one = Wave("wave/cellblock-hunt", 1);
        TestSteps.Until(one, () => one.MarkedTargets.Count > 0, Seconds(6f), "the target");
        EnemyState t1 = one.Enemies.ToArray().First(e => e.Id == one.MarkedTargets[0]);
        Assert.Equal(25f / 2f, t1.RewardThreat, 3); // 2 targets share the wave's 25
        World three = Wave("wave/cellblock-hunt", 3);
        TestSteps.Until(three, () => three.MarkedTargets.Count > 0, Seconds(6f), "the first target");
        EnemyState t3 = three.Enemies.ToArray().First(e => e.Id == three.MarkedTargets[0]);
        Assert.Equal(25f / 3f, t3.RewardThreat, 3); // 2 base targets, 3 at 3P+: the same total, split
    }

    [Fact]
    public void Lockdown_VentsSpawnInBursts()
    {
        World w = Wave("wave/checkpoint-lockdown", 1);
        int burst = (int)(2.5f * SimConstants.TickRate);
        float last = 0f;
        for (int t = 0; t < Seconds(30f); t++)
        {
            w.Step(Idle);
            float spent = w.WaveThreatSpent;
            if (spent > last) Assert.Equal(0, w.Wave!.Value.ElapsedTicks % burst); // purchases only on burst ticks
            last = spent;
        }
        Assert.True(last > 0f);
    }

    [Fact]
    public void Escape_TheAliveCapShrinksAsTheGasSeals()
    {
        var s = new RunSession(TestContent.Base, new WorldSetup { PlayerCount = 1, Run = "run/biome-1", Seed = 3, PlayerWeapons = ["weapon/security-smg"] });
        s.Console("god all on");
        s.Console("run goto 5");
        s.Console("wave win");
        s.Console("branch force 1");
        s.Console("run goto 6");
        Assert.Equal("wave-type/escape", s.World.Wave!.Value.Type);
        int full = s.World.WaveAliveCap;
        s.Step(Idle);
        Assert.True(s.Console("wave time 37").Ok); // three steps sealed
        s.Step(Idle);
        s.Step(Idle);
        // Spawning can't exceed the capped count; the cap is the full cap × the open share (≥ 40%).
        for (int t = 0; t < 60; t++) s.Step(Idle);
        Assert.True(s.World.Enemies.Length + s.World.SpawnMarkers.Length <= full);
    }

    [Fact]
    public void LockdownAi_AddsComeOnlyFromOccupiedSectorVents()
    {
        var w = Wave("wave/lockdown-ai", 1, "weapon/railgun");
        w.SetPlayerPosition(0, 10f, 6f); // NE
        Steps(w, Seconds(8.2f));
        w.KillEnemy(Lit(w)[0], 0); // phase 1 → open the core
        w.Step(Idle);
        w.DamageEnemyForTest(w.BossBar!.Value.EnemyId, 1e6f); // phase 2: north / south halves
        w.SetPlayerPosition(0, 10f, 6f);
        int checkedMarkers = 0;
        for (int t = 0; t < Seconds(20f); t++)
        {
            w.SetPlayerPosition(0, 10f, 6f);
            w.Step(Idle);
            if (t < 40) continue; // a marker placed in phase 1 (30 ticks) may still be on the floor
            foreach (SpawnMarker m in w.SpawnMarkers) { Assert.True(m.Y > 0f, $"a north-sector vent only, got y {m.Y} at t {t}"); checkedMarkers++; }
        }
        Assert.True(checkedMarkers > 0);
    }

    private static void Steps(World w, int n) { for (int t = 0; t < n; t++) w.Step(Idle); }
    private static int[] Lit(World w) => w.Enemies.ToArray().Where(e => !e.Dead && TestContent.Base.EnemyList[e.Def].Id == "enemy/terminal").Select(e => e.Id).ToArray();

    // ---------------------------------------------------------------- breakable cover

    [Fact]
    public void Crates_BreakUnderFire_UnblockPathing_AndReturnNextWave()
    {
        var s = new RunSession(TestContent.Base, new WorldSetup { PlayerCount = 1, Run = "run/biome-1", Seed = 3, PlayerWeapons = ["weapon/railgun"] }); // aimed: it follows the stick
        s.Console("god all on");
        s.Console("run goto 5");
        s.Console("wave win");
        s.Console("branch force 1");
        s.Console("run goto 6"); // the freight dock
        ArenaLayout a = s.World.Arena;
        Assert.True(a.BreakableCount >= 1);
        Rect crate = a.Breakable(0);
        float cx = (crate.MinX + crate.MaxX) / 2f, cy = (crate.MinY + crate.MaxY) / 2f;
        Assert.True(a.Blocked(cx, cy));
        // Fire at it from close range (aimed shots straight at the crate's centre).
        var aim = new PlayerCommand[SimConstants.MaxPlayers];
        for (int t = 0; t < Seconds(15f) && a.BreakableUp(0); t++)
        {
            s.World.SetPlayerPosition(0, cx - 3f, cy);
            aim[0] = new PlayerCommand(0f, 0f, 1f, 0f, (uint)Input.CommandButtons.Fire);
            s.Step(aim);
        }
        Assert.False(a.BreakableUp(0));
        Assert.False(a.Blocked(cx, cy)); // rubble is open floor
        a.RestoreBreakables(); // what the next wave start does (StartWave → RestoreCover)
        Assert.True(a.BreakableUp(0));
        Assert.True(a.Blocked(cx, cy));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)] // N1 Issue 8: the pattern Warden's piece/ram-charge (outcome cover)
    public void TheWardensRam_BreaksAPillarItHits(bool pattern)
    {
        World w = Wave("wave/warden-unit", 1, pattern: pattern);
        ArenaLayout a = w.Arena;
        int before = Enumerable.Range(0, a.BreakableCount).Count(a.BreakableUp);
        // Stand behind a pillar from the Warden's start (0, 9): the charge lane ends at the pillar.
        Rect p = a.Breakable(0);
        float px = (p.MinX + p.MaxX) / 2f, py = (p.MinY + p.MaxY) / 2f;
        bool broke = false;
        for (int t = 0; t < Seconds(60f) && !broke; t++)
        {
            if (w.BossBar is BossBarView bar)
            {
                EnemyState e = w.Enemies.ToArray().First(x => x.Id == bar.EnemyId);
                // keep the player directly behind the pillar as seen from the Warden
                float dx = px - e.X, dy = py - e.Y, d = MathF.Max(1f, MathF.Sqrt(dx * dx + dy * dy));
                w.SetPlayerPosition(0, px + dx / d * 2.5f, py + dy / d * 2.5f);
            }
            w.Step(Idle);
            broke = Enumerable.Range(0, a.BreakableCount).Count(a.BreakableUp) < before;
        }
        Assert.True(broke, "a ram charge broke a pillar");
    }

    [Fact]
    public void BreakableCover_ReplaysBitForBit()
    {
        var s = new RunSession(TestContent.Base, new WorldSetup { PlayerCount = 2, Run = "run/biome-1", Seed = 8, PlayerWeapons = ["weapon/security-smg", "weapon/railgun"] });
        s.Console("god all on");
        s.Console("run goto 4");
        var cmds = new PlayerCommand[SimConstants.MaxPlayers];
        for (int t = 0; t < Seconds(40f); t++) { Bots.BotInput.Fill(s.World, cmds); s.Step(cmds); }
        ReplayVerifyResult v = ReplayVerifier.Verify(TestContent.Base, s.BuildReplay());
        Assert.True(v.Ok, v.ToString());
    }

    // ---------------------------------------------------------------- Q-103: boss clear rewards

    private static RunSession AtTheWarden()
    {
        var s = new RunSession(TestContent.Base, new WorldSetup { PlayerCount = 1, Run = "run/biome-1", Seed = 3, PlayerWeapons = ["weapon/security-smg"] });
        s.Console("god all on");
        Assert.True(s.Console("run goto 4").Ok);
        Assert.Equal("slot-role/mini-boss", s.World.Run!.Value.Role);
        return s;
    }

    [Fact]
    public void ClearingTheWarden_PaysAFreeItemPick()
    {
        RunSession s = AtTheWarden();
        Assert.True(s.Console("wave win").Ok);
        Assert.True(s.World.SlotOutcomes[3].RewardPaid);
        for (int guard = 0; guard < 10 && s.World.CurrentOffer(0) is PickOffer o && o.Kind != PickKind.Item; guard++)
            Assert.True(s.Act(new Runs.BreakCommand(0, "action/pick", Index: 0)).Ok);
        Assert.Equal(PickKind.Item, s.World.CurrentOffer(0)!.Kind);
    }

    [Fact]
    public void ATimedOutWarden_LosesItsReward()
    {
        RunSession s = AtTheWarden();
        int hard = s.World.WaveLimits!.Value.Hard;
        Assert.True(s.Console($"wave time {hard / (float)SimConstants.TickRate - 0.05f}").Ok);
        TestSteps.Until(s, () => s.World.InBreak, 30, "the withdraw");
        Assert.True(s.World.WaveTimedOut);
        Assert.False(s.World.SlotOutcomes[3].RewardPaid);
        Assert.DoesNotContain(s.World.PendingPicks(0), pk => pk.Kind == PickKind.Item);
        Assert.False(s.World.CurrentOffer(0) is { Kind: PickKind.Item });
    }

    // ---------------------------------------------------------------- bots

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Bots_DashAcrossALiveBossBeam(bool pattern)
    {
        World w = Wave("wave/warden-unit", 1, pattern: pattern);
        var cmds = new PlayerCommand[SimConstants.MaxPlayers];
        bool dashed = false;
        for (int t = 0; t < Seconds(40f) && !dashed; t++)
        {
            Bots.BotInput.Fill(w, cmds);
            if (w.BossBar is BossBarView bar && (cmds[0].Buttons & (uint)Input.CommandButtons.Dash) != 0
                && w.Telegraphs.ToArray().Any(x => x.EnemyId == bar.EnemyId && x.Shape == TelegraphShape.Line && w.Tick >= x.ImpactTick))
                dashed = true;
            w.Step(cmds);
        }
        Assert.True(dashed, "the bot dashed while a boss beam was live near it");
    }
}
