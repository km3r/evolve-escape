using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Evolve.Core.Content;
using Evolve.Core.Runs;

/// <summary>
/// <c>evolve-runner sweep</c>: a list of cells (step, players, profile, policy) in one process. Each finished cell becomes
/// <c>&lt;out&gt;/&lt;cell&gt;.jsonl</c> (one line per run, as <c>run --jsonl</c>) and a line in <c>cells.log</c>; cells already there are skipped, so a
/// stopped sweep goes on where it was.
/// </summary>
internal static class SweepCommand
{
    public const string Usage = "sweep --cells <file|-> --out <dir> [--seeds N] [--first-seed S] [--jobs N] [--only <regex>] [--stop-at <win %>]";

    public static int Run(string[] args, ContentSet content, string crashDir)
    {
        string? Opt(string name) { int i = Array.IndexOf(args, name); return i >= 0 && i + 1 < args.Length ? args[i + 1] : null; }
        int Int(string name, int fallback) => int.Parse(Opt(name) ?? fallback.ToString(CultureInfo.InvariantCulture), CultureInfo.InvariantCulture);
        if (Opt("--cells") is not string list || Opt("--out") is not string outDir)
        {
            Console.Error.WriteLine("usage: evolve-runner " + Usage);
            return 2;
        }
        try
        {
            string[] lines = list == "-" ? Console.In.ReadToEnd().Split('\n') : File.ReadAllLines(list);
            var defaults = new BotRunOptions
            {
                Seeds = Int("--seeds", 100), FirstSeed = (ulong)Int("--first-seed", 70001), BudgetMsPerTick = 1e9, CrashDirectory = crashDir, Build = RunnerBuild.Version, Tuning = RunnerState.Patches,
            };
            double? target = Opt("--stop-at") is string t ? double.Parse(t, CultureInfo.InvariantCulture) / 100 : null;
            SweepCell[] all = [.. lines.Select(l => l.Split('#')[0].Trim()).Where(l => l.Length > 0).Select(l => SweepCell.Parse(content, l, defaults, target))];
            if (all.GroupBy(c => c.Name).FirstOrDefault(g => g.Count() > 1) is { } twice) throw new ArgumentException($"two cells are called '{twice.Key}' (give one a name=)");
            if (Opt("--only") is string only) all = [.. all.Where(c => Regex.IsMatch(c.Name, only))];
            Directory.CreateDirectory(outDir);
            string FileOf(SweepCell c) => Path.Combine(outDir, c.Name + ".jsonl");
            SweepCell[] todo = [.. all.Where(c => !File.Exists(FileOf(c)) || new FileInfo(FileOf(c)).Length == 0)];
            Console.WriteLine($"{todo.Length} cells to play, {all.Length - todo.Length} already there");
            var watch = Stopwatch.StartNew();
            bool crashed = false;
            BotSweep.Run(content, todo, Int("--jobs", Math.Max(1, Environment.ProcessorCount - 4)), r =>
            {
                File.WriteAllLines(FileOf(r.Cell) + ".part", r.Summary.ToJsonLines());
                File.Move(FileOf(r.Cell) + ".part", FileOf(r.Cell), true);
                File.AppendAllText(Path.Combine(outDir, "cells.log"), r.Describe() + "\n");
                Console.WriteLine(string.Create(CultureInfo.InvariantCulture, $"[{watch.Elapsed.TotalSeconds,5:0} s] {r.Describe()}"));
                foreach (BotRunResult slow in r.Summary.Runs.Where(x => x.Stuck.Count > 0)) Console.WriteLine($"  seed {slow.Seed} stuck: {string.Join("; ", slow.Stuck)}");
                foreach (BotRunResult bad in r.Summary.Runs.Where(x => x.Crashed)) { crashed = true; Console.WriteLine($"  seed {bad.Seed} crashed: {bad.Error}"); }
            });
            return crashed ? 3 : 0;
        }
        catch (Exception ex) when (ex is ArgumentException or FormatException or IOException)
        {
            Console.Error.WriteLine(ex.Message);
            return 2;
        }
    }
}
