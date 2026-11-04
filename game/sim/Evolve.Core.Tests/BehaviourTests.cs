using Evolve.Core.Content;
using Evolve.Core.Effects;
using Evolve.Core.Replay;
using Evolve.Core.Simulation;

namespace Evolve.Core.Tests;

/// <summary>M1 Issue 7: enemy behaviour plug-ins, telegraphs with the 24-tick floor, and the Lunger.</summary>
public class BehaviourTests
{
    private static readonly PlayerCommand[] Idle = new PlayerCommand[SimConstants.MaxPlayers];

    private static string Lunger(int windup = 36, string extra = "", float contact = 0f) =>
        "{\"id\":\"enemy/lunger\",\"display\":\"l\",\"stats\":{\"hp\":100000,\"radius\":0.45,\"moveSpeed\":3.5,\"contactDamage\":" + contact + "}," +
        "\"behaviours\":[{\"use\":\"behaviour/chase\"},{\"use\":\"behaviour/lunge\",\"params\":{\"windupTicks\":" + windup +
        ",\"damage\":12" + extra + "}}]}";

    private static LoadResult LoadWith(string lungerJson)
    {
        using var temp = new TempContent();
        temp.Pack("base", new()
        {
            ["enemies/lunger.json"] = lungerJson,
            ["weapons/none.json"] = TempContent.Weapon("none", range: 0.1f),
            ["registries/statuses.json"] = File.ReadAllText(Path.Combine(TestContent.ContentRoot, "base", "registries", "statuses.json")),
        });
        return temp.Load();
    }

    private static ContentSet Load(string? lungerJson = null)
    {
        LoadResult r = LoadWith(lungerJson ?? Lunger(extra: ",\"kind\":\"hit\""));
        Assert.True(r.Ok, r.Report.ToString());
        return r.Content!;
    }

    private static World Make(ContentSet c, ulong seed = 1, params EnemySpawn[] enemies) =>
        new(c, new WorldSetup { PlayerCount = 1, PlayerWeapons = ["weapon/none"], Enemies = enemies, Seed = seed });

    [Fact]
    public void WindupUnderTheFloor_FailsValidation()
    {
        LoadResult r = LoadWith(Lunger(windup: 20, extra: ",\"kind\":\"hit\""));
        Assert.False(r.Ok);
        Assert.Contains(r.Report.Errors, e => e.Message.Contains("telegraph floor"));
    }

    [Fact]
    public void AttackWithoutADamageKind_FailsValidation()
    {
        LoadResult r = LoadWith(Lunger());
        Assert.False(r.Ok);
        Assert.Contains(r.Report.Errors, e => e.Message.Contains("kind"));
    }

    [Fact]
    public void UnknownBehaviour_IsReported()
    {
        LoadResult r = LoadWith("{\"id\":\"enemy/lunger\",\"display\":\"l\",\"stats\":{\"hp\":1,\"radius\":0.4},\"behaviours\":[{\"use\":\"behaviour/teleport\"}]}");
        Assert.False(r.Ok);
        Assert.Contains(r.Report.Errors, e => e.Message.Contains("unknown behaviour"));
    }

    [Theory]
    [InlineData(1UL)]
    [InlineData(2UL)]
    [InlineData(3UL)]
    [InlineData(4UL)]
    public void EveryAttack_ShowsItsTelegraphAtLeast24TicksBeforeDamage(ulong seed)
    {
        ContentSet c = Load();
        World w = Make(c, seed, [.. Scenes.DemoScenes.Ring("enemy/lunger", 5, 9f)]);
        var telegraphStart = new Dictionary<int, List<int>>();
        int hits = 0;
        var commands = new PlayerCommand[SimConstants.MaxPlayers];
        for (int t = 0; t < 20 * SimConstants.TickRate && !w.IsOut(0); t++)
        {
            commands[0] = new PlayerCommand(MathF.Sin(t * 0.05f), MathF.Cos(t * 0.031f), 0f, 0f, 0u);
            w.Step(commands);
            foreach (SimEvent e in w.Events)
            {
                if (e.Type == SimEventType.Telegraph) telegraphStart.GetValueOrDefault(e.EntityId, telegraphStart[e.EntityId] = []).Add(w.Tick);
                if (e.Type == SimEventType.PlayerHurt && e.Amount > 0f)
                {
                    hits++;
                    Assert.True(telegraphStart.TryGetValue(e.EntityId, out List<int>? starts) && starts.Any(s => w.Tick - s >= 24),
                        $"enemy#{e.EntityId} hurt the player at tick {w.Tick} without a telegraph shown 24+ ticks earlier");
                }
            }
        }
        Assert.True(hits > 0, "the lungers should land some hits");
    }

