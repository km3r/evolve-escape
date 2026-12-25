using Evolve.Core.Bots;
using Evolve.Core.Content;
using Evolve.Core.Debug;
using Evolve.Core.Encounters;
using Evolve.Core.Runs;
using Evolve.Core.Simulation;

namespace Evolve.Core.Tests;

/// <summary>N1 Issue 6 (ADR-0004 §5): arena feature kinds as data, the one feature store, and arena layouts.</summary>
public class FeatureTests
{
    private static string FixtureRoot => Path.GetFullPath(Path.Combine(TestContent.ContentRoot, "..", "fixtures", "m6"));

    [Fact]
    public void BasePack_DefinesTheEngineKinds_AsData()
    {
        ContentSet c = TestContent.Base;
        foreach (string id in EngineFeatures.All) Assert.True(c.FeatureKindIndex(id) >= 0, id);
        FeatureKindDef door = c.FeatureKinds[c.FeatureKindIndex(EngineFeatures.Door)];
        Assert.True(door.BlocksBodies && door.BlocksFlow && !door.BlocksShots);
        Assert.Equal(8f, door.OnSolid!.Damage);
        // The data repeats the built-in numbers (the frozen fixture plays on the built-ins).
        foreach (string id in EngineFeatures.All)
        {
            FeatureKindDef data = c.FeatureKinds[c.FeatureKindIndex(id)], builtIn = EngineFeatures.BuiltIn(id);
            Assert.Equal(builtIn.BlocksBodies, data.BlocksBodies);
            Assert.Equal(builtIn.HurtsEnemies, data.HurtsEnemies);
            Assert.Equal(builtIn.WarningTelegraph, data.WarningTelegraph);
            Assert.Equal(builtIn.Hurts?.DamagePerTick, data.Hurts?.DamagePerTick);
            Assert.Equal(builtIn.Hurts?.MaxHpSharePerSecond, data.Hurts?.MaxHpSharePerSecond);
            Assert.Equal(builtIn.OnSolid?.Damage, data.OnSolid?.Damage);
        }
    }

    [Fact]
    public void FrozenFixture_HasNoFeaturesFolder_AndGetsTheBuiltInKinds()
    {
        Assert.False(Directory.Exists(Path.Combine(FixtureRoot, "base", "features")));
        LoadResult r = ContentLoader.Load(FixtureRoot);
        Assert.True(r.Ok, r.Report.ToString());
        foreach (string id in EngineFeatures.All)
        {
            Assert.True(r.Content!.FeatureKindIndex(id) >= 0, id);
            Assert.Contains(r.Report.Warnings, w => w.Message.Contains(id));
        }
    }

    [Fact]
    public void LockdownCoreDoorLayout_IsExactlyTheSegmentsTheDirectorComputed()
    {
        ArenaDef arena = TestContent.Base.Arena("arena/lockdown-core");
        float hw = arena.Width / 2f, hd = arena.Depth / 2f, t = 0.25f, c = 1.8f, mx = (c + hw) * 0.5f, my = (c + hd) * 0.5f;
        float[][] computed =
        [
            [-hw, -t, -mx, t], [-mx, -t, -c, t], [c, -t, mx, t], [mx, -t, hw, t],
            [-t, c, t, my], [-t, my, t, hd], [-t, -my, t, -c], [-t, -hd, t, -my],
        ];
        float[][] layout = new AreasRef { Layout = "doors" }.Resolve(arena.Layouts);
        Assert.Equal(8, layout.Length);
        for (int i = 0; i < 8; i++) Assert.Equal(computed[i], layout[i]); // bit-exact floats: same walls, same flow cells
    }

    [Fact]
    public void LayoutReferences_ResolveToTheSameValuesTheWaveRepeated()
    {
        ContentSet c = TestContent.Base;
        var boss = (BossWaveParams)c.Wave("wave/warden-unit").ObjectiveParams;
        var layouts = c.Arena("arena/warden-yard").Layouts;
        Assert.Equal([0f, 9f], boss.At.Resolve(layouts));
        Assert.Equal(new float[][] { [0, 11], [0, -11], [17, 0], [-17, 0] }, boss.Gates.Resolve(layouts));
        Assert.Equal(boss.Gates.Resolve(layouts), c.Wave("wave/warden-unit").Def.Spawns.Points.Resolve(layouts));
        var ai = (Encounters.Patterns.TerminalSyncParams)c.EnemyPattern(c.EnemyIndex("enemy/lockdown-core"))!.Director.First(d => d.Piece.Id == "piece/terminal-sync").Params;
        Assert.Equal(new float[][] { [12, 7], [12, -7], [-12, -7], [-12, 7] }, ai.Sockets.Resolve(c.Arena("arena/lockdown-core").Layouts));
    }

