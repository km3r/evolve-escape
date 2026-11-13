using Evolve.Core.Replay;
using Evolve.Core.Runs;
using Evolve.Core.Simulation;

namespace Evolve.Core.Tests;

/// <summary>M3 UI pass: the sim views the HUD, vote board and results screen read (ui-ux §16); the UI does no math.</summary>
public class HudViewTests
{
    private static readonly PlayerCommand[] Idle = new PlayerCommand[SimConstants.MaxPlayers];
    private static int Seconds(float s) => (int)(s * SimConstants.TickRate);

    private static RunSession Biome1(int players = 1)
    {
        var s = new RunSession(TestContent.Base, new WorldSetup { PlayerCount = players, Run = "run/biome-1", Seed = 3,
                                                              PlayerWeapons = Enumerable.Repeat("weapon/security-smg", players).ToArray() });
        s.Console("god all on");
        return s;
    }

    private static void WinAndReady(RunSession s)
    {
        Assert.True(s.Console("wave win").Ok);
        if (!s.World.InBreak) return;
        for (int p = 0; p < SimConstants.MaxPlayers; p++)
            if (s.World.IsActive(p)) s.Act(new BreakCommand(p, "action/ready"));
        s.Step(Idle);
    }

    [Fact]
    public void TheLimitTrack_ComesFromData_AndCountsToTheNextBonusStep()
    {
        RunSession s = Biome1();
        WinAndReady(s); // W2: the Purge (target 50, soft 70, hard 100)
        Assert.True(s.Console("drop weapon 1").Ok); // unarmed: the quota can't end the wave before the 51 s read
        Assert.Equal("wave-type/purge", s.World.Wave!.Value.Type);
        WaveLimitView l = s.World.WaveLimits!.Value;
        Assert.Equal(Seconds(50), l.Target);
        Assert.Equal(Seconds(70), l.Soft);
        Assert.Equal(Seconds(100), l.Hard);
        Assert.Equal(Seconds(5), l.FadeStep);
        Assert.True(l.BonusNow > 0);
        Assert.Equal(l.Target - l.Elapsed, l.TicksToStep); // before the target: time left to it
        TestSteps.Until(s, () => s.World.Wave!.Value.ElapsedTicks >= Seconds(51), Seconds(60), "51 s into the Purge");
        l = s.World.WaveLimits!.Value;
        Assert.Equal(l.Target + l.FadeStep - l.Elapsed, l.TicksToStep); // the first fade step
        Assert.True(l.BonusNext < l.BonusNow);
    }

    [Fact]
    public void ASurviveWave_HasNoTargetOrSoftLimit()
    {
        WaveLimitView l = Biome1().World.WaveLimits!.Value; // W1 Survive
        Assert.Equal(-1, l.Target);
        Assert.Equal(-1, l.Soft);
        Assert.Equal(0, l.BonusNow);
    }

    [Fact]
    public void SlotOutcomes_RecordClearsAndTheLoss_AndTheRunTimeFreezes()
    {
        RunSession s = Biome1();
        WinAndReady(s);
        Assert.Equal(SlotResult.Cleared, s.World.SlotOutcomes[0].Result);
        Assert.Equal(SlotResult.NotReached, s.World.SlotOutcomes[2].Result);
        Assert.Equal(RunOutcome.Running, s.World.RunOutcome);
        Assert.True(s.Console("wave lose").Ok);
        Assert.Equal(SlotResult.Lost, s.World.SlotOutcomes[1].Result);
        Assert.Equal(RunOutcome.Lost, s.World.RunOutcome);
        int end = s.World.RunTicks;
        s.Step(Idle);
        Assert.Equal(end, s.World.RunTicks);
    }

    [Fact]
    public void AChoiceSlot_RecordsItsBranch_AndTheRewardPaid()
    {
        RunSession s = Biome1();
        WinAndReady(s);
        Assert.True(s.Console("wave win").Ok);
        Assert.True(s.Act(new BreakCommand(0, "action/vote", Index: 1)).Ok);
        s.Act(new BreakCommand(0, "action/ready"));
        s.Step(Idle);
        Assert.True(s.Console("wave win").Ok);
        SlotOutcome o = s.World.SlotOutcomes[2];
        Assert.Equal(1, o.Branch);
        Assert.True(o.RewardPaid || s.World.Content.BranchReward(s.World.BranchAt(2, 1).Reward!) is { } r && r.Def.Logic == "reward/none");
    }

    [Fact]
    public void ClearingTheFinalBoss_IsCleared()
    {
        RunSession s = Biome1();
        for (int i = 0; i < s.World.Run!.Value.WaveCount; i++) WinAndReady(s);
        Assert.Equal(RunPhase.Won, s.World.Run!.Value.Phase);
        Assert.Equal(RunOutcome.Cleared, s.World.RunOutcome);
    }

    [Fact]
    public void TheFinalBossWithdrawing_IsSurvived_NotALoss()
    {
        RunSession s = Biome1();
        int last = s.World.Run!.Value.WaveCount - 1;
        for (int i = 0; i < last; i++) WinAndReady(s);
        Assert.Equal(last, s.World.Run!.Value.WaveIndex);
        int hard = s.World.WaveLimits!.Value.Hard;
        for (int t = 0; t <= hard + 1 && s.World.Run!.Value.Phase == RunPhase.Wave; t++) s.Step(Idle);
        Assert.Equal(RunPhase.Won, s.World.Run!.Value.Phase);
        Assert.Equal(SlotResult.Failed, s.World.SlotOutcomes[last].Result);
        Assert.Equal(RunOutcome.Survived, s.World.RunOutcome);
    }

    [Fact]
    public void LastCall_NoVote_IsADecision_SoTheBreakEndsAtOnce()
    {
        RunSession s = Biome1(2);
        WinAndReady(s);
        Assert.True(s.Console("wave win").Ok);
        Assert.Equal(2, s.World.VoteSlot);
        s.Act(new BreakCommand(0, "action/vote", Index: 1));
        s.Act(new BreakCommand(0, "action/ready"));
        s.Act(new BreakCommand(1, "action/ready"));
        s.Step(Idle);
        Assert.True(s.World.VoteGraceTicksLeft > 0); // the last call waits on P2
        Assert.True(s.Act(new BreakCommand(1, "action/vote", Index: World.NoVote)).Ok);
        s.Step(Idle);
        Assert.False(s.World.InBreak);
        Assert.Equal(1, s.World.ChosenBranch(2)); // no vote counts for nothing
    }

    [Fact]
    public void TheLockdownAi_ShowsItsSyncAndShell()
    {
        var w = new World(TestContent.Base, new WorldSetup { PlayerCount = 2, Wave = "wave/lockdown-ai", Seed = 13,
                                                         PlayerWeapons = ["weapon/railgun", "weapon/railgun"] });
        w.SetGodMode(0, true);
        w.SetGodMode(1, true);
        for (int t = 0; t < Seconds(8.3f); t++) w.Step(Idle);
        Encounters.SyncView sync = w.Wave!.Value.Sync!;
        Assert.Equal(1, sync.Sectors); // phase 1: one terminal at a time
        Assert.Equal(1, sync.Needed);
        Assert.Equal(1, sync.Terminals.Count(x => x == 1));
        Assert.False(sync.CoreOpen);
        BossBarView bar = w.BossBar!.Value;
        Assert.True(bar.Shelled);
        Assert.Equal(4, bar.PhaseCount); // + Meltdown at 10% (2026-11-13)
    }
}
