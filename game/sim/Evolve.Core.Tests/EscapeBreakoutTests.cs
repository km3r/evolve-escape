using Evolve.Core.Content;
using System;
using System.Linq;
using Evolve.Core.Simulation;
using Xunit;

namespace Evolve.Core.Tests;

/// <summary>Escape bulkhead breakout (wave-types-pass.md §2.1, Q-125 B): wave/freight-escape.</summary>
public class EscapeBreakoutTests
{
    private static readonly PlayerCommand[] Idle = new PlayerCommand[SimConstants.MaxPlayers];

    private static World Breakout(int players)
    {
        var w = new World(TestContent.Base, new WorldSetup { PlayerCount = players, Wave = "wave/freight-escape", Seed = 10,
                                                         PlayerWeapons = Enumerable.Repeat("weapon/security-smg", players).ToArray() });
        for (int p = 0; p < players; p++) w.SetGodMode(p, true);
        return w;
    }

    private static int[] LivePanels(World w) =>
        w.MarkedTargets.Where(id => w.Enemies.ToArray().Any(e => e.Id == id && !e.Dead)).ToArray();

    private static void Ticks(World w, int n, Action? each = null)
    {
        for (int t = 0; t < n && w.Wave!.Value.Status == Encounters.ObjectiveStatus.Running; t++)
        {
            each?.Invoke();
            w.Step(Idle);
        }
    }

    [Fact]
    public void AtTheStart_DoorsAreShut_OnePanelIsLit_AndTheLiftShowsNoRing()
    {
        World w = Breakout(1);
        Ticks(w, 2);
        Assert.Equal(3, w.Walls.Count);
        Assert.Single(LivePanels(w));
        Assert.Empty(w.ObjectiveZones); // no pad ring while the lift is closed
        Assert.Contains("0 / 3 bulkheads open", w.Wave!.Value.Text);
    }

    [Fact]
    public void BreakingEachPanel_OpensItsDoor_ThenTheLift_AndTheWaveEndsEarly()
    {
        World w = Breakout(1);
        Ticks(w, 2);
        for (int door = 0; door < 3; door++)
        {
            Assert.Equal(3 - door, w.Walls.Count);
            foreach (int id in LivePanels(w)) w.KillEnemy(id);
            Ticks(w, 2);
        }
        Assert.Empty(w.Walls);
        Assert.Contains(w.ObjectiveZones, z => z.Goal && z.Fill >= 1f); // the lift is open
        Ticks(w, 2, () => w.SetPlayerPosition(0, 17.5f, 0f));
        Assert.Equal(Encounters.ObjectiveStatus.Success, w.Wave!.Value.Status);
        Assert.True(w.Wave!.Value.ElapsedTicks < 12 * SimConstants.TickRate); // before the first gas step: speed pays
    }

    [Fact]
    public void AClosedDoor_IsForcedOpenWhenTheGasReachesIt_AndItsPanelGoesDark()
    {
        World w = Breakout(1);
        Ticks(w, 12 * SimConstants.TickRate - 5, () => w.SetPlayerPosition(0, -14f, 0f));
        Assert.Equal(3, w.Walls.Count);
        int panel = Assert.Single(LivePanels(w));
        Ticks(w, 10, () => w.SetPlayerPosition(0, -14f, 0f)); // step 1 seals x < ~-11.6: B1 is within the margin
        Assert.Equal(2, w.Walls.Count);
        Assert.DoesNotContain(panel, LivePanels(w));
        Assert.Single(LivePanels(w)); // B2's panel is lit
    }

    [Fact]
    public void AtThreePlayers_EachBulkheadHasTwoPanels_AndBothAreNeeded()
    {
        World w = Breakout(3);
        Ticks(w, 2);
        int[] panels = LivePanels(w);
        Assert.Equal(2, panels.Length);
        w.KillEnemy(panels[0]);
        Ticks(w, 2);
        Assert.Equal(3, w.Walls.Count);
        w.KillEnemy(panels[1]);
        Ticks(w, 2);
        Assert.Equal(2, w.Walls.Count);
    }

    [Fact]
    public void Bots_BreakOut()
    {
        World w = Breakout(2);
        var commands = new PlayerCommand[SimConstants.MaxPlayers];
        for (int t = 0; t < 60 * SimConstants.TickRate && w.Wave!.Value.Status == Encounters.ObjectiveStatus.Running; t++)
        {
            Bots.BotInput.Fill(w, commands);
            w.Step(commands);
        }
        Assert.Equal(Encounters.ObjectiveStatus.Success, w.Wave!.Value.Status);
    }
}
