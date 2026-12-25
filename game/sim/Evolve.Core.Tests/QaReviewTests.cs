using Evolve.Core.Encounters;
using Evolve.Core.Replay;
using Evolve.Core.Simulation;

namespace Evolve.Core.Tests;

/// <summary>Tests the M3 QA coverage review ranked highest (docs/reviews/2026-11-07-m3-code-review-digest.md, QA).</summary>
public class QaReviewTests
{
    private static readonly PlayerCommand[] Idle = new PlayerCommand[SimConstants.MaxPlayers];
    private static int Seconds(float s) => (int)(s * SimConstants.TickRate);

    private static World Wave(string wave, int players, string weapon = "weapon/security-smg", bool god = true)
    {
        var w = new World(TestContent.Base, new WorldSetup { PlayerCount = players, Wave = wave, Seed = 11,
                                                         PlayerWeapons = Enumerable.Repeat(weapon, players).ToArray() });
        for (int p = 0; p < players && god; p++) w.SetGodMode(p, true);
        return w;
    }

    /// <summary>G01 / TP-M3-87: the last target dies on the tick the team wipes → the objective wins.</summary>
    [Fact]
    public void SameTick_TheObjectiveBeatsTheWipe()
    {
        World w = Wave("wave/cellblock-hunt", 2, god: false);
        w.SetGodMode(0, true);
        w.SetGodMode(1, true);
        TestSteps.Until(w, () => w.MarkedTargets.Count > 0, Seconds(6f), "the first Hunt target");
        int first = w.MarkedTargets[0];
        Assert.True(w.KillEnemy(first, 0));
        TestSteps.Until(w, () => w.MarkedTargets.Any(id => id != first && w.FindEnemy(id) != null), Seconds(6f), "the second target");
        w.SetGodMode(0, false);
        w.SetGodMode(1, false);
        Assert.True(w.KillEnemy(w.MarkedTargets.First(id => id != first && w.FindEnemy(id) != null), 0));
        w.DamagePlayer(0, 1e6f);
        w.DamagePlayer(1, 1e6f);
        w.Step(Idle);
        Assert.Equal(ObjectiveStatus.Success, w.Wave!.Value.Status);
    }

    /// <summary>G02 / TP-M3-88: a solo player going down mid-objective leaves it sane (no NaN, no free win, need ≥ 1).</summary>
    [Fact]
    public void SoloDown_InHold_TheZonesKeepTheirCharge_AndTheWaveRuns()
    {
        var s = new RunSession(TestContent.Base, new WorldSetup { PlayerCount = 1, Run = "run/biome-1", Seed = 5, PlayerWeapons = ["weapon/security-smg"] });
        Assert.True(s.Console("run goto 5").Ok); // W4 Hold
        ObjectiveZone a = s.World.ObjectiveZones.Count > 0 ? s.World.ObjectiveZones[0] : default;
        s.Step(Idle);
        a = s.World.ObjectiveZones[0];
        s.World.SetPlayerPosition(0, a.X, a.Y);
        for (int t = 0; t < Seconds(3f); t++) s.Step(Idle);
        float charged = s.World.ObjectiveZones[0].Fill;
        Assert.True(charged > 0f);
        s.World.DamagePlayer(0, 1e6f);
        for (int t = 0; t < Seconds(1f); t++) s.Step(Idle);
        Assert.True(s.World.IsOut(0));
        Assert.Equal(ObjectiveStatus.Running, s.World.Wave!.Value.Status);
        foreach (ObjectiveZone z in s.World.ObjectiveZones) Assert.False(float.IsNaN(z.Fill));
        Assert.Equal(charged, s.World.ObjectiveZones[0].Fill, 3); // an empty zone holds its charge
    }

    [Fact]
    public void SoloDown_AgainstTheLockdownAi_TheCoreStaysShut_AndOneTerminalIsNeeded()
    {
        var s = new RunSession(TestContent.Base, new WorldSetup { PlayerCount = 1, Run = "run/biome-1", Seed = 5, PlayerWeapons = ["weapon/railgun"] });
        Assert.True(s.Console("run goto 7").Ok);
        for (int t = 0; t < Seconds(8.5f); t++) s.Step(Idle);
        s.World.DamagePlayer(0, 1e6f);
        s.Step(Idle);
        Assert.True(s.World.IsOut(0));
        SyncView sync = s.World.Wave!.Value.Sync!;
        Assert.Equal(1, sync.Needed); // max(1, …): A = 0 never opens the core for free
        Assert.False(sync.CoreOpen);
        Assert.True(s.World.BossBar!.Value.Sealed);
        Assert.Equal(ObjectiveStatus.Running, s.World.Wave!.Value.Status);
    }

    /// <summary>Issue 7 acceptance: a shut vent spawns nothing more.</summary>
    [Fact]
    public void Lockdown_AShutVent_SpawnsNothingMore()
    {
        World w = Wave("wave/cellblock-lockdown", 1);
        w.Step(Idle);
        int vent = w.MarkedTargets[0];
        EnemyState v = w.Enemies.ToArray().First(e => e.Id == vent);
        (float vx, float vy) = (v.X, v.Y);
        Assert.True(w.KillEnemy(vent, 0));
        w.Step(Idle);
        int seen = 0;
        for (int t = 0; t < Seconds(30f); t++) // long enough for an expensive first purchase (an elite Brute waits for 24 threat)
        {
            w.Step(Idle);
            foreach (SpawnMarker m in w.SpawnMarkers)
            {
                if (t < SimConstants.TickRate) continue; // markers queued before the shut may still show for a moment
                float d = MathF.Sqrt((m.X - vx) * (m.X - vx) + (m.Y - vy) * (m.Y - vy));
                Assert.True(d > 2.5f, $"a spawn {d:0.0} u from the shut vent");
                seen++;
            }
        }
        Assert.True(seen > 0, "the other vents kept spawning (the test saw new markers)");
    }

    /// <summary>§11.2: real hand-aimed hits on a vent deal damage only: no statuses ride along (on-hit effects stay off).</summary>
    [Fact]
    public void Vents_RealHits_CarryNoStatuses()
    {
        World w = Wave("wave/cellblock-lockdown", 1, weapon: "weapon/flare-pistol");
        w.Step(Idle);
        int vent = w.MarkedTargets[0];
        EnemyState v0 = w.Enemies.ToArray().First(e => e.Id == vent);
        w.SetPlayerPosition(0, v0.X > 0 ? v0.X - 4f : v0.X + 4f, v0.Y);
        float hp = v0.Hp;
        var aim = new PlayerCommand[SimConstants.MaxPlayers];
        for (int t = 0; t < Seconds(3f); t++)
        {
            (float px, float py) = w.Position(0);
            EnemyState v = w.Enemies.ToArray().FirstOrDefault(e => e.Id == vent);
            if (v.Id != vent) break; // shut
            float dx = v.X - px, dy = v.Y - py, d = MathF.Max(1e-3f, MathF.Sqrt(dx * dx + dy * dy));
            aim[0] = new PlayerCommand(0f, 0f, dx / d, dy / d, (uint)Input.CommandButtons.Fire);
            w.Step(aim);
            EnemyState now = w.Enemies.ToArray().FirstOrDefault(e => e.Id == vent);
            if (now.Id != vent) break;
            for (int st = 0; st < TestContent.Base.Statuses.Count; st++)
                Assert.Equal(0, now.StatusStacks(st));
        }
        EnemyState after = w.Enemies.ToArray().FirstOrDefault(e => e.Id == vent);
        Assert.True(after.Id != vent || after.Hp < hp, "the aimed shots hit the vent");
    }
}
