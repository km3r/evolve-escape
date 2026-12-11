using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Text;
using Evolve.Core.Bots;
using Evolve.Core.Content;
using Evolve.Core.Encounters;
using Evolve.Core.Replay;
using Evolve.Core.Simulation;

namespace Evolve.Core.Runs;

public sealed record BotRunOptions
{
    public int Seeds { get; init; } = 10;
    public ulong FirstSeed { get; init; } = 1;
    public int Players { get; init; } = 4;
    /// <summary>The wave when there is no <see cref="Run"/>; null = the content's default wave (<c>presentation/defaults.json</c>).</summary>
    public string? Wave { get; init; }
    /// <summary>A run (<c>run/…</c>, M2) instead of a single wave: bots play every wave and ready up in the breaks.</summary>
    public string? Run { get; init; }
    /// <summary>The arena; null = the open floor.</summary>
    public string? Arena { get; init; } // null: each wave's own arena (M3); a value forces one arena
    /// <summary>
    /// The loadout every bot starts with (up to the weapon slots). Null (the default): the <see cref="Character"/>'s starting
    /// weapons, or with no character the content's <c>botWeapons</c> (<c>presentation/defaults.json</c>).
    /// </summary>
    public string[]? Weapons { get; init; }
    /// <summary>The character every bot plays (<c>character/…</c>); null = none (base stats).</summary>
    public string? Character { get; init; }
    public string[][] Items { get; init; } = [];
    /// <summary>A run breaches the budget if its p99 sim time per tick exceeds this.</summary>
    public double BudgetMsPerTick { get; init; } = 4.0;
    /// <summary>Safety stop if a wave never ends (per wave for runs).</summary>
    public int MaxSeconds { get; init; } = 300;
    public string? CrashDirectory { get; init; }
    /// <summary>Every player is invulnerable (console <c>god all on</c>, recorded so replays match): for pacing and coverage sweeps.</summary>
    public bool God { get; init; }
    /// <summary>1-based: every choice point plays this branch (console <c>branch force</c>), whatever the bots vote.</summary>
    public int? ForceBranch { get; init; }
    /// <summary>Test hook: called with (seed, tick) before each step, e.g. to inject a fault.</summary>
    public Action<ulong, int>? BeforeStep { get; init; }
    /// <summary>The team's difficulty (<c>difficulty/…</c>, M4 Issue 4); null = the registry default.</summary>
    public string? Difficulty { get; init; }
    /// <summary>The run's unlock snapshot (<see cref="WorldSetup.Available"/>); null = everything (M4 Issue 6).</summary>
    public string[]? Available { get; init; }
    /// <summary>How well the bots play (<see cref="BotProfile"/>); the default perfect bot rarely goes down, so co-op
    /// revive sweeps (M5) use a human profile.</summary>
    public BotProfile Profile { get; init; } = BotProfile.Perfect;
}

