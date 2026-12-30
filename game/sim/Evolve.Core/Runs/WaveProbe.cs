using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using Evolve.Core.Content;
using Evolve.Core.Effects;
using Evolve.Core.Encounters;
using Evolve.Core.Replay;
using Evolve.Core.Simulation;

namespace Evolve.Core.Runs;

/// <summary>One wave of one bot run, as <see cref="WaveProbe"/> saw it. Shares are of one player's max HP, averaged over the team.</summary>
public sealed record WaveSample(int Slot, string Wave, float Seconds, bool Won, float HpBars, int Downs, int Kills)
{
    /// <summary>Waves with something to guard: how often one stopped, how long nothing ran, how long at least one stood still,
    /// the HP they lost (in whole engines), and the share of player time spent within 4 u of one.</summary>
    public int Stops { get; init; }
    public float StillSeconds { get; init; }
    public float SlowSeconds { get; init; }
    public float EnginesLost { get; init; }
    public float NearShare { get; init; }
    public bool Guarded { get; init; }
    /// <summary>Kills that were a push over an open edge, and kills by the floor (girders, acid): nobody's.</summary>
    public int PushedOver { get; init; }
    public int FloorKills { get; init; }
    /// <summary>A boss that sits down on things: how often it did, and how often it was knocked off.</summary>
    public int Sits { get; init; }
    public int KnockedOff { get; init; }
    /// <summary>A boss with a hook: how often it caught someone, and how often damage to it freed them.</summary>
    public int Hooks { get; init; }
    public int HooksBroken { get; init; }
}

/// <summary>
/// What a sweep needs to know about each wave, not the whole run (<c>run --by-wave</c>): length, health lost, downs, and how
/// the guarding went. Reads the world after every step and changes nothing, except that <c>godUntil</c> switches god mode off
/// when the run reaches that biome, so a later biome can be measured with the builds bots really bring there.
/// </summary>
public sealed class WaveProbe(string? godUntil = null)
{
    private const float Near = 4f;
    private readonly ConcurrentBag<(ulong Seed, WaveSample Sample)> _samples = [];

    public IReadOnlyList<WaveSample> Samples => [.. _samples.OrderBy(x => x.Seed).ThenBy(x => x.Sample.Slot).Select(x => x.Sample)];

    public Action Watch(RunSession session)
    {
        World w = session.World;
        int stoppedCue = w.Content.CueIndex(EngineCues.EngineStopped);
        int overCue = w.Content.CueIndex(EngineCues.PushedOver), satCue = w.Content.CueIndex(EngineCues.SatDown), offCue = w.Content.CueIndex(EngineCues.KnockedOff);
        int hookCue = w.Content.CueIndex(EngineCues.Hooked), freeCue = w.Content.CueIndex(EngineCues.HookBroken);
        int sits = 0, knocked = 0, hooks = 0, broken = 0;
        var hp = new float[SimConstants.MaxPlayers];
        bool god = godUntil != null, open = false;
        if (god) session.Console("god all on");
        int slot = 0, start = 0, downs = 0, kills = 0, stops = 0, still = 0, slow = 0, near = 0, seen = 0, over = 0, floor = 0;
        float bars = 0f, engines = 0f;
        float[] engineHp = [];
        string wave = "";
        return () =>
        {
            if (god && w.Run?.BiomeId == godUntil) { god = false; session.Console("god all off"); }
            if (!open && !w.InBreak && w.Wave is WaveView begin && begin.Status == ObjectiveStatus.Running)
            {
                (open, slot, wave, start) = (true, w.Run?.WaveIndex ?? 0, begin.Id, w.Tick);
                (downs, kills, stops, still, slow, near, seen, bars, engines, engineHp) = (0, 0, 0, 0, 0, 0, 0, 0f, 0f, []);
                (over, floor, sits, knocked, hooks, broken) = (0, 0, 0, 0, 0, 0);
                for (int p = 0; p < hp.Length; p++) hp[p] = w.IsActive(p) ? w.Hp(p) : 0f;
            }
            if (!open) return;
            for (int p = 0; p < w.Setup.PlayerCount; p++)
            {
                float now = w.IsOut(p) ? 0f : w.Hp(p);
                if (now < hp[p]) bars += (hp[p] - now) / w.MaxHp(p);
                hp[p] = now;
                if (w.IsOut(p) || w.Guarded.Count == 0) continue;
                (float x, float y) = w.Position(p);
                seen++;
                if (w.Guarded.Any(g => g.Edge(x, y).Distance <= Near)) near++;
            }
            if (w.Guarded.Count > 0)
            {
                int running = w.Guarded.Count(g => g.Running);
                if (running == 0) still++;
                if (running < w.Guarded.Count) slow++;
                if (engineHp.Length != w.Guarded.Count) engineHp = [.. w.Guarded.Select(g => g.Hp)];
                for (int i = 0; i < engineHp.Length; i++)
                {
                    if (w.Guarded[i].Hp < engineHp[i]) engines += (engineHp[i] - w.Guarded[i].Hp) / w.Guarded[i].MaxHp;
                    engineHp[i] = w.Guarded[i].Hp;
                }
            }
            bool ended = false, won = false;
            foreach (SimEvent e in w.Events)
            {
                if (e.Type == SimEventType.Kill) { kills++; if (e.Owner < 0) floor++; }
                else if (e.Type == SimEventType.Cue && overCue >= 0 && e.Flags == overCue) { over++; if (e.Owner < 0) floor--; }
                else if (e.Type == SimEventType.Cue && satCue >= 0 && e.Flags == satCue) { if (w.BossBar?.EnemyId == e.EntityId) sits++; }
                else if (e.Type == SimEventType.Cue && offCue >= 0 && e.Flags == offCue) knocked++;
                else if (e.Type == SimEventType.Cue && hookCue >= 0 && e.Flags == hookCue) hooks++;
                else if (e.Type == SimEventType.Cue && freeCue >= 0 && e.Flags == freeCue) broken++;
                else if (e.Type == SimEventType.PlayerOut && e.Amount <= 0f) downs++;
                else if (e.Type == SimEventType.Cue && e.Flags == stoppedCue) stops++;
                else if (e.Type == SimEventType.WaveEnd && e.Amount <= 1f) (ended, won) = (true, w.Run == null ? e.Amount > 0f : w.SlotOutcomes[slot].Result == SlotResult.Cleared);
            }
            if (!ended && w.Run?.Phase == RunPhase.Lost) ended = true;
            if (!ended && w.Run == null && w.Wave?.Status is ObjectiveStatus.Success or ObjectiveStatus.Failed) (ended, won) = (true, w.Wave?.Status == ObjectiveStatus.Success);
            if (!ended) return;
            open = false;
            _samples.Add((w.Setup.Seed, new WaveSample(slot, wave, (w.Tick - start) / (float)SimConstants.TickRate, won, bars / w.Setup.PlayerCount, downs, kills)
            {
                Guarded = seen > 0, Stops = stops, StillSeconds = still / (float)SimConstants.TickRate, SlowSeconds = slow / (float)SimConstants.TickRate,
                PushedOver = over, FloorKills = floor, Sits = sits, KnockedOff = knocked, Hooks = hooks, HooksBroken = broken, EnginesLost = engines, NearShare = seen > 0 ? near / (float)seen : 0f,
            }));
        };
    }

