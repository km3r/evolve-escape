using Evolve.Core.Content;
using Evolve.Core.Replay;
using Evolve.Core.Runs;
using Evolve.Core.Simulation;

namespace Evolve.Core.Tests;

/// <summary>M3 Issue 2: runs made of biomes, a biome a sequence of slots (fixed waves or choices).</summary>
public class BiomeRunTests
{
    private static readonly PlayerCommand[] Idle = new PlayerCommand[SimConstants.MaxPlayers];

    private static RunSession Biome1(int players = 1) =>
        new(TestContent.Base, new WorldSetup { PlayerCount = players, Run = "run/biome-1", Seed = 5,
                                               PlayerWeapons = Enumerable.Repeat("weapon/security-smg", players).ToArray() });

    [Fact]
    public void Biome1_PlaysEverySlotInOrder_WithABreakAfterEachFight_ThenWins()
    {
        RunSession s = Biome1();
        RunView start = s.World.Run!.Value;
        Assert.Equal(7, start.WaveCount);
        Assert.Equal("biome/containment", start.BiomeId);
        Assert.Equal("arena/cellblock-a", s.World.Arena.Id);
        var roles = new List<string?>();
        for (int slot = 0; slot < 7; slot++)
        {
            RunView rv = s.World.Run!.Value;
            Assert.Equal(slot, rv.WaveIndex);
            Assert.Equal(slot, rv.SlotInBiome);
            Assert.Equal(7, rv.BiomeSlots);
            roles.Add(rv.Role);
            Assert.True(s.Console("wave win").Ok);
            if (slot < 6)
            {
                Assert.True(s.World.InBreak);
                Assert.True(s.Act(new BreakCommand(0, "action/ready")).Ok);
                s.Step(Idle);
            }
        }
        Assert.Equal(RunPhase.Won, s.World.Run!.Value.Phase);
        Assert.Equal([null, null, null, "slot-role/mini-boss", null, null, "slot-role/boss"], roles);
    }

    [Fact]
    public void ChoiceSlots_PlayTheirDefaultBranch_UntilAVotePicksOne()
    {
        World w = Biome1().World;
        Assert.True(w.SlotAt(2).IsChoice);
        Assert.Equal(0, w.ChosenBranch(2));
        Assert.Equal(w.SlotAt(2).Branches[0].Wave, w.WaveIdAt(2));
        Assert.False(w.SlotAt(3).IsChoice);
    }

    [Fact]
    public void FlatRuns_StillWork_AsOneSlotPerWave()
    {
        var s = new RunSession(TestContent.Base, new WorldSetup { PlayerCount = 1, Run = "run/test-3", PlayerWeapons = ["weapon/security-smg"] });
        RunView rv = s.World.Run!.Value;
        Assert.Equal(3, rv.WaveCount);
        Assert.Null(rv.BiomeId);
        Assert.Equal(3, TestContent.Base.RunSlotCount("run/test-3"));
        Assert.Equal(7, TestContent.Base.RunSlotCount("run/biome-1"));
    }

    [Fact]
    public void BiomeRun_ReplaysBitForBit()
    {
        RunSession s = Biome1();
        var commands = new PlayerCommand[SimConstants.MaxPlayers];
        for (int t = 0; t < 400; t++)
        {
            Bots.BotBreak.Act(s);
            Bots.BotInput.Fill(s.World, commands);
            s.Step(commands);
            if (t == 200) s.Console("wave win");
        }
        ReplayVerifyResult v = ReplayVerifier.Verify(TestContent.Base, s.BuildReplay());
        Assert.True(v.Ok, v.ToString());
    }

    [Theory]
    [InlineData("{\"id\":\"biome/b\",\"display\":\"b\",\"slots\":[{\"wave\":\"wave/nope\"}]}", "unknown wave")]
    [InlineData("{\"id\":\"biome/b\",\"display\":\"b\",\"slots\":[{\"wave\":\"wave/w\",\"branches\":[{\"wave\":\"wave/w\"},{\"wave\":\"wave/w\"}]}]}", "one, not both")]
    [InlineData("{\"id\":\"biome/b\",\"display\":\"b\",\"slots\":[]}", "at least one slot")]
    public void InvalidBiomes_AreListed(string biome, string expected)
    {
        using var c = new TempContent().Pack("p", new()
        {
            ["weapons/w.json"] = TempContent.Weapon("w"),
            ["enemies/dummy.json"] = TempContent.Enemy("dummy"),
            ["registries/wave-types.json"] = File.ReadAllText(Path.Combine(TestContent.ContentRoot, "base", "registries", "wave-types.json")),
            ["waves/w.json"] = "{\"id\":\"wave/w\",\"display\":\"w\",\"type\":\"wave-type/survive\",\"params\":{\"seconds\":1},"
                + "\"spawns\":{\"pool\":[\"enemy/dummy\"],\"budget\":{\"threat\":1,\"seconds\":1,\"curve\":[0,1]}}}",
            ["biomes/b.json"] = biome,
            ["runs/r.json"] = "{\"id\":\"run/r\",\"display\":\"r\",\"biomes\":[\"biome/b\"]}",
        });
        LoadResult r = c.Load();
        Assert.False(r.Ok);
        Assert.Contains(expected, r.Report.ToString());
    }

    [Fact]
    public void ARunWithBothWavesAndBiomes_IsRejected()
    {
        using var c = new TempContent().Pack("p", new()
        {
            ["weapons/w.json"] = TempContent.Weapon("w"),
            ["enemies/dummy.json"] = TempContent.Enemy("dummy"),
            ["registries/wave-types.json"] = File.ReadAllText(Path.Combine(TestContent.ContentRoot, "base", "registries", "wave-types.json")),
            ["waves/w.json"] = "{\"id\":\"wave/w\",\"display\":\"w\",\"type\":\"wave-type/survive\",\"params\":{\"seconds\":1},"
                + "\"spawns\":{\"pool\":[\"enemy/dummy\"],\"budget\":{\"threat\":1,\"seconds\":1,\"curve\":[0,1]}}}",
            ["biomes/b.json"] = "{\"id\":\"biome/b\",\"display\":\"b\",\"slots\":[{\"wave\":\"wave/w\"}]}",
            ["runs/r.json"] = "{\"id\":\"run/r\",\"display\":\"r\",\"waves\":[\"wave/w\"],\"biomes\":[\"biome/b\"]}",
        });
        LoadResult r = c.Load();
        Assert.False(r.Ok);
        Assert.Contains("either waves or biomes", r.Report.ToString());
    }
}