/// <summary>One seed's result. <see cref="Error"/> is set when the run crashed.</summary>
public sealed record BotRunResult(
    ulong Seed,
    string Outcome,
    float GameSeconds,
    int Kills,
    int Spawned,
    int Deaths,
    float FirstDeathSeconds,
    string? Error,
    string? CrashBundle,
    double AvgMsPerTick,
    double P99MsPerTick,
    double MaxMsPerTick,
    int QueuePeak,
    long Dropped,
    string FinalHash)
{
    /// <summary>Threat spent at 10 s, 20 s, 30 s and at the end, and seconds spent at the alive cap (budget waves).</summary>
    public float[] ThreatOverTime { get; init; } = [];
    public float CappedSeconds { get; init; }
    /// <summary>Runs: waves won before the run ended.</summary>
    public int WavesCleared { get; init; }
    /// <summary>Build-craft (M2 Issue 16): average level, currency left, mutations held and final loadout per run.</summary>
    public float AvgLevel { get; init; }
    public int CurrencyLeft { get; init; }
    public int Mutations { get; init; }
    public string Loadout { get; init; } = "";
    /// <summary>What the bots picked, bought, combined and fused, with counts.</summary>
    public IReadOnlyDictionary<string, int> Choices { get; init; } = new Dictionary<string, int>();
    /// <summary>The branch each choice slot played, 1-based, in slot order (run sweeps; empty for a single wave).</summary>
    public int[] Branches { get; init; } = [];
    /// <summary>Co-op harness (M5 Issue 1): players coming back mid-wave (second wind, marker revive), revive charges
    /// spent and bought, and whether the run ended in a wipe (lost with every player out). <see cref="Deaths"/> counts
    /// downs only.</summary>
    public int Revives { get; init; }
    public int ChargesSpent { get; init; }
    public int ChargesBought { get; init; }
    public int ChargesLeft { get; init; }
    public bool Wiped { get; init; }
    /// <summary>Downs per slot, e.g. "2/0/1/3".</summary>
    public string DownsBySlot { get; init; } = "";

    public bool Crashed => Error != null;
}

public sealed record BotRunSummary(BotRunOptions Options, IReadOnlyList<BotRunResult> Runs, IReadOnlyList<string> Problems)
{
    /// <summary>0 ok, 1 budget breach or dropped events, 3 any crash.</summary>
    public int ExitCode => Runs.Any(r => r.Crashed) ? 3 : Problems.Count > 0 ? 1 : 0;

    public string ToMarkdown()
    {
        var sb = new StringBuilder();
        string F(double v) => v.ToString("0.000", CultureInfo.InvariantCulture);
        sb.AppendLine(Fmt($"# Bot run: {Runs.Count} seeds × {Options.Players} players, {Options.Run ?? Options.Wave}{(Options.Profile.IsPerfect ? "" : $" ({Options.Profile.Id} bots)")}"));
        sb.AppendLine();
        bool run = Options.Run != null;
        sb.AppendLine("| Seed | Outcome | Game time s | Kills | Spawned | Threat 10/20/30 s/end (capped s) | Downs (first at s) | Downs by slot | Revives | Charges spent / bought / left | Wipe | Sim ms/tick avg / p99 / max | Queue peak | Dropped | Final hash | Error |" + (run ? " Waves | Level | $ left | Mutations | Loadout (P1) |" : ""));
        sb.AppendLine("|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|" + (run ? "---|---|---|---|---|" : ""));
        foreach (BotRunResult r in Runs)
            sb.AppendLine(Fmt($"| {r.Seed} | {r.Outcome} | {r.GameSeconds:0.0} | {r.Kills} | {r.Spawned} | {string.Join("/", r.ThreatOverTime.Select(t => t.ToString("0", CultureInfo.InvariantCulture)))} ({r.CappedSeconds:0.0}) | {r.Deaths}{(r.Deaths > 0 ? $" ({r.FirstDeathSeconds:0.0})" : "")} | {r.DownsBySlot} | {r.Revives} | {r.ChargesSpent} / {r.ChargesBought} / {r.ChargesLeft} | {(r.Wiped ? "wipe" : "")} | {F(r.AvgMsPerTick)} / {F(r.P99MsPerTick)} / {F(r.MaxMsPerTick)} | {r.QueuePeak} | {r.Dropped} | {r.FinalHash} | {r.Error ?? ""} |")
                          + (run ? Fmt($" {r.WavesCleared} | {r.AvgLevel:0.0} | {r.CurrencyLeft} | {r.Mutations} | {r.Loadout} |") : ""));
        sb.AppendLine();
        var ok = Runs.Where(r => !r.Crashed).ToList();
        string cleared = Options.Run != null
            ? Fmt($"{Runs.Count(r => r.Outcome == "success")}/{Runs.Count} runs won (waves cleared avg {(Runs.Count > 0 ? Runs.Average(r => r.WavesCleared) : 0):0.0})")
            : Fmt($"{Runs.Count(r => r.Outcome == "success")}/{Runs.Count} waves cleared");
        sb.AppendLine(Fmt($"**Summary:** {cleared}, {Runs.Count(r => r.Crashed)} crashed. ") +
                      (ok.Count > 0 ? Fmt($"Kills avg {ok.Average(r => r.Kills):0.0}; downs {ok.Sum(r => r.Deaths)}, revives {ok.Sum(r => r.Revives)}, charges spent {ok.Sum(r => r.ChargesSpent)}, wipes {ok.Count(r => r.Wiped)}/{ok.Count}; sim ms/tick avg {F(ok.Average(r => r.AvgMsPerTick))}, worst p99 {F(ok.Max(r => r.P99MsPerTick))} (budget {F(Options.BudgetMsPerTick)}); queue peak {ok.Max(r => r.QueuePeak)}.") : ""));
        if (run)
        {
            // Pick and buy rates across seeds (story 59): what bots chose, most often first.
            var totals = new Dictionary<string, int>();
            foreach (BotRunResult r in Runs)
                foreach ((string k, int n) in r.Choices) totals[k] = totals.GetValueOrDefault(k) + n;
            sb.AppendLine();
            sb.AppendLine("| Choice | Count | Per run |");
            sb.AppendLine("|---|---|---|");
            foreach ((string k, int n) in totals.OrderByDescending(x => x.Value).ThenBy(x => x.Key, StringComparer.Ordinal).Take(25))
                sb.AppendLine(Fmt($"| {k} | {n} | {n / (float)Math.Max(1, Runs.Count):0.00} |"));
        }
        foreach (string p in Problems) sb.AppendLine($"- PROBLEM: {p}");
        sb.AppendLine(ExitCode == 0 ? "\nRUN PASS" : $"\nRUN FAIL (exit {ExitCode})");
        return sb.ToString();
    }

