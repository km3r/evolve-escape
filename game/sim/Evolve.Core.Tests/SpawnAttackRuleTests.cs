using Evolve.Core.Content;
using Evolve.Core.Encounters;
using Evolve.Core.Simulation;

namespace Evolve.Core.Tests;

/// <summary>
/// QA gap rules on the code side: G19 same-tick order, G13 one on-screen test, G17 heavy attacks, G23 per-type caps and
/// attack tokens (core-loop.md, combat-and-controls.md, enemies.md, difficulty.md).
/// </summary>
public class SpawnAttackRuleTests
{
    private static readonly PlayerCommand[] Idle = new PlayerCommand[SimConstants.MaxPlayers];

    private static string WaveTypes => File.ReadAllText(Path.Combine(TestContent.ContentRoot, "base", "registries", "wave-types.json"));

    private static string SurviveWave(string id, float seconds, string pool, string extraSpawns = "", string budget = "\"threat\":0.001,\"seconds\":1,\"curve\":[0,1],\"eliteChance\":0") =>
        $"{{\"id\":\"wave/{id}\",\"display\":\"{id}\",\"type\":\"wave-type/survive\",\"params\":{{\"seconds\":{seconds}}},"
        + $"\"spawns\":{{\"pool\":[{pool}],\"startDelaySeconds\":0,\"minPlayerDistance\":2{extraSpawns},\"budget\":{{{budget}}}}}}}";

    private static LoadResult Load(Dictionary<string, string> files)
    {
        using var c = new TempContent().Pack("p", files);
        return c.Load();
    }

    // ---------------------------------------------------------------- G19

    [Fact]
    public void WipeOnTheTimersLastTick_IsAWin()
    {
        LoadResult r = Load(new()
        {
            ["weapons/w.json"] = TempContent.Weapon("w", damage: 0.01f),
            ["enemies/dummy.json"] = TempContent.Enemy("dummy", extra: ",\"threatCost\":1"),
            ["registries/wave-types.json"] = WaveTypes,
            ["waves/short.json"] = SurviveWave("short", 1f, "\"enemy/dummy\""),
        });
        Assert.True(r.Ok, r.Report.ToString());
        var w = new World(r.Content!, new WorldSetup { PlayerCount = 2, PlayerWeapons = ["weapon/w", "weapon/w"], Wave = "wave/short" });
        for (int t = 0; t < SimConstants.TickRate - 1; t++) w.Step(Idle);
        Assert.Equal(ObjectiveStatus.Running, w.Wave!.Value.Status);
        // Everyone goes out on the tick the timer runs out: ties go to the players.
        w.DamagePlayer(0, 10_000f, -1, DamageKind.Hit);
        w.DamagePlayer(1, 10_000f, -1, DamageKind.Hit);
        w.Step(Idle);
        Assert.Equal(ObjectiveStatus.Success, w.Wave!.Value.Status);
    }

    [Fact]
    public void WipeBeforeTheTimer_FailsTheWave_ByTheCoreCheck()
    {
        LoadResult r = Load(new()
        {
            ["weapons/w.json"] = TempContent.Weapon("w", damage: 0.01f),
            ["enemies/dummy.json"] = TempContent.Enemy("dummy", extra: ",\"threatCost\":1"),
            ["registries/wave-types.json"] = WaveTypes,
            ["waves/short.json"] = SurviveWave("short", 5f, "\"enemy/dummy\""),
        });
        Assert.True(r.Ok, r.Report.ToString());
        var w = new World(r.Content!, new WorldSetup { PlayerCount = 1, PlayerWeapons = ["weapon/w"], Wave = "wave/short" });
        w.Step(Idle);
        w.DamagePlayer(0, 10_000f, -1, DamageKind.Hit);
        w.Step(Idle);
        Assert.Equal(ObjectiveStatus.Failed, w.Wave!.Value.Status);
        Assert.Equal("Everyone is out", w.Wave!.Value.Text);
    }

    // ---------------------------------------------------------------- G13

    [Fact]
    public void Bloater_KilledOffScreen_Fizzles_OnScreen_Bursts()
    {
        var w = new World(TestContent.Base, new WorldSetup { PlayerCount = 1, PlayerWeapons = ["weapon/railgun"], Arena = "arena/cellblock-a" });
        (float px, float py) = w.Position(0);
        CameraFrame f = w.CameraTarget;
        int off = w.SpawnEnemy("enemy/bloater", px + f.Width * 0.5f - 0.5f, py); // inside the frame but not 1 u inside
        Assert.False(w.OnScreen(w.Enemies[0].X, w.Enemies[0].Y));
        w.KillEnemy(off);
        Assert.Empty(w.Telegraphs.ToArray());

        int on = w.SpawnEnemy("enemy/bloater", px + 4f, py);
        w.KillEnemy(on);
        Assert.Single(w.Telegraphs.ToArray());
    }

    // ---------------------------------------------------------------- G17

    [Fact]
    public void BaseContent_HeavyAttacks_AreMarked()
    {
        bool Heavy(string enemy, string behaviour) =>
            TestContent.Base.Enemy(enemy).Behaviours.Single(b => b.Use == behaviour).Heavy;
        Assert.True(Heavy("enemy/brute", "behaviour/sweep"));
        Assert.True(Heavy("enemy/lunger", "behaviour/lunge"));
        Assert.True(Heavy("enemy/sniper-drone", "behaviour/sniper"));
        Assert.False(Heavy("enemy/guard", "behaviour/burst-fire"));
        Assert.False(Heavy("enemy/sentry", "behaviour/spread-fire"));
    }

