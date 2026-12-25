using System;
using System.Linq;
using Evolve.Core.Content;
using Evolve.Core.Encounters;
using Evolve.Core.Replay;
using Evolve.Core.Simulation;

namespace Evolve.Core.Runs;

/// <summary>
/// N1 Issue 13: start a boss fight directly, optionally in a later phase (the client's <c>--boss &lt;id&gt; --phase n</c>, its
/// self-test, and tools). The fight is the boss's own wave (<c>wave-type/boss</c> whose <c>params.boss</c> or <c>partners</c> names it), in that
/// wave's arena. A later phase is entered through the recorded debug command <c>boss phase n</c> once the boss is in (the
/// same hook the golden suite's per-phase cases use), so it replays and is deterministic; nothing in the sim changes.
/// </summary>
public static class BossStart
{
    /// <summary>The boss's wave (the first by ID if several fight it), or null if no wave does.</summary>
    public static string? WaveFor(ContentSet content, string bossId) =>
        content.WaveList.Where(w => w.ObjectiveParams is BossWaveParams p && (p.Boss == bossId || p.Partners.Any(x => x.Boss == bossId)))
                        .Select(w => w.Def.Id).OrderBy(id => id, StringComparer.Ordinal).FirstOrDefault();

    /// <summary>The boss's phase count (0 = not a boss).</summary>
    public static int Phases(ContentSet content, string bossId) =>
        content.HasEnemy(bossId) ? content.Enemy(bossId).Boss?.Phases.Length ?? 0 : 0;

    /// <summary>Why <paramref name="bossId"/> / <paramref name="phase"/> can't start, or null.</summary>
    public static string? Problem(ContentSet content, string bossId, int phase)
    {
        int phases = Phases(content, bossId);
        if (phases == 0)
            return $"'{bossId}' is not a boss (known: {string.Join(", ", content.EnemyList.Where(e => e.Boss != null).Select(e => e.Id))})";
        if (WaveFor(content, bossId) == null) return $"no wave fights '{bossId}' (a wave-type/boss wave with params.boss = it)";
        if (phase < 1 || phase > phases) return $"'{bossId}' has phases 1-{phases}, not {phase}";
        return null;
    }

    /// <summary>A setup for the boss's wave in its arena (the caller adds players, weapons, characters).</summary>
    public static WorldSetup Setup(ContentSet content, string bossId, WorldSetup? baseSetup = null)
    {
        string wave = WaveFor(content, bossId) ?? throw new ArgumentException(Problem(content, bossId, 1));
        return (baseSetup ?? new WorldSetup { PlayerCount = 1 }) with { Wave = wave, Arena = content.Wave(wave).Def.Arena, Run = null, Enemies = [] };
    }

    /// <summary>
    /// Call after each step until it returns true: once the boss is in, a phase above 1 is entered with <c>boss phase n</c>
    /// (recorded). True when done (phase 1 needs nothing), false while the boss hasn't arrived yet.
    /// </summary>
    public static bool TryEnterPhase(RunSession session, int phase)
    {
        if (session.World.BossBar is not { } bar) return false;
        if (phase <= 1 || bar.Phase + 1 >= phase) return true;
        return session.Console($"boss phase {phase}").Ok;
    }
}
