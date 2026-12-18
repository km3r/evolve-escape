using Evolve.Core.Content;
using Evolve.Core.Encounters.Patterns;
using Evolve.Core.Runs;

namespace Evolve.Core.Tests;

/// <summary>N1 Issue 9 (ADR-0004 "Lockdown AI port bar"): the pattern Lockdown AI (attacks + director) against the legacy C# one.</summary>
public class LockdownPortTests
{
    [Fact]
    public void ThePatternLockdown_IsPatterned_WithADirector()
    {
        ContentSet c = TestContent.LockdownPattern;
        CompiledPattern p = c.EnemyPattern(c.EnemyIndex("enemy/lockdown-core"))!;
        Assert.Equal(["deploy", "live-floor", "purge", "sweep-laser"], p.AttackNames);
        Assert.Equal(4, p.Phases.Length);
        Assert.Equal(["piece/feature-deck", "piece/revive-path-doors", "piece/terminal-sync", "piece/occupied-sector-spawns"], p.Director.Select(d => d.Piece.Id));
        Assert.Equal(0, p.InterruptGapFrames);
    }

    /// <summary>The bar's strongest form: the same seeds give the same clears, kills and kill time, tick for tick.</summary>
    [Theory]
    [InlineData(1, true)]
    [InlineData(2, true)]
    [InlineData(3, true)]
    [InlineData(4, true)]
    [InlineData(1, false)]
    [InlineData(4, false)]
    public void ThePatternLockdown_PlaysTheSameFights_AsTheLegacyOne(int players, bool god)
    {
        var o = new BotRunOptions { Seeds = 3, Players = players, Wave = "wave/lockdown-ai", God = god, Jobs = 3, BudgetMsPerTick = 50,
                                    Profile = god ? Bots.BotProfile.Perfect : Bots.BotProfile.HumanNormal };
        BotRunSummary legacy = BotRunner.Run(TestContent.Base, o), pattern = BotRunner.Run(TestContent.LockdownPattern, o);
        for (int i = 0; i < o.Seeds; i++)
        {
            Assert.Equal(legacy.Runs[i].Outcome, pattern.Runs[i].Outcome);
            Assert.Equal(legacy.Runs[i].GameSeconds, pattern.Runs[i].GameSeconds);
            Assert.Equal(legacy.Runs[i].Kills, pattern.Runs[i].Kills);
            Assert.Equal(legacy.Runs[i].BossPhaseSeconds, pattern.Runs[i].BossPhaseSeconds);
        }
    }
}
