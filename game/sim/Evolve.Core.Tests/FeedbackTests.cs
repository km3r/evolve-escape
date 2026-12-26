using Evolve.Core.Feedback;
using Evolve.Core.Input;
using Evolve.Core.Scenes;
using Evolve.Core.Simulation;

namespace Evolve.Core.Tests;

/// <summary>M1 Issue 23: presentation-only feedback rules (hit-stop, numbers, shake, cue mix) and that the sim never sees them.</summary>
public class FeedbackTests
{
    private static FeedbackDef Def => FeedbackDef.Load(Path.Combine(TestContent.ContentRoot, "base", "presentation", "feedback.json"));

    [Fact]
    public void FeedbackFile_Loads_AndEveryEventHasACue()
    {
        var map = new SoundMap(Def);
        Assert.Empty(map.Problems);
        foreach (SimEventType t in new[] { SimEventType.Hit, SimEventType.Kill, SimEventType.Telegraph, SimEventType.Dash, SimEventType.PlayerHurt, SimEventType.Reaction })
            Assert.True(map.Audible(map.Resolve(SoundKeys.ForEvent(t)!)), $"{t} has no audible cue");
        Assert.True(map.Audible(map.Resolve("mechanic/warning")));
    }

    [Fact]
    public void HitStop_LimitHolds_InTheCrowdScene()
    {
        var limiter = new HitStopLimiter(Def.HitStop);
        var w = new World(TestContent.Base, CrowdScene.Setup(TestContent.Base));
        var commands = new PlayerCommand[SimConstants.MaxPlayers];
        int granted = 0;
        for (int t = 0; t < 600; t++)
        {
            CrowdScene.TopUp(w);
            w.Step(commands);
            foreach (SimEvent e in w.Events)
                if (e.Type is SimEventType.Hit or SimEventType.Reaction && e.EntityId >= 0)
                    granted += limiter.Request(e.EntityId, w.Tick, 3) > 0 ? 1 : 0; // ask for every hit: the worst case
            Assert.True(limiter.Active(w.Tick) <= 8);
            if (t % 60 == 0) limiter.Trim(w.Tick);
        }
        Assert.True(granted > 0);
    }

    [Fact]
    public void HitStop_OncePerEntityPer20Frames_AndAtMost3Frames()
    {
        var l = new HitStopLimiter(new HitStopDef());
        Assert.Equal(3, l.Request(1, 0, 9));
        Assert.Equal(0, l.Request(1, 10, 2));
        Assert.Equal(2, l.Request(1, 20, 2));
    }

    [Fact]
    public void DamageNumbers_MergeAbove10PerSecond()
    {
        var m = new DamageNumberMerger(10);
        int separate = Enumerable.Range(0, 30).Count(i => !m.ShouldMerge(0, i));
        Assert.Equal(10, separate);
        Assert.False(m.ShouldMerge(1, 5)); // per player
        Assert.False(m.ShouldMerge(0, 100)); // a second later: separate again
    }

    [Fact]
    public void Trauma_CapsPlayerCausedShake()
    {
        var t = new Trauma(new ShakeDef());
        for (int i = 0; i < 10; i++) t.Add(0.12f, playerCaused: true);
        Assert.Equal(0.3f, t.Value, 4);
        t.Add(0.5f, playerCaused: false);
        Assert.Equal(0.8f, t.Value, 4);
        Assert.Equal(0f, t.Offset(0f)); // the reduce setting at 0 removes it
    }

    [Fact]
    public void Telegraphs_AreAlwaysAudible_InAFullMix()
    {
        var mix = new CueMixer(4);
        for (int i = 0; i < 4; i++) Assert.True(mix.Play(cue: i, priority: 10, maxVoices: 4, minGapFrames: 0, frame: 0, frames: 60) >= 0);
        Assert.Equal(-1, mix.Play(cue: 9, priority: 10, maxVoices: 4, minGapFrames: 0, frame: 1, frames: 60)); // full of equals: skip
        Assert.True(mix.Play(cue: 7, priority: 100, maxVoices: 4, minGapFrames: 0, frame: 1, frames: 60) >= 0); // telegraph steals
    }

