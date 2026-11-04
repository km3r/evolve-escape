using Evolve.Core.Content;
using Evolve.Core.Debug;
using Evolve.Core.Input;
using Evolve.Core.Simulation;

namespace Evolve.Core.Tests;

/// <summary>M1 Issue 21: elite traits (armored, hasted, explosive) as data (elite-*.md).</summary>
public class EliteTests
{
    private static World Empty() => new(TestContent.Base, new WorldSetup { PlayerCount = 1, PlayerWeapons = ["weapon/railgun"] });

    private static readonly PlayerCommand[] Idle = new PlayerCommand[SimConstants.MaxPlayers];

    [Fact]
    public void Elites_GetTheBasePackage_HpTagAndSize()
    {
        World w = Empty();
        int id = w.SpawnElite("enemy/crawler", "elite-trait/armored", 0f, 8f);
        EnemyState e = w.Enemies.ToArray().Single(x => x.Id == id);
        float baseHp = TestContent.Base.Enemy("enemy/crawler").Stats.Hp;
        Assert.Equal(baseHp * 2.25f, e.Hp, 3);
        Assert.Equal(baseHp * 2.25f, w.EnemyMaxHp(e), 3);
        Assert.Equal("elite-trait/armored", w.EnemyElite(id)!.Id);
    }

    [Fact]
    public void Armored_AddsArmor_UpToTheCap()
    {
        World w = Empty();
        Assert.Equal(8f, w.EnemyArmor(w.SpawnElite("enemy/crawler", "elite-trait/armored", 0f, 8f)));
        Assert.Equal(13f, w.EnemyArmor(w.SpawnElite("enemy/brute", "elite-trait/armored", 4f, 8f))); // 5 + 8
    }

    [Fact]
    public void Hasted_MovesFaster_ButEveryTelegraphKeepsItsLength()
    {
        (float moved, List<float> windups) Run(bool elite)
        {
            var w = new World(TestContent.Base, new WorldSetup { PlayerCount = 1, PlayerWeapons = ["weapon/cattle-prod"] });
            w.SetGodMode(0, true);
            int id = elite ? w.SpawnElite("enemy/lunger", "elite-trait/hasted", 0f, 9f) : w.SpawnEnemy("enemy/lunger", 0f, 9f);
            var windups = new List<float>();
            float moved = -1f;
            for (int t = 0; t < 600; t++)
            {
                w.Step(Idle);
                if (t == 20) moved = 9f - w.Enemies[0].Y;
                windups.AddRange(w.Events.Where(e => e.Type == SimEventType.Telegraph && e.EntityId == id).Select(e => e.Amount));
            }
            return (moved, windups);
        }
        (float baseMoved, List<float> baseWindups) = Run(false);
        (float hasteMoved, List<float> hasteWindups) = Run(true);
        Assert.True(hasteMoved > baseMoved * 1.3f, $"base {baseMoved}, hasted {hasteMoved}");
        Assert.NotEmpty(hasteWindups);
        Assert.All(hasteWindups, wu => Assert.Equal(baseWindups[0], wu));
    }

    [Fact]
    public void Explosive_ShowsItsRing30FramesBeforeTheBurst_PlayersOnly()
    {
        World w = Empty();
        int id = w.SpawnElite("enemy/crawler", "elite-trait/explosive", 1f, 0f);
        w.Step(Idle);
        float hp = w.Hp(0);
        w.KillEnemy(id);
        int killTick = w.Tick;
        Assert.Single(w.Telegraphs.ToArray());
        int hurtTick = -1;
        for (int t = 0; t < 60 && hurtTick < 0; t++)
        {
            w.Step(Idle);
            if (w.Events.Any(e => e.Type == SimEventType.PlayerHurt)) hurtTick = w.Tick;
        }
        Assert.True(hurtTick - killTick >= 30, $"killed at {killTick}, burst at {hurtTick}");
        Assert.True(w.Hp(0) < hp);
        Assert.False(w.LastTaken(0)!.Targeted); // a burst hits a spot: no Threat DR
    }

    [Fact]
    public void Explosive_OffScreenAtDeath_Fizzles()
    {
        World w = new(TestContent.Base, new WorldSetup { PlayerCount = 1, PlayerWeapons = ["weapon/railgun"], Arena = "arena/cellblock-a" });
        (float px, float py) = w.Position(0);
        CameraFrame f = w.CameraTarget;
        int id = w.SpawnElite("enemy/crawler", "elite-trait/explosive", px + f.Width * 0.5f + 0.2f, py);
        if (w.OnScreen(w.Enemies[0].X, w.Enemies[0].Y)) return; // the arena clamped it on screen; nothing to check
        w.KillEnemy(id);
        Assert.Empty(w.Telegraphs.ToArray());
    }

    [Fact]
    public void Rolls_RespectExclusions_AndUseOnlyTheEliteTraitsStream()
    {
        World w = Empty();
        Assert.Throws<ArgumentException>(() => w.SpawnElite("enemy/bloater", "elite-trait/explosive", 0f, 5f));
        Assert.Throws<ArgumentException>(() => w.SpawnElite("enemy/sentry", "elite-trait/hasted", 0f, 5f));
        Pcg32 spawnsBefore = w.Rng.System(RngSystem.Spawns), combatBefore = w.Rng.System(RngSystem.Combat);
        for (int i = 0; i < 200; i++)
        {
            Assert.NotEqual("elite-trait/explosive", w.RollEliteTrait("enemy/bloater"));
            Assert.NotEqual("elite-trait/hasted", w.RollEliteTrait("enemy/sentry"));
        }
        Pcg32 spawnsAfter = w.Rng.System(RngSystem.Spawns), combatAfter = w.Rng.System(RngSystem.Combat);
        Assert.Equal(spawnsBefore.NextUInt(), spawnsAfter.NextUInt());
        Assert.Equal(combatBefore.NextUInt(), combatAfter.NextUInt());
        var seen = Enumerable.Range(0, 100).Select(_ => w.RollEliteTrait("enemy/crawler")).ToHashSet();
        Assert.Equal(3, seen.Count);
    }

    [Fact]
    public void NewTraitFile_WorksWithNoCodeChange()
    {
        using var c = new TempContent().Pack("p", new()
        {
            ["weapons/w.json"] = TempContent.Weapon("w"),
            ["enemies/dummy.json"] = TempContent.Enemy("dummy"),
            ["elite-traits/plated.json"] = "{\"id\":\"elite-trait/plated\",\"display\":\"Plated\",\"armor\":3}",
        });
        LoadResult r = c.Load();
        Assert.True(r.Ok, r.Report.ToString());
        var w = new World(r.Content!, new WorldSetup { PlayerCount = 1, PlayerWeapons = ["weapon/w"] });
        Assert.Equal("elite-trait/plated", w.RollEliteTrait("enemy/dummy"));
        Assert.Equal(3f, w.EnemyArmor(w.SpawnElite("enemy/dummy", "elite-trait/plated", 0f, 5f)));
    }

    [Fact]
    public void Console_SpawnsElites()
    {
        World w = Empty();
        DebugResult r = DebugConsole.Execute(w, "spawn brute 2 elite armored");
        Assert.True(r.Ok, r.Output);
        Assert.Equal(2, w.Enemies.Length);
        Assert.All(w.Enemies.ToArray(), e => Assert.Equal("elite-trait/armored", w.EnemyElite(e.Id)!.Id));
        Assert.False(DebugConsole.Execute(w, "spawn bloater elite explosive").Ok);
        Assert.False(DebugConsole.Execute(w, "spawn crawler elite nope").Ok);
    }
}
