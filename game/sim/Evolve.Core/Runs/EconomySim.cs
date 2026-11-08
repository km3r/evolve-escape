using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Evolve.Core.Bots;
using Evolve.Core.Content;
using Evolve.Core.Replay;
using Evolve.Core.Simulation;

namespace Evolve.Core.Runs;

/// <summary>One parameter to sweep: a path into a rules registry (<c>progression.currencyPerThreat</c>, <c>shop.inflation</c>,
/// <c>progression.rerolls.step</c>) and the values to try.</summary>
public sealed record EconomySweep(string Path, double[] Values);

public sealed record EconomyOptions
{
    public string Run { get; init; } = "run/test-3";
    public int Seeds { get; init; } = 20;
    public ulong FirstSeed { get; init; } = 1;
    public int[] Players { get; init; } = [1, 4];
    /// <summary>Bots can't die, so the numbers measure the economy, not survival.</summary>
    public bool God { get; init; } = true;
    public EconomySweep? Sweep { get; init; }
    public int MaxSecondsPerWave { get; init; } = 300;
}

/// <summary>One player at the end of one break (after that break's purchases): the run's totals so far.</summary>
public sealed record EconomyRow(string Setting, int Players, ulong Seed, int Wave, int Player, int Earned, int Spent, int Left,
                                int Level, int BestTier, bool Evolved, int Items, int Mutations, int Weapons,
                                string WaveId = "", int WaveTicks = 0, string Result = "", int RunTicks = 0);

/// <summary>
/// The economy simulator (M2 Issue 18; user request 2026-11-05): whole runs with the build-craft bots, recording the drop
/// side (currency and XP per kill, pickups, the wave-end split) against the growth side (prices, rerolls, fees, the
/// XP curve) per wave and per player, optionally sweeping one parameter. The CSV is for balance-analyst's own tools; the
/// Markdown summary is for reading.
/// </summary>
public static class EconomySim
{
    /// <summary>Run every sweep value × player count × seed. Content is reloaded per value, so data files never change.</summary>
    public static IReadOnlyList<EconomyRow> Run(string contentRoot, EconomyOptions o)
    {
        var rows = new List<EconomyRow>();
        double[] values = o.Sweep?.Values ?? [double.NaN];
        foreach (double v in values)
        {
            LoadResult load = ContentLoader.Load(contentRoot);
            if (!load.Ok) throw new InvalidOperationException("content failed to load:\n" + load.Report);
            ContentSet content = load.Content!;
            string setting = "base";
            if (o.Sweep != null)
            {
                Apply(content, o.Sweep.Path, v);
                setting = $"{o.Sweep.Path}={v.ToString(CultureInfo.InvariantCulture)}";
            }
            foreach (int players in o.Players)
                for (int i = 0; i < o.Seeds; i++)
                    rows.AddRange(RunOne(content, o, players, o.FirstSeed + (ulong)i, setting));
        }
        return rows;
    }