    private static float Median(IEnumerable<float> xs)
    {
        float[] s = [.. xs.Order()];
        return s.Length == 0 ? 0f : s.Length % 2 == 1 ? s[s.Length / 2] : (s[s.Length / 2 - 1] + s[s.Length / 2]) / 2f;
    }

    public string ToMarkdown()
    {
        var sb = new StringBuilder("| Slot | Wave | Seen | Won | Median s (10–90%) | Health bars lost | Downs | Kills | Pushed over | By the floor | Stops | None running s | One stopped s | Engines' HP lost | Time by an engine |\n|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|\n");
        foreach (var g in Samples.GroupBy(s => (s.Slot, s.Wave)).OrderBy(g => g.Key.Slot).ThenBy(g => g.Key.Wave, StringComparer.Ordinal))
        {
            float[] secs = [.. g.Select(s => s.Seconds).Order()];
            bool guard = g.Any(s => s.Guarded);
            sb.AppendLine(string.Create(CultureInfo.InvariantCulture, $"| {g.Key.Slot + 1} | {g.Key.Wave} | {g.Count()} | {g.Count(s => s.Won)} | {Median(secs):0.0} ({secs[secs.Length / 10]:0}–{secs[secs.Length * 9 / 10]:0}) | {g.Average(s => s.HpBars):0.00} | {g.Average(s => s.Downs):0.00} | {g.Average(s => s.Kills):0} | {100f * g.Sum(s => s.PushedOver) / Math.Max(1, g.Sum(s => s.Kills)):0}% | {100f * g.Sum(s => s.FloorKills) / Math.Max(1, g.Sum(s => s.Kills)):0}% | ")
                + (guard ? string.Create(CultureInfo.InvariantCulture, $"{g.Average(s => s.Stops):0.0} | {g.Average(s => s.StillSeconds):0.0} | {g.Average(s => s.SlowSeconds):0.0} | {g.Average(s => s.EnginesLost):0.0} | {g.Average(s => s.NearShare) * 100f:0}% |") : g.Any(s => s.Sits > 0) ? string.Create(CultureInfo.InvariantCulture, $" sat down {g.Average(s => s.Sits):0.0}, knocked off {100f * g.Sum(s => s.KnockedOff) / g.Sum(s => s.Sits):0}% | | | | |") : g.Any(s => s.Hooks > 0) ? string.Create(CultureInfo.InvariantCulture, $" hooked {g.Average(s => s.Hooks):0.0}, freed by damage {100f * g.Sum(s => s.HooksBroken) / g.Sum(s => s.Hooks):0}% | | | | |") : " | | | | |"));
        }
        return sb.ToString();
    }
}