    private static string Fmt(FormattableString s) => s.ToString(CultureInfo.InvariantCulture);
}

/// <summary>
/// PRD module 14 (<c>run --seeds N --players 1..4</c>): bots fill every slot and play a wave headlessly, one run per seed.
/// Each run goes through a <see cref="RunSession"/>, so a crash writes a bundle that replays it.
/// </summary>
public static class BotRunner
{
    /// <summary>The wave a single-wave bot run plays: the options' wave, else the content's default.</summary>
    public static string WaveFor(ContentSet content, BotRunOptions o) => o.Wave ?? content.Defaults.Wave;

    /// <summary>The bots' loadout: the options' weapons, else the character's own (null), else the content's <c>botWeapons</c>.</summary>
    public static string[]? WeaponsFor(ContentSet content, BotRunOptions o) => o.Weapons ?? (o.Character != null ? null : content.Defaults.BotWeapons);

    public static WorldSetup SetupFor(ContentSet content, BotRunOptions o, ulong seed) => new()
    {
        PlayerCount = o.Players,
        PlayerLoadouts = WeaponsFor(content, o) is string[] loadout ? Enumerable.Repeat(loadout, o.Players).ToArray() : [],
        PlayerCharacters = o.Character != null ? Enumerable.Repeat(o.Character, o.Players).ToArray() : [],
        PlayerItems = o.Items,
        Wave = o.Run == null ? WaveFor(content, o) : null,
        Run = o.Run,
        Arena = o.Arena,
        Seed = seed,
        Difficulty = o.Difficulty,
        Available = o.Available,
    };

