using Evolve.Core.Bots;
using Evolve.Core.Content;
using Evolve.Core.Feedback;
using Evolve.Core.Runs;
using Evolve.Core.Simulation;

namespace Evolve.Core.Tests;

/// <summary>N1 Issue 5 (ADR-0004 §1, §8): the Cue event, <c>registries/cues.json</c> and <c>verb/play-cue</c>.</summary>
public class CueTests
{
    private static readonly PlayerCommand[] Idle = new PlayerCommand[SimConstants.MaxPlayers];

    private static World Boss(string wave, string weapon, ulong seed)
    {
        var w = new World(TestContent.Base, new WorldSetup { PlayerCount = 1, Wave = wave, Seed = seed, PlayerWeapons = [weapon] });
        w.SetGodMode(0, true);
        w.Step(Idle);
        if (wave == "wave/lockdown-ai") OpenTheShell(w);
        return w;
    }

    /// <summary>The Lockdown core is shelled until a terminal is armed (LockdownAiTests): wait out the intro, arm one.</summary>
    private static void OpenTheShell(World w)
    {
        for (int t = 0; t < (int)(8.2f * SimConstants.TickRate); t++) w.Step(Idle);
        int terminal = w.Enemies.ToArray().First(e => !e.Dead && TestContent.Base.EnemyList[e.Def].Id == "enemy/terminal").Id;
        w.KillEnemy(terminal, 0);
        w.Step(Idle);
    }

    private static SimEvent[] Cues(World w, string id) =>
        [.. w.Events.Where(e => e.Type == SimEventType.Cue && e.Flags >= 0 && TestContent.Base.Cues[e.Flags].Id == id)];

    [Fact]
    public void BaseRegistry_HasTheEngineCues()
    {
        foreach (string id in EngineCues.All) Assert.True(TestContent.Base.CueIndex(id) >= 0, $"{id} is not in registries/cues.json");
        Assert.True(TestContent.Base.AllIds.Contains(EngineCues.BossPhase));
    }

    [Theory]
    [InlineData("wave/warden-unit", "weapon/security-smg", 12UL)]
    [InlineData("wave/lockdown-ai", "weapon/railgun", 13UL)]
    public void ABossPhase_ArrivesAsANamedCue_WithTheBossAsSubject(string wave, string weapon, ulong seed)
    {
        World w = Boss(wave, weapon, seed);
        BossBarView bar = w.BossBar!.Value;
        w.DamageEnemyForTest(bar.EnemyId, 1e7f); // past the first threshold: phase 1 starts
        SimEvent cue = Assert.Single(Cues(w, EngineCues.BossPhase));
        Assert.Equal(bar.EnemyId, cue.EntityId);
        Assert.Equal(-1, cue.Owner);
        Assert.Equal(1f, cue.Amount);
        // No magic Mechanic amounts: Mechanic events carry a MechanicSignal and nothing else.
        Assert.DoesNotContain(w.Events, e => e.Type == SimEventType.Mechanic);
    }

    [Fact]
    public void AWholeBossFight_RaisesOnlyNamedCues_ForEveryPhase()
    {
        World w = Boss("wave/warden-unit", "weapon/security-smg", 12);
        int id = w.BossBar!.Value.EnemyId;
        var phases = new List<float>();
        int signals = Enum.GetValues<Characters.MechanicSignal>().Length;
        for (int k = 0; k < 2; k++)
        {
            w.DamageEnemyForTest(id, 1e7f);
            phases.AddRange(Cues(w, EngineCues.BossPhase).Select(e => e.Amount));
            for (int t = 0; t < 125; t++)
            {
                w.Step(Idle);
                Assert.DoesNotContain(w.Events, e => e.Type == SimEventType.Mechanic && (e.Amount < 0f || e.Amount >= signals));
                phases.AddRange(Cues(w, EngineCues.BossPhase).Select(e => e.Amount));
            }
        }
        Assert.Equal([1f, 2f], phases);
    }

