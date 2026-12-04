using Evolve.Core.Content;
using Evolve.Core.Input;
using Evolve.Core.Simulation;

namespace Evolve.Core.Tests;

/// <summary>M1 Issue 22: the Survive wave's threat budget, alive cap, elites and spawn rules (difficulty.md, G23).</summary>
public class SurviveWaveTests
{
    private const string Wave = "wave/cellblock-survive";

    private static World Make(int players, ContentSet? content = null, string wave = Wave, ulong seed = 1)
    {
        var w = new World(content ?? TestContent.Base, new WorldSetup
        {
            PlayerCount = players, PlayerWeapons = Enumerable.Repeat("weapon/security-smg", players).ToArray(),
            Arena = "arena/cellblock-a", Wave = wave, Seed = seed,
        });
        for (int p = 0; p < players; p++) w.SetGodMode(p, true);
        return w;
    }

    private static readonly PlayerCommand[] Idle = new PlayerCommand[SimConstants.MaxPlayers];

    private static float MaxPurchase(ContentSet c, string wave)
    {
        WaveSpawnsDef s = c.Wave(wave).Def.Spawns;
        return s.Pool.Max(id => c.Enemy(id).ThreatCost) * s.Budget!.EliteThreatMultiplier;
    }

    [Fact]
    public void Spent_TracksTheCurve_WithinOnePurchase()
    {
        World w = Make(1);
        float max = MaxPurchase(TestContent.Base, Wave);
        for (int t = 0; t < 45 * SimConstants.TickRate && w.Wave!.Value.Status == Encounters.ObjectiveStatus.Running; t++)
        {
            w.Step(Idle);
            float target = w.WaveThreatTarget, spent = w.WaveThreatSpent;
            Assert.True(spent <= target + 1e-3f, $"tick {t}: spent {spent} over target {target}");
            if (w.WaveCappedTicks == 0) Assert.True(target - spent <= max + 1e-3f, $"tick {t}: spent {spent} lags target {target}");
        }
    }

    [Theory]
    [InlineData(1, 1.0f)]
    [InlineData(2, 1.4f)]
    [InlineData(3, 1.75f)]
    [InlineData(4, 2.1f)]
    public void Budget_ScalesByPlayerCount(int players, float mult)
    {
        World w = Make(players);
        for (int t = 0; t < 43 * SimConstants.TickRate; t++) w.Step(Idle);
        float total = TestContent.Base.Wave(Wave).Def.Spawns.Budget!.Threat * mult;
        Assert.InRange(w.WaveThreatSpent, total - MaxPurchase(TestContent.Base, Wave), total + 1e-3f);
        Assert.Equal(new[] { 120, 160, 200, 240 }[players - 1], w.WaveAliveCap);
    }

    [Fact]
    public void AliveCap_Holds_AndSpendingPausesWithoutCatchUp()
    {
        using var c = new TempContent().Pack("p", new()
        {
            ["weapons/w.json"] = TempContent.Weapon("w", damage: 0.01f),
            ["enemies/dummy.json"] = TempContent.Enemy("dummy", extra: ",\"threatCost\":1"),
            ["registries/wave-types.json"] = File.ReadAllText(Path.Combine(TestContent.ContentRoot, "base", "registries", "wave-types.json")),
            ["waves/capped.json"] = "{\"id\":\"wave/capped\",\"display\":\"Capped\",\"type\":\"wave-type/survive\",\"params\":{\"seconds\":20},"
                + "\"spawns\":{\"pool\":[\"enemy/dummy\"],\"startDelaySeconds\":0,\"minPlayerDistance\":2,"
                + "\"budget\":{\"threat\":200,\"seconds\":10,\"curve\":[0,1],\"maxAlive\":[5,5,5,5],\"eliteChance\":0}}}",
        });
        LoadResult r = c.Load();
        Assert.True(r.Ok, r.Report.ToString());
        var w = new World(r.Content!, new WorldSetup { PlayerCount = 1, PlayerWeapons = ["weapon/w"], Wave = "wave/capped" });
        w.SetGodMode(0, true);
        for (int t = 0; t < 12 * SimConstants.TickRate; t++)
        {
            w.Step(Idle);
            Assert.True(w.Enemies.Length + w.SpawnMarkers.Length <= 5);
        }
        Assert.True(w.WaveCappedTicks > 0);
        Assert.Equal(5, w.Wave!.Value.Spawned); // nothing banked: no burst when room opens later
    }

    [Fact]
    public void Spawns_KeepTheirDistance_ShowAMarker_AndIncludeElites()
    {
        int elites = 0;
        for (ulong seed = 1; seed <= 3; seed++)
        {
            World w = Make(4, seed: seed);
            var seen = new HashSet<int>();
            for (int t = 0; t < 42 * SimConstants.TickRate; t++)
            {
                w.Step(Idle);
                foreach (SpawnMarker m in w.SpawnMarkers)
                {
                    if (m.SpawnTick - w.Tick != TestContent.Base.Wave(Wave).Def.Spawns.SpawnMarkerTicks - 1) continue; // just placed
                    for (int p = 0; p < 4; p++)
                    {
                        (float px, float py) = w.Position(p);
                        Assert.True(MathF.Sqrt((m.X - px) * (m.X - px) + (m.Y - py) * (m.Y - py)) >= 8f - 1e-3f);
                    }
                }
                foreach (EnemyState e in w.Enemies)
                    if (e.Elite >= 0 && seen.Add(e.Id)) elites++;
            }
        }
        Assert.True(elites > 0, "no elites in three 4P waves");
    }

    [Fact]
    public void WaveEnd_DespawnsEverything()
    {
        World w = Make(1);
        TestSteps.Until(w, () => w.Wave!.Value.Status != Encounters.ObjectiveStatus.Running, 120 * SimConstants.TickRate, "the wave to end");
        Assert.Equal(Encounters.ObjectiveStatus.Success, w.Wave!.Value.Status);
        Assert.Empty(w.Enemies.ToArray());
        Assert.Empty(w.Telegraphs.ToArray());
        Assert.Equal(0, w.EffectQueue.Pending);
    }
}
