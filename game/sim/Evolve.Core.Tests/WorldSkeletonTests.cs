using Evolve.Core.Simulation;

namespace Evolve.Core.Tests;

public class WorldSkeletonTests
{
    [Fact]
    public void HardCodedInput_MovesPlayerOne_AndLeavesOthersStill()
    {
        var world = new World(playerCount: 4);
        var commands = new PlayerCommand[SimConstants.MaxPlayers];

        for (int t = 0; t < SimConstants.TickRate; t++) // 1 second walking right
        {
            SkeletonInput.Fill(world.Tick, commands);
            world.Step(commands);
        }

        Assert.True(world.Position(0).X > 5.9f, $"P1 should have moved ~6 units, got {world.Position(0).X}");
        for (int p = 1; p < SimConstants.MaxPlayers; p++) Assert.Equal((0f, 0f), world.Position(p));
    }

    [Fact]
    public void SameInput_GivesSameHash()
    {
        Assert.Equal(Run(600), Run(600));

        static ulong Run(int ticks)
        {
            var world = new World(2);
            var commands = new PlayerCommand[SimConstants.MaxPlayers];
            for (int t = 0; t < ticks; t++)
            {
                SkeletonInput.Fill(world.Tick, commands);
                world.Step(commands);
            }
            return world.ComputeHash();
        }
    }

    [Fact]
    public void World_HasFourSlots_EvenSolo()
    {
        var world = new World(1);
        Assert.True(world.IsActive(0));
        for (int p = 1; p < SimConstants.MaxPlayers; p++) Assert.False(world.IsActive(p));
        Assert.Throws<ArgumentException>(() => world.Step(new PlayerCommand[1]));
    }
}
