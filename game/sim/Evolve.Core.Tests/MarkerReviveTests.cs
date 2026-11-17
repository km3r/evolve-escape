using Evolve.Core.Replay;
using Evolve.Core.Simulation;

namespace Evolve.Core.Tests;

/// <summary>
/// M5 Issue 2: 2P+ marker revives (coop.md "Revives at 2P+", Q-151; QA plan m5-coop.md TP-m5-01…, G05/G09/G15/G19).
/// P1 goes down at its spawn; teammates are god-moded (so the wave can't hurt them) and placed by hand.
/// </summary>
public class MarkerReviveTests
{
    private static readonly PlayerCommand[] Idle = new PlayerCommand[SimConstants.MaxPlayers];
    private static int ChannelTicks => (int)MathF.Round(TestContent.Base.Combat.Revive.ChannelSeconds * SimConstants.TickRate);

    /// <summary>A run at <paramref name="players"/>: P1 down at its spawn, everyone else god-moded and parked 6 u away.</summary>
    private static (RunSession S, World W, float X, float Y) Downed(int players)
    {
        var s = new RunSession(TestContent.Base, new WorldSetup
        {
            PlayerCount = players, Run = "run/biome-1", Seed = 2,
            PlayerWeapons = Enumerable.Repeat("weapon/security-smg", players).ToArray(),
        }).SkipPrep();
        World w = s.World;
        (float x, float y) = w.Position(0);
        for (int p = 1; p < players; p++)
        {
            w.SetGodMode(p, true);
            w.SetPlayerPosition(p, x + (p % 2 == 0 ? -6f : 6f), y + (p >= 2 ? 3f : 0f));
        }
        w.DamagePlayer(0, 100000f);
        Assert.True(w.IsOut(0));
        Assert.True(w.HasReviveMarker(0));
        return (s, w, x, y);
    }

    private static void Steps(RunSession s, int n)
    {
        for (int i = 0; i < n; i++) s.Step(Idle);
    }

    [Theory]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    public void OneReviver_StandingForTheChannel_BringsThePlayerBack_AndSpendsOneCharge(int players)
    {
        (RunSession s, World w, float x, float y) = Downed(players);
        int charges = w.ReviveCharges;
        w.SetPlayerPosition(1, x + 0.5f, y);
        Steps(s, ChannelTicks - 1);
        Assert.True(w.IsOut(0));
        Assert.Equal(charges, w.ReviveCharges); // nothing reserved at start
        Assert.Equal(0, w.RevivingMarker(1));
        Steps(s, 1);
        Assert.False(w.IsOut(0));
        Assert.Equal(charges - 1, w.ReviveCharges);
        Assert.Equal(w.MaxHp(0) * TestContent.Base.Combat.Revive.HpFraction, w.Hp(0), 1);
        Assert.True(w.IsInvulnerable(0)); // full invulnerability (G15)
        Assert.Equal(0f, w.DamagePlayer(0, 50f));
        Assert.Equal(0, w.DashCooldown(0));
        Assert.Contains(w.Events.ToArray(), e => e.Type == SimEventType.PlayerOut && e.Owner == 0 && e.Amount > 0f && e.EntityId == -3);
    }

    [Fact]
    public void TwoRevivers_ChannelFaster_ButSpendOneCharge()
    {
        (RunSession s, World w, float x, float y) = Downed(3);
        int charges = w.ReviveCharges;
        w.SetPlayerPosition(1, x + 0.5f, y);
        w.SetPlayerPosition(2, x - 0.5f, y);
        int fast = (int)MathF.Ceiling(ChannelTicks / TestContent.Base.Combat.Revive.GroupSpeed);
        Steps(s, fast - 1);
        Assert.True(w.IsOut(0));
        Assert.Equal(0b110, w.Revivers(0));
        Steps(s, 1);
        Assert.False(w.IsOut(0));
        Assert.Equal(charges - 1, w.ReviveCharges);
    }

    [Fact]
    public void LandedHitOnAReviver_PausesTheChannel_HalfASecond()
    {
        (RunSession s, World w, float x, float y) = Downed(2);
        w.SetGodMode(1, false);
        w.SetPlayerPosition(1, x + 0.5f, y);
        Steps(s, 30);
        float before = w.ReviveProgress(0);
        Assert.True(w.DamagePlayer(1, 1f) > 0f);
        w.SetGodMode(1, true); // the wave's own hits mustn't add pauses
        int pause = (int)MathF.Round(TestContent.Base.Combat.Revive.HitPauseSeconds * SimConstants.TickRate);
        Steps(s, pause);
        Assert.True(w.RevivePaused(0) || w.ReviveProgress(0) - before < 2f / ChannelTicks);
        Assert.Equal(before, w.ReviveProgress(0), 4); // frozen, nothing lost
        Steps(s, ChannelTicks - 30);
        Assert.False(w.IsOut(0)); // finished pause ticks later than without the hit
    }

    [Fact]
    public void EmptyRing_HoldsProgressForTheGrace_ThenResets()
    {
        (RunSession s, World w, float x, float y) = Downed(2);
        int grace = (int)MathF.Round(TestContent.Base.Combat.Revive.LeaveGraceSeconds * SimConstants.TickRate);
        w.SetPlayerPosition(1, x + 0.5f, y);
        Steps(s, 60);
        float progress = w.ReviveProgress(0);
        w.SetPlayerPosition(1, x + 5f, y);
        Steps(s, grace - 1);
        Assert.Equal(progress, w.ReviveProgress(0), 4); // a dash out keeps it
        Steps(s, 2);
        Assert.Equal(0f, w.ReviveProgress(0));
    }