    public static BotRunSummary Run(ContentSet content, BotRunOptions o)
    {
        if (o.Players is < 1 or > SimConstants.MaxPlayers) throw new ArgumentOutOfRangeException(nameof(o), "players must be 1-4");
        if (o.Run == null) o = o with { Wave = WaveFor(content, o) }; // the summary names the wave played
        var runs = new List<BotRunResult>();
        var problems = new List<string>();
        for (int i = 0; i < o.Seeds; i++)
        {
            ulong seed = o.FirstSeed + (ulong)i;
            BotRunResult r = RunOne(content, o, seed);
            runs.Add(r);
            if (r.Crashed) problems.Add($"seed {seed} crashed: {r.Error}{(r.CrashBundle != null ? $" (bundle: {r.CrashBundle})" : "")}");
            else
            {
                if (r.P99MsPerTick > o.BudgetMsPerTick)
                    problems.Add(string.Create(CultureInfo.InvariantCulture, $"seed {seed}: p99 sim time {r.P99MsPerTick:0.000} ms/tick is over the {o.BudgetMsPerTick:0.###} ms budget"));
                if (r.Dropped > 0) problems.Add($"seed {seed}: {r.Dropped} effect events dropped (queue cap)");
            }
        }
        return new BotRunSummary(o, runs, problems);
    }

    private static BotRunResult RunOne(ContentSet content, BotRunOptions o, ulong seed)
    {
        var session = new RunSession(content, SetupFor(content, o, seed), new RunSessionOptions
        {
            CrashDirectory = o.CrashDirectory,
            BeforeStep = o.BeforeStep == null ? null : tick => o.BeforeStep(seed, tick),
        });
        World w = session.World;
        w.ExplainHits = false; // nobody reads hit breakdowns in a sweep
        if (o.God) session.Console("god all on");
        int forcedSlot = -1;
        var commands = new PlayerCommand[SimConstants.MaxPlayers];
        var times = new List<double>(o.MaxSeconds * SimConstants.TickRate);
        int kills = 0, deaths = 0, cleared = 0;
        var choices = new Dictionary<string, int>();
        float firstDeath = 0f;
        int revives = 0, spent = 0, bought = 0, charges = w.ReviveCharges;
        var downsBy = new int[o.Players];
        var threat = new List<float>();
        try
        {
            int limit = o.MaxSeconds * SimConstants.TickRate * (o.Run != null ? content.RunSlotCount(o.Run) : 1);
            while (w.Tick < limit && !Finished(w))
            {
                if (o.ForceBranch is int fb && w.VoteSlot >= 0 && w.VoteSlot != forcedSlot)
                {
                    forcedSlot = w.VoteSlot;
                    if (!session.Console($"branch force {fb}").Ok) choices[$"force-branch {fb}: none at slot {forcedSlot + 1}"] = 1;
                }
                BotBreak.Act(session, log: choices);
                BotInput.Fill(w, commands, profile: o.Profile);
                long t0 = Stopwatch.GetTimestamp();
                session.Step(commands);
                times.Add(Stopwatch.GetElapsedTime(t0).TotalMilliseconds);
                if (w.Tick % (10 * SimConstants.TickRate) == 0 && threat.Count < 3) threat.Add(w.WaveThreatSpent);
                foreach (SimEvent e in w.Events)
                {
                    if (e.Type == SimEventType.WaveEnd) cleared++;
                    if (e.Type == SimEventType.Kill) kills++;
                    if (e.Type != SimEventType.PlayerOut) continue;
                    if (e.Amount > 0f) { revives++; continue; } // amount 1 = back up mid-wave (second wind, marker revive)
                    if (e.Owner < o.Players) downsBy[e.Owner]++;
                    if (deaths++ == 0) firstDeath = w.Tick / (float)SimConstants.TickRate;
                }
                int now = w.ReviveCharges;
                if (now < charges) spent += charges - now;
                else bought += now - charges;
                charges = now;
            }
        }
        catch (SimCrashException crash)
        {
            return new BotRunResult(seed, "crash", w.Tick / (float)SimConstants.TickRate, kills, w.Wave?.Spawned ?? 0, deaths, firstDeath,
                $"tick {crash.Tick}: {crash.InnerException?.GetType().Name}: {crash.InnerException?.Message}", crash.BundlePath,
                0, 0, 0, w.EffectQueue.PeakPending, w.EffectQueue.DroppedByCap, "");
        }

        times.Sort();
        string outcome = w.Run is RunView run
            ? run.Phase switch { RunPhase.Won => "success", RunPhase.Lost => "failed", _ => "timeout" }
            : w.Wave?.Status switch
            {
                ObjectiveStatus.Success => "success",
                ObjectiveStatus.Failed => "failed",
                _ => "timeout",
            };
        return new BotRunResult(seed, outcome, w.Tick / (float)SimConstants.TickRate, kills, w.Wave?.Spawned ?? 0, deaths, firstDeath, null, null,
            times.Count > 0 ? times.Average() : 0, Percentile(times, 0.99), times.Count > 0 ? times[^1] : 0,
            w.EffectQueue.PeakPending, w.EffectQueue.DroppedByCap, w.ComputeHash().ToString("X16"))
        {
            ThreatOverTime = [.. threat, w.WaveThreatSpent],
            CappedSeconds = w.WaveCappedTicks / (float)SimConstants.TickRate,
            WavesCleared = cleared,
            AvgLevel = (float)Enumerable.Range(0, o.Players).Average(p => w.Level(p)),
            CurrencyLeft = Enumerable.Range(0, o.Players).Sum(p => w.Currency(p)),
            Mutations = Enumerable.Range(0, o.Players).Sum(p => w.Mutations(p).Count),
            Loadout = string.Join(" ", Enumerable.Range(0, w.WeaponCount(0)).Select(i => $"{w.WeaponId(0, i).Replace("weapon/", "")}T{w.WeaponAt(0, i).Tier}")),
            Choices = choices,
            Branches = [.. w.SlotOutcomes.Where(x => x.Branch >= 0).Select(x => x.Branch + 1)],
            Revives = revives,
            ChargesSpent = spent,
            ChargesBought = bought,
            ChargesLeft = w.ReviveCharges,
            Wiped = outcome == "failed" && Enumerable.Range(0, o.Players).All(p => !w.IsActive(p) || w.IsOut(p)),
            DownsBySlot = string.Join("/", downsBy),
        };
    }