    [Fact]
    public void ALayoutReference_TheWavesArenaLacks_FailsValidation()
    {
        string root = Path.Combine(Path.GetTempPath(), "evolve-tests", "layout-" + Guid.NewGuid().ToString("N"));
        foreach (string file in Directory.GetFiles(TestContent.ContentRoot, "*", SearchOption.AllDirectories))
        {
            string dest = Path.Combine(root, Path.GetRelativePath(TestContent.ContentRoot, file));
            Directory.CreateDirectory(Path.GetDirectoryName(dest)!);
            File.Copy(file, dest);
        }
        string wave = Path.Combine(root, "base", "waves", "warden-unit.json");
        File.WriteAllText(wave, File.ReadAllText(wave).Replace("\"layout\": \"gates\"", "\"layout\": \"no-such-set\""));
        LoadResult r = ContentLoader.Load(root);
        Assert.False(r.Ok);
        Assert.Contains(r.Report.Errors, e => e.Message.Contains("no layout set 'no-such-set'"));
    }

    [Fact]
    public void ATimedFeature_WarnsWithATelegraph_GoesOnAsAZone_AndEndsByHandle()
    {
        ContentSet c = TestContent.Base;
        var w = new World(c, new WorldSetup { PlayerCount = 1, PlayerWeapons = ["weapon/security-smg"], Seed = 5 });
        int kind = c.FeatureKindIndex(EngineFeatures.LiveFloor);
        Assert.True(w.AddFeature(new FeatureRequest(kind, 4f, 4f, 8f, 6f, WarnTicks: 60, LiveTicks: 120, Handle: "band")));
        Assert.Single(w.Telegraphs.ToArray());
        Assert.Equal(FeatureState.Rising, w.Features[0].State);
        var none = new PlayerCommand[SimConstants.MaxPlayers];
        for (int t = 0; t < 61; t++) w.Step(none);
        Assert.Equal(FeatureState.On, w.Features[0].State);
        Assert.Empty(w.Telegraphs.ToArray());
        Assert.Contains(w.Zones.ToArray(), z => z.Hostile && z.HurtsEnemies && z.Id == w.Features[0].Zone);
        Assert.Equal(1, w.SetFeature("band", "end"));
        Assert.Equal(0, w.Features.Length);
        w.Step(none);
        w.Step(none);
        Assert.Empty(w.Zones.ToArray());
    }

    [Fact]
    public void TheCap_DropsFeaturesPastMaxFeatures()
    {
        ContentSet c = TestContent.Base;
        var w = new World(c, new WorldSetup { PlayerCount = 1, PlayerWeapons = ["weapon/security-smg"], Seed = 5 });
        int kind = c.FeatureKindIndex(EngineFeatures.Gas), max = c.Combat.Encounters.MaxFeatures;
        for (int i = 0; i < max; i++) Assert.True(w.AddFeature(new FeatureRequest(kind, i, 0f, i + 0.5f, 1f)));
        Assert.False(w.AddFeature(new FeatureRequest(kind, -5f, 0f, -4f, 1f)));
        Assert.Equal(max, w.Features.Length);
    }

    [Fact]
    public void TheAddon_PlaysADataOnlyFeatureKind_FromItsArenaLayout()
    {
        ContentSet c = AddonContent.Set;
        int rift = c.FeatureKindIndex("feature/sonic-rift");
        Assert.True(rift >= 0);
        var options = new BotRunOptions { Players = 2, Wave = "wave/sonic-rift", Weapons = ["weapon/sonic-emitter"], BudgetMsPerTick = TestBudget.Ms };
        var w = new World(c, BotRunner.SetupFor(c, options, 7));
        DebugConsole.Execute(w, "god all on");
        // The arena's static features: one rift per layout zone, on from the start, each with its hostile ground zone.
        Assert.Equal(2, w.Features.Length);
        foreach (ArenaFeature f in w.Features)
        {
            Assert.Equal(rift, f.Kind);
            Assert.Equal(FeatureState.On, f.State);
            Assert.Contains(w.Zones.ToArray(), z => z.Id == f.Zone && z.Hostile && z.HurtsEnemies);
        }
        var commands = new PlayerCommand[SimConstants.MaxPlayers];
        int riftKills = 0;
        while (w.Wave!.Value.Status == ObjectiveStatus.Running && w.Tick < 120 * SimConstants.TickRate)
        {
            BotInput.Fill(w, commands);
            w.Step(commands);
            foreach (SimEvent ev in w.Events)
                if (ev.Type == SimEventType.Kill && ev.Owner < 0 && InRift(w, ev.X, ev.Y)) riftKills++;
        }
        Assert.Equal(ObjectiveStatus.Success, w.Wave!.Value.Status);
        Assert.True(riftKills > 0, "mites spawning in the rift die to it (no credit)");
        Assert.Equal(2, w.Features.Length); // static features last the wave (the wave-end cleanup takes their zones)

        static bool InRift(World w, float x, float y)
        {
            foreach (ArenaFeature f in w.Features) if (f.Contains(x, y)) return true;
            return false;
        }
    }
}
