using Evolve.Core.Feedback;
using Evolve.Core.Replay;
using Evolve.Core.Runs;
using Evolve.Core.Scenes;
using Evolve.Core.Simulation;

namespace Evolve.Core.Tests;

/// <summary>M6 SFX pass (docs/audio/direction.md): the event → sound map, its coverage lint, the synth and the watcher.</summary>
public class SoundTests
{
    private static FeedbackDef Def => FeedbackDef.Load(Path.Combine(TestContent.ContentRoot, "base", "presentation", "feedback.json"));
    private static readonly PlayerCommand[] Idle = new PlayerCommand[SimConstants.MaxPlayers];

    [Fact]
    public void BaseContent_HasASoundForEveryEvent_AndNoStrayCues()
    {
        var map = new SoundMap(Def);
        (List<string> errors, List<string> warnings) = SoundCoverage.Check(map, TestContent.Base);
        Assert.True(errors.Count == 0, "events with no sound:\n" + string.Join("\n", errors));
        Assert.True(warnings.Count == 0, "sound warnings:\n" + string.Join("\n", warnings));
    }

    [Fact]
    public void EverySimEventType_HasAKey()
    {
        foreach (SimEventType t in Enum.GetValues<SimEventType>())
            Assert.True(SoundKeys.ForEvent(t) != null, $"SimEventType.{t} has no sound key (add it to SoundKeys.ForEvent and feedback.json)");
    }

    [Fact]
    public void Keys_FallBackUpTheirPath_ThenGoSilent()
    {
        var def = new FeedbackDef
        {
            Groups = [new CueGroupDef { Id = "g" }],
            Cues = [new CueDef { On = "shot", Group = "g", Synth = new() }, new CueDef { On = "statusTick", Group = "g", Silent = true }],
        };
        var map = new SoundMap(def);
        Assert.Equal(0, map.Resolve("shot/weapon/new-gun")); // a new weapon is never silent by accident
        Assert.Equal(-1, map.Resolve("ui/confirm"));
        Assert.Equal(1, map.Resolve("statusTick"));
        Assert.False(map.Audible(1)); // mapped on purpose to nothing
        (List<string> errors, _) = SoundCoverage.Check(map, TestContent.Base);
        Assert.Contains(errors, e => e.Contains("'ui/confirm'"));
    }

    [Fact]
    public void Telegraphs_OutrankEverything_AndHitsRankLowest()
    {
        FeedbackDef d = Def;
        var map = new SoundMap(d);
        int Prio(string key) => map.Cues[map.Resolve(key)].Priority;
        int top = map.Cues.Where(c => !c.Ui).Max(c => c.Priority);
        Assert.Equal(top, Prio("telegraph"));
        Assert.Equal(top, Prio("telegraph/enemy/lockdown-core/line"));
        Assert.True(Prio("playerHurt") > Prio("reaction") && Prio("playerHurt") > Prio("shot/weapon/railgun"));
        Assert.Equal(map.Cues.Where(c => !c.Ui && !c.Silent).Min(c => c.Priority), Prio("hit"));
        Assert.True(map.Cues[map.Resolve("hit")].Duckable && !map.Cues[map.Resolve("telegraph")].Duckable);
    }

    [Fact]
    public void Synth_IsDeterministic_Short_AndNeverClips()
    {
        foreach (CueDef c in Def.Cues)
        {
            if (c.Synth == null) continue;
            float[] a = SfxSynth.Render(c.Synth), b = SfxSynth.Render(c.Synth);
            Assert.Equal(a, b);
            Assert.True(a.Length <= SfxSynth.SampleRate * 2, $"{c.On} is longer than 2 s (placeholders stay short)");
            Assert.True(a.Max(MathF.Abs) <= 1f, $"{c.On} clips");
            Assert.True(a.Max(MathF.Abs) > 0.01f, $"{c.On} renders silence");
        }
    }