    [Fact]
    public void RingEdge_IsInclusive()
    {
        (RunSession s, World w, float x, float y) = Downed(2);
        float r = TestContent.Base.Combat.Revive.Radius;
        w.SetPlayerPosition(1, x + r, y);
        s.Step(Idle);
        Assert.Equal(0, w.RevivingMarker(1));
        w.SetPlayerPosition(1, x + r + 0.02f, y);
        s.Step(Idle);
        Assert.Equal(-1, w.RevivingMarker(1));
    }

    [Fact]
    public void OverlappingRings_AReviverChannelsTheNearestMarker_TiesToTheLowerSlot()
    {
        (RunSession s, World w, float x, float y) = Downed(3);
        w.SetGodMode(1, false);
        w.SetPlayerPosition(1, x + 1f, y);
        w.DamagePlayer(1, 100000f); // P2 down 1 u from P1's marker
        w.SetPlayerPosition(2, x + 0.5f, y); // equidistant from both markers
        s.Step(Idle);
        Assert.Equal(0, w.RevivingMarker(2));
        Assert.Equal(0f, w.ReviveProgress(1));
    }

    [Fact]
    public void NoChargesLeft_TheMarkerIsLocked_AndThePlayerReturnsAtWaveEnd()
    {
        (RunSession s, World w, float x, float y) = Downed(2);
        s.Console("charges 0");
        w.SetPlayerPosition(1, x + 0.5f, y);
        Steps(s, ChannelTicks * 2);
        Assert.True(w.IsOut(0));
        Assert.True(w.ReviveLocked(0));
        Assert.Equal(0f, w.ReviveProgress(0));
        s.Console("wave win");
        Assert.False(w.IsOut(0));
    }

    [Fact]
    public void WaveEndsMidChannel_NoChargeIsSpent()
    {
        (RunSession s, World w, float x, float y) = Downed(2);
        int charges = w.ReviveCharges;
        w.SetPlayerPosition(1, x + 0.5f, y);
        Steps(s, ChannelTicks / 2);
        s.Console("wave win");
        Assert.True(w.InBreak);
        Assert.False(w.IsOut(0));
        Assert.Equal(charges, w.ReviveCharges);
        Assert.False(w.HasReviveMarker(0));
    }

    [Theory]
    [InlineData(2)]
    [InlineData(4)]
    public void EveryoneOut_EndsTheRun_EvenWithChargesLeft(int players)
    {
        (RunSession s, World w, _, _) = Downed(players);
        for (int p = 1; p < players; p++)
        {
            w.SetGodMode(p, false);
            w.DamagePlayer(p, 100000f);
        }
        s.Step(Idle);
        Assert.Equal(RunPhase.Lost, w.Run!.Value.Phase);
        Assert.True(w.ReviveCharges > 0);
    }

    [Fact]
    public void LockedMarker_LeavesTheCameraFrame()
    {
        (RunSession s, World w, float x, float y) = Downed(2);
        w.SetPlayerPosition(1, x + 10f, y);
        s.Step(Idle);
        float framed = w.CameraTarget.CenterX;
        s.Console("charges 0");
        s.Step(Idle);
        Assert.True(w.CameraTarget.CenterX > framed + 1f); // only P2 is framed now (Q-157)
    }

    [Fact]
    public void ConsoleOutAndRevive()
    {
        (RunSession s, World w, float x, float y) = Downed(2);
        w.SetPlayerPosition(1, x + 0.5f, y);
        Steps(s, ChannelTicks + 5);
        Assert.False(w.IsOut(0));
        Assert.True(s.Console("out 2").Ok);
        Assert.True(w.IsOut(1) && w.HasReviveMarker(1));
        Assert.True(s.Console("revive 2").Ok);
        Assert.False(w.IsOut(1));
        Assert.True(s.Console("charges 3").Ok);
        Assert.Equal(3, w.ReviveCharges);
    }

    [Theory]
    [InlineData(2)]
    [InlineData(4)]
    public void Bots_ReviveADownedTeammate_AndTheRunReplays(int players)
    {
        var s = new RunSession(TestContent.Base, new WorldSetup
        {
            PlayerCount = players, Run = "run/biome-1", Seed = 5,
            PlayerWeapons = Enumerable.Repeat("weapon/security-smg", players).ToArray(),
        }).SkipPrep();
        World w = s.World;
        s.Console("god all on");
        var commands = new PlayerCommand[SimConstants.MaxPlayers];
        bool revived = false;
        for (int t = 0; t < 900 && !revived; t++)
        {
            if (t == 60) Assert.True(s.Console("out 1").Ok);
            Evolve.Core.Bots.BotInput.Fill(w, commands);
            s.Step(commands);
            revived = w.Events.ToArray().Any(e => e.Type == SimEventType.PlayerOut && e.Owner == 0 && e.EntityId == -3);
        }
        Assert.True(revived, "a bot walks to the marker and channels it");
        ReplayVerifyResult v = ReplayVerifier.Verify(TestContent.Base, s.BuildReplay());
        Assert.True(v.Ok, v.ToString());
    }
}