    [Fact]
    public void TheBossPhaseCue_SoundsAsTheBossesOwnAlarm()
    {
        var map = new SoundMap(FeedbackDef.Load(Path.Combine(TestContent.ContentRoot, "base", "presentation", "feedback.json")));
        foreach ((string wave, string weapon, ulong seed, string boss) in new[]
                 { ("wave/warden-unit", "weapon/security-smg", 12UL, "enemy/warden-unit"), ("wave/lockdown-ai", "weapon/railgun", 13UL, "enemy/lockdown-core") })
        {
            World w = Boss(wave, weapon, seed);
            var watch = new SoundWatch(map, TestContent.Base);
            var plays = new List<SoundPlay>();
            watch.Step(w, plays);
            w.DamageEnemyForTest(w.BossBar!.Value.EnemyId, 1e7f);
            plays.Clear();
            watch.Events(w, 0, plays);
            Assert.Contains(plays, p => map.Cues[p.Cue].On == SoundKeys.Cue(EngineCues.BossPhase, boss));
        }
    }

    [Fact]
    public void UnknownCue_FailsValidation()
    {
        string root = Path.Combine(Path.GetTempPath(), "evolve-tests", "cue-typo-" + Guid.NewGuid().ToString("N"));
        string pack = Path.Combine(root, "typo");
        Directory.CreateDirectory(Path.Combine(pack, "items"));
        File.WriteAllText(Path.Combine(pack, "pack.json"), "{ \"id\": \"typo\", \"version\": \"0.1.0\", \"contentFormat\": 1, \"dependsOn\": [\"base\"] }");
        File.WriteAllText(Path.Combine(pack, "items", "chime.json"),
            "{ \"id\": \"item/chime\", \"display\": \"Chime\", \"effects\": [ { \"on\": \"trigger:on-kill\", \"do\": [ { \"verb\": \"verb/play-cue\", \"cue\": \"cue/boss-phse\" } ] } ] }");
        CopyBase(root);
        File.WriteAllText(Path.Combine(root, "manifest.json"), "{\"format\":1,\"packs\":[\"base\",\"typo\"]}");
        LoadResult r = ContentLoader.Load(root);
        Assert.False(r.Ok);
        Assert.Contains(r.Report.Errors, e => e.Message.Contains("unknown cue 'cue/boss-phse'"));
    }

    [Fact]
    public void Addon_FiresItsCustomCue_FromData()
    {
        ContentSet c = AddonContent.Set;
        int chime = c.CueIndex("cue/sonic-chime");
        Assert.True(chime >= 0);
        var options = new BotRunOptions { Players = 1, Wave = "wave/sonic-cull", Weapons = ["weapon/sonic-emitter"], BudgetMsPerTick = TestBudget.Ms };
        var w = new World(c, BotRunner.SetupFor(c, options, 3));
        var commands = new PlayerCommand[SimConstants.MaxPlayers];
        int kills = 0, chimes = 0;
        while (w.Tick < 30 * SimConstants.TickRate)
        {
            BotInput.Fill(w, commands);
            w.Step(commands);
            var killed = w.Events.Where(e => e.Type == SimEventType.Kill && e.Owner == 0).Select(e => e.EntityId).ToHashSet();
            kills += killed.Count;
            foreach (SimEvent e in w.Events.Where(e => e.Type == SimEventType.Cue && e.Flags == chime))
            {
                chimes++;
                Assert.Contains(e.EntityId, killed); // subject: the enemy the emitter killed
                Assert.Equal(0, e.Owner);
                Assert.Equal(1f, e.Amount);
            }
        }
        Assert.True(chimes > 0, "the add-on's on-kill cue never fired");
        Assert.True(chimes <= kills);
    }

    private static void CopyBase(string root)
    {
        string from = Path.Combine(TestContent.ContentRoot, "base");
        foreach (string file in Directory.GetFiles(from, "*", SearchOption.AllDirectories))
        {
            string dest = Path.Combine(root, "base", Path.GetRelativePath(from, file));
            Directory.CreateDirectory(Path.GetDirectoryName(dest)!);
            File.Copy(file, dest);
        }
    }
}