    [Theory]
    [InlineData("{\"use\":\"behaviour/sweep\",\"heavy\":true,\"params\":{\"windupTicks\":40,\"damage\":5,\"kind\":\"hit\",\"recoveryTicks\":12}}", "punish window")]
    [InlineData("{\"use\":\"behaviour/chase\",\"heavy\":true}", "can't be heavy")]
    [InlineData("{\"use\":\"behaviour/chase\",\"tokensPerTarget\":2}", "no attack to hold a token")]
    [InlineData("{\"use\":\"behaviour/sweep\",\"tokensPerTarget\":0,\"params\":{\"windupTicks\":40,\"damage\":5,\"kind\":\"hit\"}}", "must be >= 1")]
    public void AttackData_Lint(string behaviour, string message)
    {
        LoadResult r = Load(new() { ["enemies/bad.json"] = TempContent.Enemy("bad", extra: $",\"behaviours\":[{behaviour}]") });
        Assert.False(r.Ok);
        Assert.Contains(message, r.Report.ToString());
    }

    // ---------------------------------------------------------------- G23 attack tokens

    [Fact]
    public void Lungers_NeverHoldMoreThanTwoTokensOnOnePlayer()
    {
        var w = new World(TestContent.Base, new WorldSetup { PlayerCount = 1, PlayerWeapons = ["weapon/cattle-prod"], Arena = "arena/cellblock-a" });
        w.SetGodMode(0, true);
        (float px, float py) = w.Position(0);
        for (int i = 0; i < 6; i++)
        {
            float a = i * MathF.Tau / 6f;
            w.SpawnEnemy("enemy/lunger", px + MathF.Cos(a) * 4f, py + MathF.Sin(a) * 4f);
        }
        int most = 0;
        for (int t = 0; t < 6 * SimConstants.TickRate; t++)
        {
            w.Step(Idle);
            int live = 0;
            foreach (TelegraphState tg in w.Telegraphs)
                if (tg.EnemyId >= 0) live++;
            most = Math.Max(most, live);
        }
        Assert.Equal(2, most); // they do attack, but at most 2 at once (tokensPerTarget 2)
    }

    // ---------------------------------------------------------------- G23 per-type caps

    private static Dictionary<string, string> CapPack(string extraSpawns = "", string capA = "[2,2,2,2]") => new()
    {
        ["weapons/w.json"] = TempContent.Weapon("w", damage: 0.01f),
        ["enemies/a.json"] = TempContent.Enemy("a", extra: $",\"threatCost\":1,\"maxAlive\":{capA}"),
        ["enemies/b.json"] = TempContent.Enemy("b", extra: ",\"threatCost\":1"),
        ["registries/wave-types.json"] = WaveTypes,
        ["waves/mix.json"] = SurviveWave("mix", 20f, "\"enemy/a\",\"enemy/b\"", extraSpawns,
            "\"threat\":30,\"seconds\":5,\"curve\":[0,1],\"maxAlive\":[100,100,100,100],\"eliteChance\":0"),
    };

    private static (int MostA, int Total) RunCapWave(ContentSet content)
    {
        var w = new World(content, new WorldSetup { PlayerCount = 1, PlayerWeapons = ["weapon/w"], Wave = "wave/mix" });
        w.SetGodMode(0, true);
        int mostA = 0, def = content.EnemyList.ToList().FindIndex(e => e.Id == "enemy/a");
        for (int t = 0; t < 8 * SimConstants.TickRate; t++)
        {
            w.Step(Idle);
            int a = 0;
            foreach (EnemyState e in w.Enemies)
                if (e.Def == def) a++;
            foreach (SpawnMarker m in w.SpawnMarkers)
                if (m.Enemy == def) a++;
            mostA = Math.Max(mostA, a);
        }
        return (mostA, w.Enemies.Length);
    }

    [Fact]
    public void TypeCap_Holds_AndOtherTypesFillTheBudget()
    {
        LoadResult r = Load(CapPack());
        Assert.True(r.Ok, r.Report.ToString());
        (int mostA, int total) = RunCapWave(r.Content!);
        Assert.Equal(2, mostA);
        Assert.True(total >= 28, $"only {total} spawned: capped purchases should re-pick enemy/b");
    }

    [Fact]
    public void Wave_MayLowerATypeCap_NeverRaiseIt()
    {
        LoadResult lower = Load(CapPack(",\"maxAliveByType\":{\"enemy/a\":[1,1,1,1]}"));
        Assert.True(lower.Ok, lower.Report.ToString());
        Assert.Equal(1, RunCapWave(lower.Content!).MostA);

        LoadResult raise = Load(CapPack(",\"maxAliveByType\":{\"enemy/a\":[5,5,5,5]}"));
        Assert.False(raise.Ok);
        Assert.Contains("only lower", raise.Report.ToString());
    }

    [Fact]
    public void EnemyMaxAlive_NeedsFourValues()
    {
        LoadResult r = Load(CapPack(capA: "[2,2]"));
        Assert.False(r.Ok);
        Assert.Contains("maxAlive", r.Report.ToString());
    }
}
