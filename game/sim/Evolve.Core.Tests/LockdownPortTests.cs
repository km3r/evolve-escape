using System.Text.Json;
using Evolve.Core.Bots;
using Evolve.Core.Content;
using Evolve.Core.Encounters.Patterns;
using Evolve.Core.Runs;

namespace Evolve.Core.Tests;

/// <summary>
/// N1 Issue 9 (ADR-0004 "Lockdown AI port bar"): both bosses are patterns now, and they still play the frozen legacy baselines
/// (<c>game/fixtures/m6/boss-baseline-*.jsonl</c>, recorded from the deleted C# code) seed for seed.
/// </summary>
public class LockdownPortTests
{
    [Fact]
    public void TheLockdownAI_IsAPattern_WithADirector()
    {
        ContentSet c = TestContent.Base;
        CompiledPattern p = c.EnemyPattern(c.EnemyIndex("enemy/lockdown-core"))!;
        Assert.Equal(["deploy", "diagonal", "live-floor", "purge", "sweep-laser"], p.AttackNames);
        Assert.Equal(4, p.Phases.Length);
        Assert.Equal(["piece/feature-deck", "piece/revive-path-doors", "piece/terminal-sync", "piece/occupied-sector-spawns"], p.Director.Select(d => d.Piece.Id));
        Assert.Equal(0, p.InterruptGapFrames);
        Assert.Empty(c.EnemyBehaviours(c.EnemyIndex("enemy/lockdown-core")));
        Assert.Equal("objective/boss", c.Wave("wave/lockdown-ai").Objective.Id);
    }

    private static string Baseline(string boss) =>
        Path.Combine(TestContent.GameDir, "fixtures", "m6", $"boss-baseline-{boss}.jsonl");

    /// <summary>The bar's strongest form, kept after the legacy code is gone: the same seeds give the same fights as the baseline.</summary>
    [Theory]
    [InlineData("lockdown-ai", 1, true)]
    [InlineData("lockdown-ai", 2, true)]
    [InlineData("lockdown-ai", 3, true)]
    [InlineData("lockdown-ai", 4, true)]
    [InlineData("lockdown-ai", 1, false)]
    [InlineData("lockdown-ai", 4, false)]
    [InlineData("warden-unit", 1, true)]
    [InlineData("warden-unit", 4, true)]
    [InlineData("warden-unit", 2, false)]
    public void TheBosses_StillPlayTheFrozenLegacyBaseline(string boss, int players, bool god)
    {
        const int seeds = 3;
        var want = File.ReadLines(Baseline(boss)).Select(l => JsonDocument.Parse(l).RootElement)
            .Where(r => r.GetProperty("target").GetString() == $"wave/{boss}" && r.GetProperty("players").GetInt32() == players
                        && r.GetProperty("god").GetBoolean() == god && r.GetProperty("seed").GetUInt64() <= seeds)
            .OrderBy(r => r.GetProperty("seed").GetUInt64()).ToArray();
        Assert.Equal(seeds, want.Length);
        var o = new BotRunOptions { Seeds = seeds, Players = players, Wave = $"wave/{boss}", God = god, Jobs = seeds, BudgetMsPerTick = TestBudget.Ms,
                                    Profile = god ? BotProfile.Perfect : BotProfile.HumanNormalV1 };
        BotRunSummary got = BotRunner.Run(TestContent.PreLadderBosses, o);
        for (int i = 0; i < seeds; i++)
        {
            Assert.Equal(want[i].GetProperty("game_s").GetDouble(), Math.Round(got.Runs[i].GameSeconds, 2));
            Assert.Equal(want[i].GetProperty("kills").GetInt32(), got.Runs[i].Kills);
            Assert.Equal(want[i].GetProperty("boss_phase_s").EnumerateArray().Select(x => x.GetDouble()).ToArray(),
                         got.Runs[i].BossPhaseSeconds.Select(x => Math.Round(x, 2)).ToArray());
        }
    }
}

/// <summary>QA 09-04: no per-boss C# class or <c>EnemyState</c> boss field is left (in the sim or the client).</summary>
public class NoPerBossCodeTests
{
    private static readonly string[] Banned =
        ["WardenBehaviour", "LockdownAiBehaviour", "LockdownAiObjective", "WardenParams", "LockdownAiParams", "LockdownAiAttackParams",
         "ShellJustClosed", "VulnBonus", ".Shelled", "IrisDef", "MechDef", "CoreSources"];

    [Fact]
    public void NoSourceFile_NamesAPerBossClass_OrABossField()
    {
        string game = TestContent.GameDir;
        var hits = new List<string>();
        foreach (string dir in new[] { Path.Combine(game, "sim", "Evolve.Core"), Path.Combine(game, "client", "src"), Path.Combine(game, "ui", "Evolve.Ui") })
            foreach (string file in Directory.GetFiles(dir, "*.cs", SearchOption.AllDirectories))
            {
                if (file.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}") || Path.GetFileName(file) == "ContentMigrations.cs") continue;
                string[] lines = File.ReadAllLines(file);
                for (int i = 0; i < lines.Length; i++)
                {
                    string code = lines[i].Split("//")[0];
                    foreach (string b in Banned)
                        if (code.Contains(b, StringComparison.Ordinal)) hits.Add($"{Path.GetFileName(file)}:{i + 1}: {b}");
                }
            }
        Assert.True(hits.Count == 0, "per-boss code left:\n" + string.Join("\n", hits));
        Assert.DoesNotContain(typeof(Simulation.EnemyState).GetFields(), f => f.Name is "Shelled" or "ShellJustClosed" or "VulnBonus" or "VulnTicks" or "DamageTaken");
    }
}
