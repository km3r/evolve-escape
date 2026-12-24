using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Evolve.Core.Bots;
using Evolve.Core.Content;
using Evolve.Core.Replay;
using Evolve.Core.Simulation;

namespace Evolve.Core.Runs;

/// <summary>
/// One golden case: a single wave played by bots from a fixed seed, hashed every <see cref="GoldenSuite.Every"/> ticks.
/// <paramref name="Console"/>: debug console lines run before the first tick (N1 Issue 9, QA G04: <c>boss phase n</c> starts a
/// per-phase case). <paramref name="ExpectPhase"/>: the boss phase (1-based) the case must reach, or 0 for no check.
/// </summary>
public sealed record GoldenCase(string Id, string Wave, int Players, bool God, int Ticks, ulong Seed, string[]? Console = null, int ExpectPhase = 0);

/// <summary>A case and its recorded hash sequence (one hash per <see cref="GoldenSuite.Every"/> ticks).</summary>
public sealed record GoldenRecord(string Id, string Wave, int Players, bool God, int Ticks, ulong Seed, string[] Hashes, string[]? Console = null, int ExpectPhase = 0)
{
    public GoldenCase Case => new(Id, Wave, Players, God, Ticks, Seed, Console, ExpectPhase);
}

/// <summary>The goldens file (N1 Issue 3): which fixture it was recorded on, and every case's hashes.</summary>
public sealed record GoldenSet
{
    public int Format { get; init; } = 1;
    public required string ContentFingerprint { get; init; }
    public required int SimVersion { get; init; }
    public required int Every { get; init; }
    public string? Note { get; init; }
    public required List<GoldenRecord> Cases { get; init; }
}

/// <summary>One case's comparison: equal, or the first checkpoint tick where it diverged.</summary>
public sealed record GoldenResult(string Id, bool Ok, int FirstBadTick, string? Expected, string? Actual)
{
    public override string ToString() => Ok ? $"PASS  {Id}"
        : FirstBadTick < 0 ? $"FAIL  {Id}: expected {Expected}, actual {Actual}"
        : $"FAIL  {Id}: first differs at tick {FirstBadTick} (expected {Expected}, actual {Actual})";
}

/// <summary>
/// The golden suite (N1 Issue 3): per wave type, bosses included, at 1P and 4P, as hash sequences over a frozen fixture
/// pack, so content edits to the base pack never churn them. A pure refactor keeps every hash; a deliberate behaviour
/// change re-records them on purpose (<c>evolve-runner goldens --update</c>) with a note in the issue.
/// </summary>
public static class GoldenSuite
{
    /// <summary>Ticks between hashes (2 s): a mismatch names a 2-second window.</summary>
    public const int Every = 120;
    public const ulong Seed = 20261124;
    /// <summary>A plain wave runs 60 s; a boss (its type has a boss camera or <c>boss</c> in its ID) 120 s with god on, so its phases play.</summary>
    public const int WaveTicks = 60 * SimConstants.TickRate, BossTicks = 120 * SimConstants.TickRate;

