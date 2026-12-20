using Evolve.Core.Content;
using Evolve.Core.Encounters;
using Evolve.Core.Replay;
using Evolve.Core.Runs;
using Evolve.Core.Simulation;

namespace Evolve.Core.Tests;

/// <summary>M1 Issue 3: player HP, contact damage (armor, dodge, god mode, cooldown), out, regen.</summary>
public class PlayerHpTests
{
    private static readonly PlayerCommand[] Idle = new PlayerCommand[SimConstants.MaxPlayers];

    /// <summary>A biter (contact 10, cooldown 0.5 s, doesn't move), a harmless weapon and armor/dodge/regen/HP items.</summary>
    private static ContentSet Load()
    {
        using var temp = new TempContent();
        temp.Pack("base", new()
        {
            ["enemies/biter.json"] = TempContent.Enemy("biter", hp: 1000000).Replace("\"radius\":0.4", "\"radius\":0.4,\"contactDamage\":10"),
            ["weapons/none.json"] = TempContent.Weapon("none", range: 0.1f),
            ["items/plate.json"] = "{\"id\":\"item/plate\",\"display\":\"p\",\"modifiers\":[{\"stat\":\"stat/armor\",\"op\":\"flat\",\"value\":15}]}",
            ["items/dodgy.json"] = "{\"id\":\"item/dodgy\",\"display\":\"d\",\"modifiers\":[{\"stat\":\"stat/dodge\",\"op\":\"flat\",\"value\":0.5}]}",
            ["items/regen.json"] = "{\"id\":\"item/regen\",\"display\":\"r\",\"modifiers\":[{\"stat\":\"stat/hp-regen\",\"op\":\"flat\",\"value\":6}]}",
            ["items/heart.json"] = "{\"id\":\"item/heart\",\"display\":\"h\",\"modifiers\":[{\"stat\":\"stat/max-hp\",\"op\":\"flat\",\"value\":50}]}",
        });
        LoadResult r = temp.Load();
        Assert.True(r.Ok, r.Report.ToString());
        return r.Content!;
    }

    private static World Touching(ContentSet c, params string[] items) => new(c, new WorldSetup
    {
        PlayerCount = 1,
        PlayerWeapons = ["weapon/none"],
        PlayerItems = [items],
        Enemies = [new EnemySpawn("enemy/biter", 0.8f, 0f)], // overlapping the player at (0, 0)
    });

    private static List<SimEvent> Run(World w, int ticks)
    {
        var events = new List<SimEvent>();
        for (int t = 0; t < ticks; t++)
        {
            w.Step(Idle);
            events.AddRange(w.Events);
        }
        return events;
    }

    [Fact]
    public void ContactDamage_HitsAtMostOncePerCooldown()
    {
        World w = Touching(Load());
        Assert.Equal(100f, w.Hp(0));
        List<SimEvent> hurt = Run(w, 60).Where(e => e.Type == SimEventType.PlayerHurt).ToList();
        Assert.Equal(2, hurt.Count); // 1 s at a 0.5 s cooldown
        Assert.Equal(80f, w.Hp(0), 3);
    }

    [Fact]
    public void Armor_ReducesContactDamage()
    {
        World w = Touching(Load(), "item/plate");
        Run(w, 1);
        Assert.Equal(95f, w.Hp(0), 3); // armor 15 → ×0.5
    }

    [Fact]
    public void Dodge_AvoidsAboutItsShareOfHits_Deterministically()
    {
        float RunOnce()
        {
            World w = Touching(Load(), "item/dodgy");
            w.SetGodMode(0, false);
            List<SimEvent> hurt = Run(w, 40 * 30).Where(e => e.Type == SimEventType.PlayerHurt).ToList();
            return hurt.Count(e => e.Amount == 0f) / (float)hurt.Count;
        }
        float dodged = RunOnce();
        Assert.InRange(dodged, 0.35f, 0.65f);
        Assert.Equal(dodged, RunOnce());
    }

    [Fact]
    public void GodMode_TakesNoDamage()
    {
        World w = Touching(Load());
        w.SetGodMode(0, true);
        Run(w, 600);
        Assert.Equal(100f, w.Hp(0));
        Assert.False(w.IsOut(0));
    }

    [Fact]
    public void ZeroHp_SetsOut_AndFailsTheWave()
    {
        var w = new World(TestContent.Base, BotRunner.SetupFor(TestContent.Base, new BotRunOptions { Players = 1 }, 4));
        float dealt = w.DamagePlayer(0, 1000f);
        Assert.Equal(100f, dealt);
        Assert.True(w.IsOut(0));
        Assert.Contains(w.Events, e => e.Type == SimEventType.PlayerOut && e.Owner == 0);
        w.Step(Idle);
        Assert.Equal(ObjectiveStatus.Failed, w.Wave!.Value.Status);
        Assert.Equal(0f, w.DamagePlayer(0, 10f)); // out players take nothing more
    }

    [Fact]
    public void Regen_Heals_AndHpNeverExceedsMax_WhichClampsDown()
    {
        World w = Touching(Load(), "item/regen", "item/heart");
        Assert.Equal(150f, w.Hp(0));
        w.DamagePlayer(0, 30f);
        w.SetGodMode(0, true);
        Run(w, 60);
        Assert.Equal(126f, w.Hp(0), 1); // +6 per second
        Run(w, 10 * 60);
        Assert.Equal(150f, w.Hp(0), 3);
    }

    [Fact]
    public void ADeath_Replays()
    {
        var s = new RunSession(TestContent.Base, new WorldSetup
        {
            PlayerCount = 1,
            PlayerWeapons = ["weapon/auto-shotgun"],
            Enemies = [.. Scenes.DemoScenes.Ring("enemy/crawler", 40, 5f)],
            Seed = 3,
        });
        while (!s.World.IsOut(0) && s.World.Tick < 3600) s.Step(Idle);
        Assert.True(s.World.IsOut(0), "40 crawlers should overwhelm an idle player");
        ReplayVerifyResult v = ReplayVerifier.Verify(TestContent.Base, s.BuildReplay());
        Assert.True(v.Ok, v.ToString());
    }

    [Fact]
    public void BotRunner_ReportsDeaths()
    {
        // Deaths, not speed: a huge tick budget keeps the parallel test suite's load from failing this (p99 > 50 ms).
        BotRunSummary s = BotRunner.Run(TestContent.Base, new BotRunOptions { Seeds = 6, Players = 1, Weapons = ["weapon/auto-shotgun"], BudgetMsPerTick = 10_000 });
        Assert.Contains(s.Runs, r => r.Outcome == "failed" && r.Deaths == 1 && r.FirstDeathSeconds > 0f);
        Assert.Contains("Downs (first at s)", s.ToMarkdown()); // M5 Issue 1: deaths are reported as downs (mid-wave returns are revives)
        Assert.Equal(0, s.ExitCode); // a lost wave is a result, not an error
    }
}