    /// <summary>A single wave is done when it leaves Running; a run when it's won or lost.</summary>
    private static bool Finished(World w) => w.Run is RunView r
        ? r.Phase is RunPhase.Won or RunPhase.Lost
        : (w.Wave?.Status ?? ObjectiveStatus.Running) != ObjectiveStatus.Running;

    private static double Percentile(List<double> sorted, double p)
    {
        if (sorted.Count == 0) return 0;
        int i = (int)Math.Ceiling(p * sorted.Count) - 1;
        return sorted[Math.Clamp(i, 0, sorted.Count - 1)];
    }
}

/// <summary>
/// The golden scenario (M0 Issue 11; M2 Issue 2): a fixed 2-player bot run of <c>run/golden</c> (two short waves with a
/// break between them, bots ready up), with a console command partway through, for <see cref="Ticks"/> ticks. Its final hash is stored in <c>game/tools/golden-hash.txt</c>; any change to the sim's
/// behaviour or the base content changes it. Update the file on purpose with <c>evolve-runner golden --update</c>.
/// </summary>
public static class GoldenScenario
{
    public const int Ticks = 2400;
    public const ulong Seed = 20261103;

    public static string Hash(ContentSet content)
    {
        var options = new BotRunOptions { Players = 2, Run = "run/golden" };
        var session = new RunSession(content, BotRunner.SetupFor(content, options, Seed));
        var commands = new PlayerCommand[SimConstants.MaxPlayers];
        while (session.World.Tick < Ticks)
        {
            if (session.World.Tick == 300) session.Console("spawn crawler 6 4 4");
            BotBreak.Act(session);
            BotInput.Fill(session.World, commands);
            session.Step(commands);
        }
        return session.World.ComputeHash().ToString("X16");
    }
}