    [Fact]
    public void SimHash_IsTheSame_WithFeedbackOnOrOff()
    {
        ulong Run(bool feedback)
        {
            var w = new World(TestContent.Base, CrowdScene.Setup(TestContent.Base));
            var limiter = new HitStopLimiter(Def.HitStop);
            var mix = new CueMixer(Def.Voices);
            var commands = new PlayerCommand[SimConstants.MaxPlayers];
            for (int t = 0; t < 300; t++)
            {
                CrowdScene.TopUp(w);
                w.Step(commands);
                if (!feedback) continue;
                foreach (SimEvent e in w.Events)
                {
                    limiter.Request(e.EntityId, w.Tick, 3);
                    mix.Play((int)e.Type, 1, 4, 0, w.Tick, 10);
                }
            }
            return w.ComputeHash();
        }
        Assert.Equal(Run(false), Run(true));
    }
}

/// <summary>M1 playtest C8: one player's hit cues can't fill the mix.</summary>
public class CueOwnerCapTests
{
    [Fact]
    public void PerOwnerCap_LimitsOnePlayer_NotTheOthers()
    {
        var mix = new CueMixer(16);
        Assert.True(mix.Play(1, 10, 6, 0, 0, 60, owner: 0, perOwnerMax: 2) >= 0);
        Assert.True(mix.Play(1, 10, 6, 0, 1, 60, owner: 0, perOwnerMax: 2) >= 0);
        Assert.Equal(-1, mix.Play(1, 10, 6, 0, 2, 60, owner: 0, perOwnerMax: 2)); // P1's third hit sound: skipped
        Assert.True(mix.Play(1, 10, 6, 0, 3, 60, owner: 1, perOwnerMax: 2) >= 0);  // P2 still heard
    }

    /// <summary>User 2026-12-25 ("too busy"): a gun that keeps firing fades into the background; a slow one never does.</summary>
    [Fact]
    public void A_repeating_sound_sinks_and_thins_out_and_comes_back_after_a_pause()
    {
        var map = new SoundMap(new FeedbackDef
        {
            Groups = [new CueGroupDef { Id = "shot", RepeatDb = -9f }],
            Cues = [new CueDef { On = "shot/a", Group = "shot" }, new CueDef { On = "shot/b", Group = "shot", RepeatDb = -5f }],
        });
        Assert.Equal([-9f, -5f], map.Cues.Select(c => c.RepeatDb)); // a hand-aimed weapon can sink less than its group
        var m = new CueMix("shot/x", 0, 30, -17f, 4, 0, 0, 8, true, 0f, false, false, RepeatDb: -9f, RepeatPlays: 4, RepeatRecoverFrames: 90, RepeatGapFrames: 20);
        var mix = new CueMixer(24);
        Assert.True(mix.Play(1, 0, m, 0, 3, out float first) >= 0);
        Assert.Equal(0f, first);
        int heard = 0;
        float last = 0f;
        for (int f = 10; f <= 600; f += 10) // six shots a second
            if (mix.Play(1, 0, m, f, 3, out float db) >= 0) { heard++; last = db; }
        Assert.InRange(heard, 25, 40); // about half of the 60
        Assert.InRange(last, -9f, -5f);
        Assert.True(mix.Play(1, 1, m, 601, 3, out float other) >= 0 && other == 0f); // another player's gun is its own
        Assert.True(mix.Play(1, 0, m, 760, 3, out float rested) >= 0 && rested == 0f);
        for (int f = 1000; f <= 1600; f += 60) Assert.True(mix.Play(2, 0, m, f, 3, out float slow) >= 0 && slow == 0f); // one a second
    }
}