    [Fact]
    public void Lunger_DashesAlongExactlyTheTelegraphedLine()
    {
        ContentSet c = Load();
        World w = Make(c, 1, new EnemySpawn("enemy/lunger", 5f, 0f));
        TelegraphState? line = null;
        var path = new List<(float X, float Y)>();
        for (int t = 0; t < 200; t++)
        {
            w.Step(Idle);
            if (line == null && w.Telegraphs.Length > 0) line = w.Telegraphs[0];
            if (line != null && w.Tick >= line.Value.ImpactTick && w.Telegraphs.Length > 0) path.Add((w.Enemies[0].X, w.Enemies[0].Y));
        }
        Assert.NotNull(line);
        TelegraphState l = line!.Value;
        Assert.Equal(TelegraphShape.Line, l.Shape);
        Assert.Equal(36, l.ImpactTick - l.StartTick);
        Assert.NotEmpty(path);
        foreach ((float x, float y) in path)
        {
            float dx = x - l.X, dy = y - l.Y;
            float along = dx * l.DirX + dy * l.DirY, across = -dx * l.DirY + dy * l.DirX;
            Assert.InRange(along, -0.01f, l.Length + 0.01f);
            Assert.InRange(MathF.Abs(across), 0f, l.Width / 2f + 0.05f);
        }
    }

    [Fact]
    public void SidesteppingTheLine_AvoidsTheHit()
    {
        ContentSet c = Load();
        World w = Make(c, 1, new EnemySpawn("enemy/lunger", 5f, 0f));
        var commands = new PlayerCommand[SimConstants.MaxPlayers];
        float hurt = 0f;
        for (int t = 0; t < 120; t++)
        {
            // Step up out of the 0.9 u line as soon as it appears; the 36 ticks are plenty at walking speed.
            commands[0] = w.Telegraphs.Length > 0 ? new PlayerCommand(0f, 1f, 0f, 0f, 0u) : default;
            w.Step(commands);
            hurt += w.Events.Where(e => e.Type == SimEventType.PlayerHurt).Sum(e => e.Amount);
        }
        Assert.Equal(0f, hurt);
    }

    [Fact]
    public void Freezing_CancelsTheAttack()
    {
        ContentSet c = Load();
        World w = Make(c, 1, new EnemySpawn("enemy/lunger", 5f, 0f));
        for (int t = 0; t < 200 && w.Telegraphs.Length == 0; t++) w.Step(Idle);
        Assert.Single(w.Telegraphs.ToArray());
        w.ApplyStatus(w.Enemies[0].Id, "status/chill", owner: 0, stacks: 5);
        w.Step(Idle);
        Assert.Empty(w.Telegraphs.ToArray());
        float hurt = 0f;
        for (int t = 0; t < 60; t++)
        {
            w.Step(Idle);
            hurt += w.Events.Where(e => e.Type == SimEventType.PlayerHurt).Sum(e => e.Amount);
        }
        Assert.Equal(0f, hurt);
    }

    [Fact]
    public void Lunges_Replay()
    {
        var s = new RunSession(TestContent.Base, new WorldSetup
        {
            PlayerCount = 1,
            PlayerWeapons = ["weapon/security-smg"],
            Enemies = [.. Scenes.DemoScenes.Ring("enemy/lunger", 6, 8f)],
            Seed = 9,
        });
        var commands = new PlayerCommand[SimConstants.MaxPlayers];
        for (int t = 0; t < 900; t++)
        {
            commands[0] = new PlayerCommand(MathF.Sin(t * 0.04f), 0f, 0f, 0f, 0u);
            s.Step(commands);
        }
        ReplayVerifyResult v = ReplayVerifier.Verify(TestContent.Base, s.BuildReplay());
        Assert.True(v.Ok, v.ToString());
    }

    [Fact]
    public void NoBehaviours_MeansChase()
    {
        var w = new World(TestContent.Base, new WorldSetup { PlayerCount = 1, PlayerWeapons = ["weapon/security-smg"] });
        using var temp = new TempContent();
        temp.Pack("base", new()
        {
            ["enemies/walker.json"] = TempContent.Enemy("walker", hp: 1000).Replace("\"radius\":0.4", "\"radius\":0.4,\"moveSpeed\":3"),
            ["weapons/none.json"] = TempContent.Weapon("none", range: 0.1f),
        });
        LoadResult r = temp.Load();
        Assert.True(r.Ok, r.Report.ToString());
        World plain = new(r.Content!, new WorldSetup { PlayerCount = 1, PlayerWeapons = ["weapon/none"], Enemies = [new EnemySpawn("enemy/walker", 10f, 0f)] });
        for (int t = 0; t < 60; t++) plain.Step(Idle);
        Assert.True(plain.Enemies[0].X < 9f);
        Assert.NotNull(w);
    }
}
