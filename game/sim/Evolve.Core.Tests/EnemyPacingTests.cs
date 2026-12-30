using Evolve.Core.Replay;
using Evolve.Core.Runs;
using Evolve.Core.Simulation;
using Xunit;

namespace Evolve.Core.Tests;

/// <summary>Playtest 2026-12-24: fewer enemy types at once; a wave's <c>fromDifficulty</c> enemies only come on harder runs.</summary>
public class EnemyPacingTests
{
    private static HashSet<string> Seen(string wave, string? difficulty)
    {
        var idle = new PlayerCommand[SimConstants.MaxPlayers];
        var seen = new HashSet<string>();
        var s = new RunSession(TestContent.Base, new WorldSetup { PlayerCount = 4, PlayerWeapons = [.. Enumerable.Repeat("weapon/security-smg", 4)], Wave = wave, Seed = 3, Difficulty = difficulty });
        Assert.True(s.Console("god all on").Ok);
        for (int t = 0; t < 40 * SimConstants.TickRate; t++)
        {
            s.Step(idle);
            foreach (EnemyState e in s.World.Enemies.ToArray()) seen.Add(TestContent.Base.EnemyList[e.Def].Id);
        }
        return seen;
    }

    [Theory]
    [InlineData("wave/cellblock-purge", "enemy/spitter")]
    [InlineData("wave/checkpoint-hold", "enemy/brute")]
    public void An_enemy_kept_for_hard_stays_away_on_normal(string wave, string enemy)
    {
        Assert.DoesNotContain(enemy, Seen(wave, null));
        Assert.DoesNotContain(enemy, Seen(wave, "difficulty/normal"));
        Assert.Contains(enemy, Seen(wave, "difficulty/hard"));
    }
}
