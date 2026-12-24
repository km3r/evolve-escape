using System.Text.Json;
using Evolve.Core.Replay;
using Evolve.Core.Runs;
using Evolve.Core.Simulation;
using Xunit;

namespace Evolve.Core.Tests;

/// <summary>The playtest menu's scenarios: every console line of a launch works for the players who are there.</summary>
public class PlaytestScenarioTests
{
    [Fact]
    public void Every_launch_line_works()
    {
        using JsonDocument doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(TestContent.ContentRoot, "base", "presentation", "playtest.json")));
        var bad = new List<string>();
        foreach (JsonElement s in doc.RootElement.GetProperty("scenarios").EnumerateArray())
        {
            JsonElement launch = s.GetProperty("launch");
            if (!launch.TryGetProperty("console", out JsonElement lines)) continue;
            string run = launch.TryGetProperty("run", out JsonElement r) ? r.GetString()! : "run/biome-1";
            var session = new RunSession(TestContent.Base, new WorldSetup { PlayerCount = 4, PlayerWeapons = ["weapon/security-smg", "weapon/security-smg", "weapon/security-smg", "weapon/security-smg"], Run = run, Seed = 1 });
            foreach (JsonElement line in lines.EnumerateArray())
                if (session.Console(line.GetString()!) is { Ok: false } result) bad.Add($"{s.GetProperty("id").GetString()}: '{line.GetString()}' {result}");
        }
        Assert.True(bad.Count == 0, string.Join("\n", bad));
    }
}
