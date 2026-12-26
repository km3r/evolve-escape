using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Globalization;
using Evolve.Core.Bots;
using Evolve.Core.Content;
using Evolve.Core.Feedback;
using Evolve.Core.Runs;
using Evolve.Core.Simulation;

/// <summary>
/// <c>sfx --mix</c>: how busy the game sounds (docs/audio/direction.md section 6). Bots play real runs, their events go through the
/// same rules as the client (<see cref="SoundWatch"/>, <see cref="CueMixer"/>, ducking), and it counts what starts, by wave and by
/// mix group. <c>--wav</c> also renders one wave as you would hear it, so two versions of feedback.json can be compared by ear.
/// </summary>
internal static class SfxMix
{
    private sealed class Tally
    {
        public int Frames, Busy, Must;
        public readonly Dictionary<string, int> Groups = [], Cues = [];
        public readonly Dictionary<string, double> Loud = [];
    }

    public static int Run(ContentSet content, string root, Func<string, string?> opt)
    {
        string file = opt("--feedback") ?? Path.Combine(root, "base", "presentation", "feedback.json"), run = opt("--run") ?? "run/biome-1";
        int players = int.Parse(opt("--players") ?? "1", CultureInfo.InvariantCulture), seeds = int.Parse(opt("--seeds") ?? "12", CultureInfo.InvariantCulture);
        int wavWave = int.Parse(opt("--wav-wave") ?? "3", CultureInfo.InvariantCulture) - 1, wavSeconds = int.Parse(opt("--wav-seconds") ?? "30", CultureInfo.InvariantCulture);
        string? wav = opt("--wav");
        FeedbackDef def = FeedbackDef.Load(file);
        var map = new SoundMap(def);
        float[]?[] pcm = [.. def.Cues.Select(c => c.Synth == null || c.Silent ? null : SfxSynth.Render(c.Synth))];
        double[] energy = [.. pcm.Select(s => s == null ? 0 : s.Sum(x => (double)x * x) / SfxSynth.SampleRate)];
        var waves = new SortedDictionary<int, Tally>();
        float[]? mix = null;
        bool taken = false;
        BotRunSummary sum = BotRunner.Run(content, new BotRunOptions
        {
            Players = players, Run = run, Seeds = seeds, Jobs = 1, MaxSeconds = 600, BudgetMsPerTick = 1000, Profile = BotProfile.ByName(opt("--profile") ?? "skilled"),
            Observer = s =>
            {
                World w = s.World;
                var watch = new SoundWatch(map, content);
                var mixer = new CueMixer(def.Voices);
                var plays = new List<SoundPlay>();
                var jitter = new Random(1);
                var starts = new List<(int At, int Cue, float Db, float Pitch)>();
                int from = -1;
                return () =>
                {
                    plays.Clear();
                    watch.Step(w, plays);
                    if (w.InBreak || w.Run is not RunView r) { Finish(); return; }
                    if (!waves.TryGetValue(r.WaveIndex, out Tally? t)) waves[r.WaveIndex] = t = new Tally();
                    t.Frames++;
                    if (r.WaveIndex == wavWave && from < 0 && !taken && wav != null && (w.Wave?.ElapsedTicks ?? 0) >= 10 * SimConstants.TickRate) from = w.Tick;
                    foreach (SoundPlay p in plays)
                    {
                        CueMix m = map.Cues[p.Cue];
                        if (m.Silent || m.Ui || pcm[p.Cue] is not float[] sound) continue;
                        bool duck = m.Duckable && (mixer.Busy(w.Tick) > def.DuckAboveVoices || mixer.HighestPriority(w.Tick) >= def.DuckUnderPriority);
                        int frames = Math.Max(1, sound.Length * SimConstants.TickRate / SfxSynth.SampleRate);
                        if (mixer.Play(p.Cue, p.Owner, m, w.Tick, frames, out float repeat) < 0) continue;
                        string group = def.Groups[m.Group].Id;
                        t.Groups[group] = t.Groups.GetValueOrDefault(group) + 1;
                        float loud = MathF.Pow(10f, (m.VolumeDb + (duck ? def.DuckDb : 0f) + repeat) / 10f);
                        t.Loud[group] = t.Loud.GetValueOrDefault(group) + loud * energy[p.Cue];
                        t.Cues[m.On] = t.Cues.GetValueOrDefault(m.On) + 1;
                        if (from >= 0) starts.Add((w.Tick - from, p.Cue, m.VolumeDb + (duck ? def.DuckDb : 0f) + repeat, 1f + (float)(jitter.NextDouble() * 2 - 1) * m.PitchJitter));
                    }
                    t.Busy += mixer.Busy(w.Tick);
                    if (mixer.HighestPriority(w.Tick) >= def.DuckUnderPriority) t.Must++;
                    if (from >= 0 && w.Tick - from >= wavSeconds * SimConstants.TickRate) Finish();

                    void Finish()
                    {
                        if (from < 0 || taken) return;
                        taken = true;
                        mix = Render(starts, pcm, wavSeconds);
                    }
                };
            },
        });
        static string N(double x) => x.ToString("0.0", CultureInfo.InvariantCulture);
        string[] order = [.. def.Groups.Where(g => !g.Ui && g.Id != "break").OrderByDescending(g => g.Priority).Select(g => g.Id)];
        Console.WriteLine($"{run}, {players}P, {seeds} runs: sounds started per second, average voices busy, share of the time a must-hear sound (telegraph, hurt, boss) plays");
        Console.WriteLine($"| Wave | All | {string.Join(" | ", order)} | Voices | Must-hear |");
        Console.WriteLine($"|---|---|{string.Concat(order.Select(_ => "---|"))}---|---|");
        foreach ((int i, Tally t) in waves)
        {
            double sec = t.Frames / (double)SimConstants.TickRate;
            Console.WriteLine($"| {i + 1} | {N(t.Groups.Values.Sum() / sec)} | {string.Join(" | ", order.Select(g => N(t.Groups.GetValueOrDefault(g) / sec)))} | {N(t.Busy / (double)t.Frames)} | {100 * t.Must / t.Frames}% |");
        }
        double all = waves.Values.Sum(t => t.Frames) / (double)SimConstants.TickRate;
        Console.WriteLine("most played, per second: " + string.Join(", ", waves.Values.SelectMany(t => t.Cues).GroupBy(c => c.Key).Select(g => (g.Key, N: g.Sum(c => c.Value) / all)).OrderByDescending(c => c.N).Take(18).Select(c => $"{c.Key} {N(c.N)}")));
        double total = waves.Values.Sum(t => t.Loud.Values.Sum());
        Console.WriteLine($"level {N(10 * Math.Log10(total / all))} dB, and who makes it: " + string.Join(", ", order.Select(g => (g, L: waves.Values.Sum(t => t.Loud.GetValueOrDefault(g)))).OrderByDescending(x => x.L).Select(x => $"{x.g} {N(10 * Math.Log10(Math.Max(1e-12, x.L / all)))} dB ({100 * x.L / total:0}%)")));
        if (wav != null && mix != null) { SfxSynth.WriteWav(wav, mix); Console.WriteLine($"wrote wave {wavWave + 1} to {Path.GetFullPath(wav)}"); }
        return sum.Runs.Any(r => r.Error != null) ? 1 : 0;
    }

    private static float[] Render(List<(int At, int Cue, float Db, float Pitch)> starts, float[]?[] pcm, int seconds)
    {
        var mix = new float[seconds * SfxSynth.SampleRate];
        foreach ((int at, int cue, float db, float pitch) in starts)
        {
            float[] s = pcm[cue]!;
            float gain = MathF.Pow(10f, db / 20f);
            int o = (int)((long)at * SfxSynth.SampleRate / SimConstants.TickRate);
            for (int i = 0; o + i < mix.Length && i * pitch < s.Length - 1; i++)
            {
                int k = (int)(i * pitch);
                float f = i * pitch - k;
                mix[o + i] += gain * (s[k] * (1f - f) + s[k + 1] * f);
            }
        }
        for (int i = 0; i < mix.Length; i++) mix[i] = Math.Clamp(mix[i], -1f, 1f); // as the speakers would
        return mix;
    }
}
