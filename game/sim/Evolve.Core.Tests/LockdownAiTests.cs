using Evolve.Core.Encounters;
using Evolve.Core.Simulation;

namespace Evolve.Core.Tests;

/// <summary>M3 Issues 14–15: the Lockdown AI (lockdown-ai.md): core shell, terminals, doors, sync.</summary>
public class LockdownAiTests
{
    private static readonly PlayerCommand[] Idle = new PlayerCommand[SimConstants.MaxPlayers];
    private static int Seconds(float s) => (int)(s * SimConstants.TickRate);

    private static World Fight(int players = 1)
    {
        var w = new World(TestContent.Base, new WorldSetup { PlayerCount = players, Wave = "wave/lockdown-ai", Seed = 13,
                                                         PlayerWeapons = Enumerable.Repeat("weapon/railgun", players).ToArray() });
        for (int p = 0; p < players; p++) w.SetGodMode(p, true);
        w.Step(Idle);
        return w;
    }

    private static EnemyState Core(World w) => w.Enemies.ToArray().First(e => e.Id == w.BossBar!.Value.EnemyId);
    private static int[] Lit(World w) => w.Enemies.ToArray().Where(e => !e.Dead && TestContent.Base.EnemyList[e.Def].Id == "enemy/terminal").Select(e => e.Id).ToArray();
    private static void Steps(World w, int n) { for (int t = 0; t < n; t++) w.Step(Idle); }

    [Fact]
    public void TheCore_IsShelled_UntilATerminalIsArmed_ThenOpensForItsWindow()
    {
        World w = Fight();
        Assert.True(Core(w).Shelled);
        float hp = Core(w).Hp;
        w.DamageEnemyForTest(Core(w).Id, 500f);
        Assert.Equal(hp, Core(w).Hp); // the shell takes nothing
        Steps(w, Seconds(8.2f)); // the intro
        int[] lit = Lit(w);
        Assert.Single(lit); // phase 1: one terminal at a time
        w.KillEnemy(lit[0], 0); // armed
        w.Step(Idle);
        Assert.False(Core(w).Shelled);
        Steps(w, Seconds(5.1f));
        Assert.True(Core(w).Shelled); // the window closed
        Steps(w, Seconds(3.1f));
        Assert.Single(Lit(w)); // the next one, clockwise
    }

    [Fact]
    public void Phase2_RaisesADoorLine_ThatBlocksBodies_ButNotShots()
    {
        World w = Fight();
        Steps(w, Seconds(8.2f));
        w.KillEnemy(Lit(w)[0], 0);
        w.Step(Idle);
        w.DamageEnemyForTest(Core(w).Id, 1e6f); // to the 70% threshold
        Assert.Equal(1, Core(w).BossPhase);
        w.Step(Idle); // the director sees the new phase
        Assert.NotEmpty(w.DoorWarnings);
        Assert.Empty(w.Doors);
        w.SetPlayerPosition(0, 10f, 0.1f); // standing on the line as it rises
        Steps(w, 91);
        Assert.Equal(2, w.Doors.Count);
        Assert.True(MathF.Abs(w.Position(0).Y) > 0.4f, "pushed out of the rising door");
        Assert.True(w.Arena.Blocked(10f, 0f, 0.2f));
        Assert.True(w.Arena.ShotClear(10f, 5f, 10f, -5f), "shots pass through doors");
    }

    [Fact]
    public void Solo_Phase2_OneTerminalOpensTheCore()
    {
        World w = Fight();
        Steps(w, Seconds(8.2f));
        w.KillEnemy(Lit(w)[0], 0);
        w.Step(Idle);
        w.DamageEnemyForTest(Core(w).Id, 1e6f);
        Steps(w, 92 + Seconds(3.2f)); // doors up, then relight
        Assert.Equal(4, Lit(w).Length); // phases 2–3 light every terminal
        Assert.Equal(1, LockdownAiObjective.Needed(1, 1, 0));
        w.KillEnemy(Lit(w)[0], 0);
        w.Step(Idle);
        w.Step(Idle);
        Assert.False(Core(w).Shelled);
    }

    [Fact]
    public void TwoPlayers_NeedTwoSectors_AFailedSyncResets_AndThreeFailsDropTheNeed()
    {
        World w = Fight(players: 2);
        Steps(w, Seconds(8.2f));
        w.KillEnemy(Lit(w)[0], 0);
        w.Step(Idle);
        w.DamageEnemyForTest(Core(w).Id, 1e6f);
        Steps(w, 92 + Seconds(3.2f));
        Assert.Equal(2, LockdownAiObjective.Needed(2, 1, 0));
        for (int fail = 0; fail < 3; fail++)
        {
            Assert.Equal(4, Lit(w).Length);
            w.KillEnemy(Lit(w)[0], 0); // one sector only
            Steps(w, Seconds(3f + fail + 0.3f)); // the sync window, 1 s wider each fail
            Assert.True(Core(w).Shelled, $"fail {fail + 1}: still shelled");
            Steps(w, Seconds(2.2f)); // relight
        }
        Assert.Equal(1, LockdownAiObjective.Needed(2, 1, 1)); // anti-stall: one terminal fewer
        w.KillEnemy(Lit(w)[0], 0);
        w.Step(Idle);
        w.Step(Idle);
        Assert.False(Core(w).Shelled);
    }

    [Fact]
    public void TheFight_EndsWhenTheCoreDies()
    {
        World w = Fight();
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
        w.Step(Idle);
        Assert.Equal(ObjectiveStatus.Success, w.Wave!.Value.Status);
    }
}

public class LockdownAiBotTests
{
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void Bots_FinishTheFight_BeforeTheHardLimit(int players)
    {
        var w = new World(TestContent.Base, new WorldSetup { PlayerCount = players, Wave = "wave/lockdown-ai", Seed = 13,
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
