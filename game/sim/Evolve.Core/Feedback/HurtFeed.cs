using System;
using System.Collections.Generic;
using Evolve.Core.Simulation;

namespace Evolve.Core.Feedback;

/// <summary>How a hit on a player shows (<c>presentation/feedback.json</c> "hurt"); presentation only.</summary>
public sealed record HurtDef
{
    /// <summary>The red flash on the character (flash reduction: none).</summary>
    public float FlashSeconds { get; init; } = 0.2f;
    /// <summary>How long a direction mark stays.</summary>
    public float MarkSeconds { get; init; } = 0.7f;
    /// <summary>How long the HP-lost number stays after the last hit it counts.</summary>
    public float NumberSeconds { get; init; } = 0.9f;
    /// <summary>Hits this close together share one number.</summary>
    public float MergeSeconds { get; init; } = 0.4f;
    /// <summary>Hits from within this angle of a live mark refresh it instead of adding one.</summary>
    public float MergeDegrees { get; init; } = 40f;
    /// <summary>A hit for this share of max HP shows at full strength; smaller ones are fainter.</summary>
    public float FullAtShare { get; init; } = 0.15f;
    /// <summary>The faintest a mark gets.</summary>
    public float MinStrength { get; init; } = 0.5f;
    /// <summary>1P: also glow at the screen edge on that side (2P+ keeps it at the character: the edges are shared).</summary>
    public bool EdgeGlow { get; init; } = true;
    public string? Notes { get; init; }
}

/// <summary>Where a hit came from: the angle (radians, sim axes) toward it, or no direction (a hazard underfoot).</summary>
public readonly record struct HurtMark(float Angle, bool Directed, float Strength, double At);

/// <summary>HP lost in the current run of hits.</summary>
public readonly record struct HurtNumber(float Total, double First, double Last);

/// <summary>
/// Turns hurt events into what the HUD draws per player: direction marks (merged by angle) and one HP-lost total per run
/// of hits, so a swarm or a hazard tick reads as one growing number, not a stream. Engine-free.
/// </summary>
public sealed class HurtFeed(HurtDef def)
{
    private readonly List<HurtMark>[] _marks = [[], [], [], []];
    private readonly HurtNumber?[] _numbers = new HurtNumber?[SimConstants.MaxPlayers];

    public HurtDef Def { get; } = def;

    public void Add(int slot, float amount, float maxHp, float dx, float dy, double now)
    {
        if (slot is < 0 or >= SimConstants.MaxPlayers || amount <= 0f) return;
        float strength = Math.Clamp(amount / MathF.Max(1f, maxHp * Def.FullAtShare), Def.MinStrength, 1f);
        bool directed = dx != 0f || dy != 0f;
        float angle = directed ? SimMath.Atan2(dy, dx) : 0f;
        List<HurtMark> marks = _marks[slot];
        marks.RemoveAll(m => now - m.At >= Def.MarkSeconds);
        int same = marks.FindIndex(m => m.Directed == directed && (!directed || MathF.Abs(MathF.IEEERemainder(m.Angle - angle, MathF.Tau)) <= Def.MergeDegrees * MathF.PI / 180f));
        if (same >= 0) marks[same] = new HurtMark(angle, directed, MathF.Max(strength, marks[same].Strength), now);
        else marks.Add(new HurtMark(angle, directed, strength, now));
        _numbers[slot] = _numbers[slot] is HurtNumber n && now - n.Last < Def.MergeSeconds ? n with { Total = n.Total + amount, Last = now } : new HurtNumber(amount, now, now);
    }

    /// <summary>The live marks of a player with their opacity now: full for the first third, then fading.</summary>
    public IEnumerable<(HurtMark Mark, float Alpha)> Marks(int slot, double now)
    {
        foreach (HurtMark m in _marks[slot])
        {
            float t = (float)((now - m.At) / Def.MarkSeconds);
            if (t is >= 0f and < 1f) yield return (m, m.Strength * (t < 1f / 3f ? 1f : 1f - (t - 1f / 3f) * 1.5f));
        }
    }

    /// <summary>The HP-lost number to show now and its age share (0 = just hit, 1 = gone), or null.</summary>
    public (HurtNumber Number, float Age)? Number(int slot, double now) =>
        _numbers[slot] is HurtNumber n && now - n.Last < Def.NumberSeconds ? (n, (float)((now - n.Last) / Def.NumberSeconds)) : null;
}