    private static readonly JsonSerializerOptions Json = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase, WriteIndented = true };

    /// <summary>The cases for a content set: per wave type (registry order), its first wave by ID, at 1P and 4P.</summary>
    public static List<GoldenCase> DefaultCases(ContentSet content)
    {
        var cases = new List<GoldenCase>();
        foreach (var type in content.WaveTypes)
        {
            CompiledWave? wave = content.WaveList.Where(w => w.Type.Id == type.Id).OrderBy(w => w.Def.Id, StringComparer.Ordinal).FirstOrDefault();
            if (wave == null) continue;
            bool boss = type.Id.Contains("boss", StringComparison.Ordinal) || type.Id.EndsWith("-ai", StringComparison.Ordinal);
            string name = type.Id.Replace("wave-type/", "", StringComparison.Ordinal);
            foreach (int players in new[] { 1, 4 })
                cases.Add(new GoldenCase($"{name}-{players}p", wave.Def.Id, players, boss, boss ? BossTicks : WaveTicks, Seed));
        }
        cases.AddRange(BossCases(content, cases));
        return cases;
    }

    /// <summary>
    /// QA G04 (N1 Issue 9): for each boss case's wave, 2P and 3P cases (the players-up branches), and one 1P case per later
    /// phase started with <c>boss phase n</c>, each required to reach its phase (the last one: the boss's last phase).
    /// </summary>
    public static List<GoldenCase> BossCases(ContentSet content, IEnumerable<GoldenCase> existing)
    {
        var added = new List<GoldenCase>();
        foreach (GoldenCase c in existing.Where(c => c.God && c.Players == 1 && c.Console == null).ToList())
        {
            int phases = BossPhases(content, c.Wave);
            if (phases == 0) continue;
            string name = c.Id[..^"-1p".Length];
            foreach (int players in new[] { 2, 3 }) added.Add(c with { Id = $"{name}-{players}p", Players = players });
            for (int ph = 2; ph <= phases; ph++)
                added.Add(c with { Id = $"{name}-phase{ph}-1p", Ticks = PhaseTicks, Console = [$"boss phase {ph}"], ExpectPhase = ph });
        }
        return added;
    }

    /// <summary>A per-phase case's length: the breather plus most of a phase.</summary>
    public const int PhaseTicks = 40 * SimConstants.TickRate;

    /// <summary>The phase count of a boss wave's boss (0 = not a boss wave).</summary>
    public static int BossPhases(ContentSet content, string waveId)
    {
        CompiledWave wave = content.Wave(waveId);
        if (wave.ObjectiveParams is not Encounters.BossWaveParams p) return 0;
        return p.Partners.Select(x => x.Boss).Append(p.Boss).Max(b => content.Enemy(b).Boss?.Phases.Length ?? 0);
    }

    /// <summary>Plays one case and returns its hash sequence.</summary>
    public static string[] Hashes(ContentSet content, GoldenCase c) => Play(content, c).Hashes;

    /// <summary>Plays one case: its hash sequence and the highest boss phase seen (1-based; 0 = no boss).</summary>
    public static (string[] Hashes, int MaxPhase) Play(ContentSet content, GoldenCase c)
    {
        var options = new BotRunOptions { Players = c.Players, Wave = c.Wave };
        var session = new RunSession(content, BotRunner.SetupFor(content, options, c.Seed));
        if (c.God) session.Console("god all on");
        var commands = new PlayerCommand[SimConstants.MaxPlayers];
        var hashes = new List<string>();
        int maxPhase = 0;
        bool consoleDone = c.Console == null;
        while (session.World.Tick < c.Ticks)
        {
            BotInput.Fill(session.World, commands);
            session.Step(commands);
            if (!consoleDone && session.World.BossBar != null) // the boss is in: run the case's console lines (recorded commands)
            {
                foreach (string line in c.Console!) session.Console(line);
                consoleDone = true;
            }
            if (session.World.BossBar is { } bar) maxPhase = Math.Max(maxPhase, bar.Phase + 1);
            if (session.World.Tick % Every == 0) hashes.Add(session.World.ComputeHash().ToString("X16"));
        }
        return ([.. hashes], maxPhase);
    }

    public static GoldenSet Record(ContentSet content, IEnumerable<GoldenCase> cases, string? note = null) => new()
    {
        ContentFingerprint = content.Fingerprint,
        SimVersion = SimConstants.SimVersion,
        Every = Every,
        Note = note,
        Cases = [.. cases.Select(c => new GoldenRecord(c.Id, c.Wave, c.Players, c.God, c.Ticks, c.Seed, Hashes(content, c), c.Console, c.ExpectPhase))],
    };

    /// <summary>Re-record only the cases whose ID starts with <paramref name="only"/>; every other case keeps its hashes.</summary>
    public static GoldenSet RecordOnly(ContentSet content, GoldenSet old, IEnumerable<GoldenCase> cases, string only, string? note) => old with
    {
        ContentFingerprint = content.Fingerprint,
        SimVersion = SimConstants.SimVersion,
        Note = note ?? old.Note,
        Cases = [.. cases.Select(c => !c.Id.StartsWith(only, StringComparison.Ordinal) && old.Cases.FirstOrDefault(r => r.Id == c.Id) is GoldenRecord keep
                     ? keep
                     : new GoldenRecord(c.Id, c.Wave, c.Players, c.God, c.Ticks, c.Seed, Hashes(content, c), c.Console, c.ExpectPhase))],
    };

    public static List<GoldenResult> Compare(ContentSet content, GoldenSet set)
    {
        var results = new List<GoldenResult>();
        foreach (GoldenRecord r in set.Cases)
        {
            (string[] actual, int maxPhase) = Play(content, r.Case);
            int bad = -1;
            for (int i = 0; i < Math.Max(actual.Length, r.Hashes.Length) && bad < 0; i++)
                if (i >= actual.Length || i >= r.Hashes.Length || actual[i] != r.Hashes[i]) bad = i;
            if (r.ExpectPhase > 0 && maxPhase < r.ExpectPhase)
                results.Add(new GoldenResult(r.Id, false, -1, $"reaches boss phase {r.ExpectPhase}", $"phase {maxPhase}"));
            else results.Add(bad < 0
                ? new GoldenResult(r.Id, true, -1, null, null)
                : new GoldenResult(r.Id, false, (bad + 1) * set.Every, bad < r.Hashes.Length ? r.Hashes[bad] : "(none)", bad < actual.Length ? actual[bad] : "(none)"));
        }
        // QA G04: every boss in the suite has a case that must reach its last phase.
        foreach (string wave in set.Cases.Where(c => c.God).Select(c => c.Wave).Distinct())
        {
            int phases = BossPhases(content, wave);
            if (phases > 0 && !set.Cases.Any(c => c.Wave == wave && c.ExpectPhase == phases))
                results.Add(new GoldenResult($"{wave} last phase", false, -1, $"a case that reaches phase {phases}", "none"));
        }
        return results;
    }

    public static void Save(string path, GoldenSet set)
    {
        string? dir = Path.GetDirectoryName(Path.GetFullPath(path));
        if (dir != null) Directory.CreateDirectory(dir);
        File.WriteAllText(path, JsonSerializer.Serialize(set, Json) + "\n");
    }

    public static GoldenSet Load(string path) =>
        JsonSerializer.Deserialize<GoldenSet>(File.ReadAllText(path), Json) ?? throw new InvalidDataException($"goldens file '{path}' is empty");
}
