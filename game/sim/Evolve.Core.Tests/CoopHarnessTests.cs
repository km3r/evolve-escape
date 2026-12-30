using Evolve.Core.Bots;
using Evolve.Core.Runs;

namespace Evolve.Core.Tests;

/// <summary>
/// M5 Issue 1: the co-op bot harness. Seeded 1–4P runs of the Biome 1 run with human-strength bots play to the end and
/// report downs, revives, charges spent and wipes. Marker revives (Issue 2) add 2P+ revives to the same counters.
/// </summary>
public class CoopHarnessTests
{
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    public void SeededRun_Finishes_AndReportsDownsRevivesAndWipes(int players)
    {
        BotRunSummary s = BotRunner.Run(TestContent.Base, new BotRunOptions
        {
            Seeds = 3, FirstSeed = 3, Players = players, Run = "run/biome-1", Profile = BotProfile.Novice, Difficulty = "difficulty/hard", BudgetMsPerTick = TestBudget.Ms,
        });
        Assert.Equal(3, s.Runs.Count);
        Assert.True(s.Runs.Sum(r => r.Deaths) > 0, "novice bots go down at least once"); // over three seeds: one run may be lucky
        Assert.All(s.Runs, r =>
        {
            Assert.Null(r.Error);
            Assert.Contains(r.Outcome, new[] { "success", "failed" }); // the run reached its end, never the safety stop
            Assert.Equal(r.Deaths, r.DownsBySlot.Split('/').Sum(int.Parse));
            Assert.Equal(players, r.DownsBySlot.Split('/').Length);
            Assert.True(r.Revives <= r.Deaths);
            Assert.Equal(r.Revives, r.ChargesSpent); // every mid-wave return spends one team charge
            Assert.True(!r.Wiped || r.Outcome == "failed");
        });
        string md = s.ToMarkdown();
        Assert.Contains("| Revives |", md);
        Assert.Contains("wipes", md);
    }

    [Fact]
    public void FourPlayers_BotsReviveEachOther_AndEveryReviveSpendsACharge()
    {
        // M5 Issue 2 harness check (QA H2): 2P+ bots walk to markers and channel them. A sweep of seeds, so one run's
        // luck (a wipe before anyone is revived) never decides it.
        BotRunSummary s = BotRunner.Run(TestContent.Base, new BotRunOptions
        {
            Seeds = 4, FirstSeed = 3, Players = 4, Run = "run/biome-1", Profile = BotProfile.Novice, BudgetMsPerTick = TestBudget.Ms,
        });
        Assert.True(s.Runs.Sum(r => r.Revives) > 0, $"downs {s.Runs.Sum(r => r.Deaths)}, revives 0");
        Assert.All(s.Runs, r => Assert.Equal(r.Revives, r.ChargesSpent));
    }

    [Fact]
    public void Solo_SecondWind_IsCountedAsARevive()
    {
        BotRunSummary s = BotRunner.Run(TestContent.Base, new BotRunOptions
        {
            Seeds = 4, Players = 1, Run = "run/biome-1", Profile = BotProfile.Novice, BudgetMsPerTick = TestBudget.Ms,
        });
        // One starting charge, used by the second wind; a run that never went down keeps it.
        Assert.All(s.Runs, r => Assert.Equal(1, r.Revives + r.ChargesLeft));
        Assert.Contains(s.Runs, r => r.Revives == 1);
    }
}