    /// <summary>Set one numeric field of a rules registry in memory (<c>progression.*</c> or <c>shop.*</c>, nested with dots).</summary>
    public static void Apply(ContentSet content, string path, double value)
    {
        var json = new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase, WriteIndented = false };
        string[] parts = path.Split('.');
        if (parts.Length < 2) throw new ArgumentException($"'{path}': use progression.<field> or shop.<field>");
        JsonNode node = parts[0] switch
        {
            "progression" => JsonSerializer.SerializeToNode(content.Progression, json)!,
            "shop" => JsonSerializer.SerializeToNode(content.Shop, json)!,
            _ => throw new ArgumentException($"'{parts[0]}' isn't a sweepable registry (progression, shop)"),
        };
        JsonNode target = node;
        for (int i = 1; i < parts.Length - 1; i++) target = target[parts[i]] ?? throw new ArgumentException($"'{path}': no '{parts[i]}'");
        if (target[parts[^1]] is not JsonValue) throw new ArgumentException($"'{path}' is not a number field");
        target[parts[^1]] = value;
        if (parts[0] == "progression") content.SetProgression(node.Deserialize<ProgressionRulesDef>(json)!);
        else content.SetShop(node.Deserialize<ShopRulesDef>(json)!);
    }

    private static IEnumerable<EconomyRow> RunOne(ContentSet content, EconomyOptions o, int players, ulong seed, string setting)
    {
        var session = new RunSession(content, new WorldSetup
        {
            PlayerCount = players, Run = o.Run, Seed = seed,
            PlayerLoadouts = Enumerable.Repeat(new[] { "weapon/flare-pistol", "weapon/security-smg" }, players).ToArray(),
        });
        if (o.God) session.Console("god all on");
        World w = session.World;
        w.ExplainHits = false; // nobody reads hit breakdowns in a sweep
        var rows = new List<EconomyRow>();
        var commands = new PlayerCommand[SimConstants.MaxPlayers];
        int limit = o.MaxSecondsPerWave * SimConstants.TickRate * content.RunSlotCount(o.Run);
        int recordedWave = -1;
        while (w.Tick < limit && w.Run is RunView run && run.Phase is RunPhase.Wave or RunPhase.Break)
        {
            BotBreak.Act(session);
            BotInput.Fill(w, commands);
            session.Step(commands);
            // A break just ended (the next wave started): record the wave before it, purchases included.
            if (w.Run is RunView now && now.Phase == RunPhase.Wave && now.WaveIndex > 0 && now.WaveIndex - 1 > recordedWave)
            {
                recordedWave = now.WaveIndex - 1;
                rows.AddRange(Snapshot(w, setting, players, seed, recordedWave + 1));
            }
        }
        if (w.Run is RunView end && end.Phase is RunPhase.Won or RunPhase.Lost && end.WaveIndex > recordedWave)
            rows.AddRange(Snapshot(w, setting, players, seed, end.WaveIndex + 1));
        return rows;
    }

    private static IEnumerable<EconomyRow> Snapshot(World w, string setting, int players, ulong seed, int wave)
    {
        for (int p = 0; p < players; p++)
        {
            int best = 0;
            bool evolved = false;
            for (int i = 0; i < w.WeaponCount(p); i++)
            {
                WeaponSlot s = w.WeaponAt(p, i);
                evolved |= Array.IndexOf(w.Content.WeaponList[s.Weapon].Tags, EngineTags.TierEvolved) >= 0;
                best = Math.Max(best, s.Tier);
            }
            SlotOutcome o = wave - 1 < w.SlotOutcomes.Count ? w.SlotOutcomes[wave - 1] : default;
            yield return new EconomyRow(setting, players, seed, wave, p + 1, w.CurrencyEarned(p), w.CurrencySpent(p), w.Currency(p),
                w.Level(p), best, evolved, w.Items(p).Count, w.Mutations(p).Count, w.WeaponCount(p),
                w.WaveIdAt(wave - 1), o.Ticks, o.Result.ToString(), w.RunTicks);
        }
    }

    public static string ToCsv(IEnumerable<EconomyRow> rows)
    {
        var sb = new StringBuilder("setting,players,seed,wave,player,earned,spent,left,level,best_tier,evolved,items,mutations,weapons\n");
        foreach (EconomyRow r in rows)
            sb.Append(CultureInfo.InvariantCulture, $"{r.Setting},{r.Players},{r.Seed},{r.Wave},{r.Player},{r.Earned},{r.Spent},{r.Left},{r.Level},{r.BestTier},{(r.Evolved ? 1 : 0)},{r.Items},{r.Mutations},{r.Weapons}\n");
        return sb.ToString();
    }

    /// <summary>Per setting × player count: per-wave averages (per player), then when tiers and fusion first happen.</summary>
    public static string ToMarkdown(IReadOnlyList<EconomyRow> rows, EconomyOptions o)
    {
        string F(double v) => v.ToString("0.0", CultureInfo.InvariantCulture);
        var sb = new StringBuilder();
        sb.AppendLine($"# Economy simulation: {o.Run}, {o.Seeds} seeds{(o.God ? ", god-mode bots" : "")}");
        sb.AppendLine();
        sb.AppendLine("Per player, at the end of each break (after that break's purchases). Earned = pickups + wave-end split + sales + refunds + grants.");
        foreach (var group in rows.GroupBy(r => (r.Setting, r.Players)))
        {
            sb.AppendLine();
            sb.AppendLine($"## {group.Key.Setting} · {group.Key.Players}P");
            sb.AppendLine();
            sb.AppendLine("| Wave | Earned | Spent | Left | Level | T2+ owned | Fused |");
            sb.AppendLine("|---|---|---|---|---|---|---|");
            foreach (var wave in group.GroupBy(r => r.Wave).OrderBy(x => x.Key))
            {
                var list = wave.ToList();
                sb.AppendLine(string.Create(CultureInfo.InvariantCulture,
                    $"| {wave.Key} | {F(list.Average(r => r.Earned))} | {F(list.Average(r => r.Spent))} | {F(list.Average(r => r.Left))} | {F(list.Average(r => r.Level))} | {list.Count(r => r.BestTier >= 2) * 100 / Math.Max(1, list.Count)}% | {list.Count(r => r.Evolved) * 100 / Math.Max(1, list.Count)}% |"));
            }
            // Per (seed, player): the first wave each milestone happened.
            var runs = group.GroupBy(r => (r.Seed, r.Player)).ToList();
            double? First(Func<EconomyRow, bool> hit)
            {
                var waves = runs.Select(rs => rs.Where(hit).Select(r => (double?)r.Wave).Min()).Where(x => x != null).ToList();
                return waves.Count == 0 ? null : waves.Average();
            }
            string Ms(double? v) => v is double d ? F(d) : "never";
            sb.AppendLine();
            sb.AppendLine($"First T2 weapon: wave {Ms(First(r => r.BestTier >= 2))} · first T3: wave {Ms(First(r => r.BestTier >= 3))} · first fusion: wave {Ms(First(r => r.Evolved))} · runs: {runs.Count}");
            // M3 Issue 17: time per fight (median over seeds) by the wave that played, fails at the hard limit, and the run total.
            var fights = group.Where(r => r.Player == 1 && r.WaveId.Length > 0).ToList();
            if (fights.Count == 0) continue;
            static double Median(List<double> v) { v.Sort(); return v.Count == 0 ? 0 : v.Count % 2 == 1 ? v[v.Count / 2] : (v[v.Count / 2 - 1] + v[v.Count / 2]) / 2; }
            sb.AppendLine();
            sb.AppendLine("| Slot | Wave | Played | Median s | Max s | Failed (hard limit) |");
            sb.AppendLine("|---|---|---|---|---|---|");
            foreach (var slot in fights.GroupBy(r => (r.Wave, r.WaveId)).OrderBy(x => x.Key.Wave).ThenBy(x => x.Key.WaveId, StringComparer.Ordinal))
            {
                var secs = slot.Select(r => r.WaveTicks / (double)SimConstants.TickRate).ToList();
                sb.AppendLine(string.Create(CultureInfo.InvariantCulture,
                    $"| {slot.Key.Wave} | {slot.Key.WaveId} | {slot.Count()} | {F(Median(secs))} | {F(secs.Max())} | {slot.Count(r => r.Result == nameof(SlotResult.Failed))} |"));
            }
            var fightTotals = fights.GroupBy(r => r.Seed).Select(g => g.Sum(r => r.WaveTicks) / (double)SimConstants.TickRate).ToList();
            var runTotals = fights.GroupBy(r => r.Seed).Select(g => g.Max(r => r.RunTicks) / (double)SimConstants.TickRate).ToList();
            int complete = fights.GroupBy(r => r.Seed).Count(g => g.Count() == g.Max(r => r.Wave));
            sb.AppendLine();
            sb.AppendLine(string.Create(CultureInfo.InvariantCulture,
                $"Fight time per run: median {F(Median(fightTotals))} s (min {F(fightTotals.Min())}, max {F(fightTotals.Max())}) · run time incl. bot breaks: median {F(Median(runTotals))} s · runs reaching the end: {complete}/{fightTotals.Count}"));
        }
        return sb.ToString();
    }
}
