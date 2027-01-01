using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using Evolve.Core.Bots;
using Evolve.Core.Content;
using Evolve.Core.Profile;
using Evolve.Core.Simulation;

namespace Evolve.Core.Runs;

/// <summary>One cell of a sweep: a name (its file) and the bot runs behind it. With a <see cref="Target"/> it may stop early.</summary>
public sealed record SweepCell(string Name, BotRunOptions Options)
{
    /// <summary>The win rate to compare with (0 to 1); null = play every seed.</summary>
    public double? Target { get; init; }

    /// <summary>
    /// A cell from one line of a cell list: <c>step players profile policy [key=value]…</c>, e.g. <c>hard 2 novice,skilled sensible</c>.
    /// Keys: <c>name</c>, <c>character</c>, <c>seeds</c>, <c>first</c>, <c>target</c> (percent), <c>knobs</c> (bot knobs, comma-separated,
    /// for every player), <c>weapons</c> (the shop sells only weapons with this tag), <c>without</c> (IDs the run doesn't have,
    /// comma-separated) and <c>console</c> (a console line at the start, spaces written as <c>_</c>; repeatable).
    /// </summary>
    public static SweepCell Parse(ContentSet content, string line, BotRunOptions defaults, double? target = null)
    {
        string[] words = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (words.Length < 4) throw new ArgumentException($"cell '{line}': write step, players, profile and policy");
        string difficulty = "difficulty/" + words[0];
        if (content.Difficulty(difficulty) is not DifficultyDef step) throw new ArgumentException($"cell '{line}': unknown step '{words[0]}'");
        if (!int.TryParse(words[1], NumberStyles.None, CultureInfo.InvariantCulture, out int players) || players is < 1 or > SimConstants.MaxPlayers)
            throw new ArgumentException($"cell '{line}': players must be 1-{SimConstants.MaxPlayers}");
        BotProfile[] profiles = [.. PerSlot(words[2], players, line).Select(BotProfile.ByName)];
        string[] policies = [.. PerSlot(words[3], players, line)];
        foreach (string id in policies) BotPolicies.Get(id);
        var o = defaults with
        {
            Players = players, Difficulty = difficulty, Run = step.Run ?? defaults.Run, Available = UnlockRules.EverythingOn(content, difficulty),
            Policies = [.. Enumerable.Range(0, SimConstants.MaxPlayers).Select(p => policies[Math.Min(p, players - 1)])],
        };
        string name = $"{words[0]}-{players}p-{words[2].Replace(',', '+')}-{words[3].Replace(',', '+')}";
        foreach (string word in words.Skip(4))
        {
            string[] kv = word.Split('=', 2);
            if (kv.Length != 2) throw new ArgumentException($"cell '{line}': '{word}' is not key=value");
            switch (kv[0])
            {
                case "name": name = kv[1]; break;
                case "seeds": o = o with { Seeds = int.Parse(kv[1], CultureInfo.InvariantCulture) }; break;
                case "first": o = o with { FirstSeed = ulong.Parse(kv[1], CultureInfo.InvariantCulture) }; break;
                case "target": target = double.Parse(kv[1], CultureInfo.InvariantCulture) / 100; break;
                case "knobs": profiles = [.. profiles.Select(p => BotProfile.With(p, kv[1]))]; break;
                case "weapons":
                    if (!content.WeaponList.Any(w => w.InShop && w.Tags.Contains(kv[1]))) throw new ArgumentException($"cell '{line}': no shop weapon has the tag '{kv[1]}'");
                    o = o with { Available = [.. Everything(content, o).Where(id => !content.HasWeapon(id) || !content.Weapon(id).InShop || content.Weapon(id).Tags.Contains(kv[1]))] };
                    break;
                case "without":
                    string[] gone = kv[1].Split(',');
                    string[] had = Everything(content, o);
                    if (gone.FirstOrDefault(id => !had.Contains(id)) is string unknown) throw new ArgumentException($"cell '{line}': the step has no '{unknown}'");
                    o = o with { Available = [.. had.Except(gone)] };
                    break;
                case "console": o = o with { Console = [.. o.Console, kv[1].Replace('_', ' ')] }; break;
                case "character":
                    foreach (string one in kv[1].Split(',')) if (!content.HasCharacter(one)) throw new ArgumentException($"cell '{line}': unknown character '{one}'");
                    o = o with { Character = kv[1] };
                    break;
                default: throw new ArgumentException($"cell '{line}': unknown key '{kv[0]}'");
            }
        }
        return new SweepCell(name, o with { Profile = profiles[0], Profiles = profiles }) { Target = target };
    }

    private static string[] Everything(ContentSet content, BotRunOptions o) => o.Available
        ?? [.. content.CharacterList.Select(c => c.Id), .. content.WeaponList.Select(w => w.Id), .. content.ItemList.Select(i => i.Id), .. content.MutationList.Select(m => m.Id)];

    private static string[] PerSlot(string list, int players, string line)
    {
        string[] each = list.Split(',');
        if (each.Length == 1) return [.. Enumerable.Repeat(each[0], players)];
        return each.Length == players ? each : throw new ArgumentException($"cell '{line}': '{list}' names {each.Length} for {players} players (give one, or one per player)");
    }
}