    [Fact]
    public void GroupCap_HoldsAcrossCues()
    {
        var mix = new CueMixer(16);
        Assert.True(mix.Play(1, 30, 4, 0, 0, 60, group: 0, groupMax: 2) >= 0);
        Assert.True(mix.Play(2, 30, 4, 0, 0, 60, group: 0, groupMax: 2) >= 0);
        Assert.Equal(-1, mix.Play(3, 30, 4, 0, 0, 60, group: 0, groupMax: 2)); // a third shot sound of the group: skipped
        Assert.True(mix.Play(4, 100, 4, 0, 0, 60, group: 1, groupMax: 2) >= 0); // a telegraph still plays
        Assert.Equal(100, mix.HighestPriority(1));
    }

    [Fact]
    public void CrowdScene_SoundsShotsHitsAndKills_AndTheSimHashIsUnchanged()
    {
        var map = new SoundMap(Def);
        ulong Run(bool sound, out HashSet<string> heard)
        {
            heard = [];
            var w = new World(TestContent.Base, CrowdScene.Setup(TestContent.Base));
            var watch = new SoundWatch(map, TestContent.Base);
            var plays = new List<SoundPlay>();
            for (int t = 0; t < 400; t++)
            {
                CrowdScene.TopUp(w);
                w.Step(Idle);
                if (!sound) continue;
                plays.Clear();
                watch.Step(w, plays);
                foreach (SoundPlay p in plays) heard.Add(map.Cues[p.Cue].On);
            }
            return w.ComputeHash();
        }
        ulong silent = Run(false, out _), loud = Run(true, out HashSet<string> heard);
        Assert.Equal(silent, loud);
        Assert.Contains(heard, k => k.StartsWith("shot", StringComparison.Ordinal));
        Assert.DoesNotContain("hit", heard); // nobody aims here: weapons that fire themselves land silently
        Assert.Contains(heard, k => k.StartsWith("kill", StringComparison.Ordinal));
    }

    [Fact]
    public void ARun_SoundsWaveStart_BreakActions_AndWaveEnd()
    {
        var map = new SoundMap(Def);
        var s = new RunSession(TestContent.Base, new WorldSetup { PlayerCount = 1, Run = "run/biome-1", Seed = 7, PlayerWeapons = ["weapon/security-smg"] });
        s.Console("god all on");
        var watch = new SoundWatch(map, TestContent.Base);
        var heard = new List<string>();
        var plays = new List<SoundPlay>();
        void Step()
        {
            s.Step(Idle);
            plays.Clear();
            watch.Step(s.World, plays);
            heard.AddRange(plays.Select(p => map.Cues[p.Cue].On));
        }
        for (int t = 0; t < 5 && s.World.InBreak; t++)
        {
            // The prep break: a refused action buzzes, ready plays its own cue.
            plays.Clear();
            var bad = new BreakCommand(0, "action/buy", Index: 99);
            watch.Action(s.World, watch.ActionKey(s.World, bad), s.Act(bad).Ok, 0, s.World.Events.Count, plays);
            var ready = new BreakCommand(0, "action/ready");
            int before = s.World.Events.Count;
            watch.Action(s.World, watch.ActionKey(s.World, ready), s.Act(ready).Ok, 0, before, plays);
            heard.AddRange(plays.Select(p => map.Cues[p.Cue].On));
            Step();
        }
        TestSteps.Until(Step, () => heard.Any(k => k.StartsWith("waveStart", StringComparison.Ordinal)), 30 * SimConstants.TickRate, "a wave start sound");
        Assert.True(s.World.EndWaveNow(win: true));
        plays.Clear();
        watch.Events(s.World, 0, plays); // the debug end runs between steps, like a break action
        heard.AddRange(plays.Select(p => map.Cues[p.Cue].On));
        TestSteps.Until(Step, () => heard.Contains("waveEnd") || heard.Contains("runWon"), 5 * SimConstants.TickRate, "the wave end sound");
        if (heard.Contains("ui/denied")) Assert.Contains("action/ready", heard); // when the run opened on a prep break
    }
}