/// <summary>A finished cell. <see cref="Verdict"/> is set when it stopped early; <see cref="Runs"/> then holds fewer than asked.</summary>
public sealed record SweepResult(SweepCell Cell, BotRunSummary Summary, SweepVerdict Verdict)
{
    public int Runs => Summary.Runs.Count;
    public int Won => Summary.Runs.Count(r => r.Outcome == "success");
    public double WinRate => Won / (double)Math.Max(1, Runs);

    /// <summary>The 95% margin of the win rate (Wilson, so 0 and 100% keep one), as the lowest and highest rate it fits.</summary>
    public (double Low, double High) Range => Margin(Won, Runs);

    public static (double Low, double High) Margin(int won, int runs)
    {
        if (runs == 0) return (0, 1);
        const double z = 1.96;
        double p = won / (double)runs, d = 1 + z * z / runs, mid = (p + z * z / (2 * runs)) / d;
        double half = z * SimMath.Sqrt(p * (1 - p) / runs + z * z / (4.0 * runs * runs)) / d;
        return (Math.Max(0, mid - half), Math.Min(1, mid + half));
    }

    public string Describe() => string.Create(CultureInfo.InvariantCulture,
        $"{Cell.Name}: won {100 * WinRate:0}% ({100 * Range.Low:0} to {100 * Range.High:0}), {Runs} of {Cell.Options.Seeds} runs{(Cell.Target is double t ? Verdict switch { SweepVerdict.Above => $", stopped: clearly above {100 * t:0}%", SweepVerdict.Below => $", stopped: clearly below {100 * t:0}%", _ => $", not clearly different from {100 * t:0}%" } : "")}");
}

/// <summary>
/// Many cells in one process (bot review 2027-01, S1): start-up and warm-up are paid once, and every worker always has a
/// seed to play, from the next cell while the last one finishes. The results don't depend on the number of workers: a cell
/// that may stop early looks only when all seeds up to the look are in, and no seed after it has begun.
/// </summary>
public static class BotSweep
{
    private sealed class Open(SweepCell cell)
    {
        public readonly SweepCell Cell = cell;
        public readonly StopRule? Rule = cell.Target is double t ? new StopRule(t, cell.Options.Seeds) : null;
        public readonly BotRunResult?[] Results = new BotRunResult?[cell.Options.Seeds];
        public readonly IBotPolicy[] Policies = [.. Enumerable.Range(0, SimConstants.MaxPlayers).Select(p => BotPolicies.Get(cell.Options.PolicyOf(p)))];
        public int Next, Done, Limit;
        public bool Closed;
    }

    /// <summary>Play every cell; <paramref name="finished"/> gets each one as it completes (one at a time, on a worker).</summary>
    public static IReadOnlyList<SweepResult> Run(ContentSet content, IReadOnlyList<SweepCell> cells, int jobs, Action<SweepResult>? finished = null)
    {
        if (jobs < 1) throw new ArgumentOutOfRangeException(nameof(jobs), "jobs must be at least 1");
        if (cells.FirstOrDefault(c => c.Options.Seeds < 1) is SweepCell none) throw new ArgumentException($"cell {none.Name}: at least one seed");
        Open[] open = [.. cells.Select(c => new Open(c))];
        foreach (Open c in open) c.Limit = c.Rule?.NextLook(0) ?? c.Results.Length;
        var results = new SweepResult[open.Length];
        object gate = new(), report = new();
        Exception? failed = null;

        // The next seed to play: the first cell that has one before its next look. -1 = everything is played.
        (int Cell, int Seed) Take()
        {
            lock (gate)
                while (true)
                {
                    bool left = false;
                    for (int i = 0; i < open.Length && failed == null; i++)
                    {
                        if (open[i].Closed) continue;
                        left = true;
                        if (open[i].Next < open[i].Limit) return (i, open[i].Next++);
                    }
                    if (!left) return (-1, 0);
                    Monitor.Wait(gate);
                }
        }

        void Work()
        {
            try
            {
                while (Take() is (>= 0 and int i, int seed))
                {
                    Open c = open[i];
                    BotRunOptions o = c.Cell.Options;
                    BotRunResult r = BotRunner.RunOne(content, o, o.FirstSeed + (ulong)seed, c.Policies);
                    SweepResult? done = null;
                    lock (gate)
                    {
                        c.Results[seed] = r;
                        if (++c.Done == c.Limit)
                        {
                            SweepVerdict v = c.Rule?.Look(c.Results.Take(c.Done).Count(x => x!.Outcome == "success"), c.Done) ?? SweepVerdict.Undecided;
                            if (v != SweepVerdict.Undecided || c.Done == c.Results.Length)
                            {
                                c.Closed = true;
                                results[i] = done = new SweepResult(c.Cell, BotRunner.Summarize(o, c.Results.Take(c.Done)!), v);
                            }
                            else c.Limit = c.Rule!.NextLook(c.Done);
                            Monitor.PulseAll(gate);
                        }
                    }
                    if (done != null && finished != null) lock (report) finished(done);
                }
            }
            catch (Exception ex)
            {
                lock (gate) { failed ??= ex; Monitor.PulseAll(gate); }
            }
        }

        Thread[] workers = [.. Enumerable.Range(0, jobs).Select(_ => new Thread(Work) { IsBackground = true })];
        foreach (Thread t in workers) t.Start();
        foreach (Thread t in workers) t.Join();
        if (failed is ArgumentException bad) throw bad; // a bad console line: the caller reports it
        if (failed != null) throw new InvalidOperationException("the sweep stopped: " + failed.Message, failed);
        return results;
    }
}
