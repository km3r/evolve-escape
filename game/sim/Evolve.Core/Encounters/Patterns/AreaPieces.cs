using System;
using System.Collections.Generic;
using Evolve.Core.Content;
using Evolve.Core.Effects;
using Evolve.Core.Simulation;

namespace Evolve.Core.Encounters.Patterns;

// Pieces that work on areas of the arena (an arena layout's rectangles: islands, rooms, platforms).

/// <summary>Area helpers over the pattern context.</summary>
internal static class Areas
{
    public static ObjectiveArea Of(float[] r) => new(r[0], r[1], r[2], r[3]);

    /// <summary>Distance from a point to the area (0 inside).</summary>
    public static float Distance(ObjectiveArea a, float x, float y)
    {
        float dx = MathF.Max(0f, MathF.Max(a.MinX - x, x - a.MaxX)), dy = MathF.Max(0f, MathF.Max(a.MinY - y, y - a.MaxY));
        return SimMath.Sqrt(dx * dx + dy * dy);
    }

    public static bool Occupied(IPatternContext ctx, ObjectiveArea a)
    {
        for (int p = 0; p < SimConstants.MaxPlayers; p++)
            if (ctx.PlayerUpAt(p, out float x, out float y) && a.Contains(x, y)) return true;
        return false;
    }
}

public sealed record SinkAreasParams
{
    /// <summary>Every area, in a fixed order (an arena layout or inline rectangles).</summary>
    public AreasRef Areas { get; init; } = new() { Inline = [] };
    /// <summary>What a sunk area turns into.</summary>
    public string Feature { get; init; } = "feature/acid-flood";
    /// <summary>The sets it may sink, as area numbers.</summary>
    public int[][] Sets { get; init; } = [];
    public Adaptive WarnFrames { get; init; } = 90f;
    public int DownFrames { get; init; } = 480;
    public float? DamagePerTick { get; init; }
    /// <summary>At least this many areas stay dry, whatever else is under.</summary>
    public int MinDry { get; init; } = 3;
    /// <summary>A set with a player on it is this many times as likely.</summary>
    public float OccupiedWeight { get; init; } = 2f;
    /// <summary>After an area goes under, the boss starts nothing for this long.</summary>
    public int GraceFrames { get; init; } = 60;
    /// <summary>A channel that remembers the last set (as its number + 1), so it never comes twice in a row.</summary>
    public string Memory { get; init; } = "";
}

/// <summary>
/// <c>piece/sink-areas</c>: one of the listed sets of areas warns, goes under for a while and comes back. Never the last set
/// again, never an area where someone is being revived, never fewer than <c>minDry</c> dry ones. The boss walks on but
/// starts nothing else until <c>graceFrames</c> after they went under. Uses: Specimen Zero's islands.
/// Outcomes: <c>sunk</c>, <c>none</c> (no set was allowed).
/// </summary>
public sealed class SinkAreasPiece : PatternPiece<SinkAreasParams>
{
    public override string Id => "piece/sink-areas";
    public override IReadOnlyList<string> Outcomes { get; } = ["sunk", "none"];

    protected override void Validate(SinkAreasParams p, ParamValidation v)
    {
        if (!v.HasFeature(p.Feature)) v.Error("feature", $"unknown feature kind '{p.Feature}'");
        if (p.Sets.Length is < 1 or > 32) v.Error("sets", "needs 1-32 sets");
        foreach (int[] set in p.Sets)
        {
            if (set.Length == 0) v.Error("sets", "a set can't be empty");
            foreach (int a in set) if (a < 0 || p.Areas.Inline is float[][] all && a >= all.Length) v.Error("sets", $"no area {a}");
        }
        if (p.DownFrames < 1 || p.GraceFrames < 0 || p.MinDry < 1) v.Error("downFrames", "downFrames and minDry must be >= 1, graceFrames >= 0");
        if (p.DamagePerTick < 0f || !(p.OccupiedWeight > 0f)) v.Error("damagePerTick", "damagePerTick must be >= 0, occupiedWeight > 0");
        if (p.Memory != "" && !p.Memory.StartsWith("channel/", StringComparison.Ordinal)) v.Error("memory", "a channel/… ID");
    }

    protected override IEnumerable<int> WindupTicks(SinkAreasParams p) => Ints(p.WarnFrames);

    protected override void Start(SinkAreasParams p, ref PieceState s, IPatternContext ctx)
    {
        float[][] areas = p.Areas.Resolve(ctx.Layouts);
        int last = p.Memory != "" ? (int)ctx.Channel(p.Memory) - 1 : -1;
        Span<float> weight = stackalloc float[p.Sets.Length];
        float total = 0f;
        for (int i = 0; i < p.Sets.Length; i++) total += weight[i] = i == last ? 0f : Weight(p, p.Sets[i], areas, ctx);
        if (total <= 0f) return; // Stage 0: none
        int pick = -1;
        float r = ctx.Random.NextFloat() * total;
        for (int i = 0; i < p.Sets.Length; i++)
        {
            if (weight[i] <= 0f) continue;
            pick = i;
            if ((r -= weight[i]) < 0f) break;
        }
        int warn = (int)ctx.Resolve(p.WarnFrames);
        foreach (int a in p.Sets[pick]) ctx.AddFeature(p.Feature, areas[a][0], areas[a][1], areas[a][2], areas[a][3], warn, p.DownFrames, p.DamagePerTick);
        if (p.Memory != "") ctx.SetChannel(p.Memory, pick + 1, 0);
        s.Stage = 1;
        s.Timer = ctx.Scaling.AttackTelegraph(warn) + p.GraceFrames;
    }

    private static float Weight(SinkAreasParams p, int[] set, float[][] areas, IPatternContext ctx)
    {
        int dry = 0;
        bool occupied = false;
        for (int i = 0; i < areas.Length; i++)
        {
            ObjectiveArea a = Areas.Of(areas[i]);
            if (Array.IndexOf(set, i) < 0) { if (!ctx.Hazardous(a)) dry++; continue; }
            if (ctx.Hazardous(a) || ctx.ReviveIn(a)) return 0f;
            occupied |= Areas.Occupied(ctx, a);
        }
        foreach (int i in set) if (i >= areas.Length) return 0f;
        return dry < p.MinDry ? 0f : occupied ? p.OccupiedWeight : 1f;
    }

    protected override PieceResult Tick(SinkAreasParams p, ref PieceState s, IPatternContext ctx)
    {
        ctx.MoveAlongFlow();
        if (s.Stage == 0) return PieceResult.Finish("none");
        return --s.Timer > 0 ? PieceResult.Running : PieceResult.Finish("sunk");
    }

    protected override void Interrupt(SinkAreasParams p, ref PieceState s, IPatternContext ctx) => ctx.EndFeatures();
}

public sealed record AreaSpawnParams
{
    public string EnemyId { get; init; } = "";
    public AreasRef Areas { get; init; } = new() { Inline = [] };
    /// <summary>Alive at most (markers included); at the cap the outcome is <c>full</c>.</summary>
    public Adaptive MaxAlive { get; init; } = 1f;
    public Adaptive MarkerFrames { get; init; } = 45f;
}

/// <summary>
/// <c>piece/area-spawn</c>: grows an enemy in the middle of an area with no player on it: with two or more up the one farthest
/// from the team (so someone goes, or someone shoots), alone the nearest one. Areas that are under, or hold the boss or
/// another of the kind, don't count. It takes the wave's enemy HP. Uses: Specimen Zero's nests.
/// Outcomes: <c>grown</c>, <c>full</c> (at the cap, or no area was free).
/// </summary>
public sealed class AreaSpawnPiece : PatternPiece<AreaSpawnParams>
{
    public override string Id => "piece/area-spawn";
    public override IReadOnlyList<string> Outcomes { get; } = ["grown", "full"];

    protected override void Validate(AreaSpawnParams p, ParamValidation v)
    {
        if (!v.HasEnemy(p.EnemyId)) v.Error("enemyId", $"unknown enemy '{p.EnemyId}'");
        foreach (float n in p.MaxAlive.All) if (n < 1f) v.Error("maxAlive", "must be >= 1");
    }

    protected override IEnumerable<int> WindupTicks(AreaSpawnParams p) => Ints(p.MarkerFrames);

    protected override void Start(AreaSpawnParams p, ref PieceState s, IPatternContext ctx)
    {
        if (ctx.AliveOf(p.EnemyId) >= (int)ctx.Resolve(p.MaxAlive)) return; // Stage 0: full
        bool far = ctx.PlayersUp >= 2;
        float best = -1f;
        ObjectiveArea at = default;
        foreach (float[] r in p.Areas.Resolve(ctx.Layouts))
        {
            ObjectiveArea a = Areas.Of(r);
            if (ctx.Hazardous(a) || a.Contains(ctx.X, ctx.Y) || Areas.Occupied(ctx, a) || ctx.EnemyIn(p.EnemyId, a)) continue;
            float near = float.MaxValue;
            for (int q = 0; q < SimConstants.MaxPlayers; q++)
                if (ctx.PlayerUpAt(q, out float x, out float y)) near = MathF.Min(near, Areas.Distance(a, x, y));
            float score = far ? near : 1000f - near;
            if (score > best) (best, at) = (score, a);
        }
        if (best < 0f) return;
        int marker = (int)ctx.Resolve(p.MarkerFrames);
        ctx.SpawnChild(p.EnemyId, (at.MinX + at.MaxX) * 0.5f, (at.MinY + at.MaxY) * 0.5f, marker);
        s.Stage = 1;
        s.Timer = marker;
    }

    protected override PieceResult Tick(AreaSpawnParams p, ref PieceState s, IPatternContext ctx)
    {
        if (s.Stage == 0) return PieceResult.Finish("full");
        ctx.Hold();
        return --s.Timer > 0 ? PieceResult.Running : PieceResult.Finish("grown");
    }
}

public sealed record PhaseFeaturesParams
{
    /// <summary>The boss phase (0 = the first) that brings them.</summary>
    public int Phase { get; init; } = 1;
    public string Feature { get; init; } = "feature/acid-flood";
    public AreasRef Areas { get; init; } = new() { Inline = [] };
    /// <summary>Counted from the threshold, so the boss's breather can be the warning.</summary>
    public int WarnFrames { get; init; } = 120;
    public float? DamagePerTick { get; init; }
}

/// <summary>
/// <c>piece/phase-features</c> (director): crossing into a phase puts a feature on every listed area, warned from the
/// threshold on, for the rest of the wave. Uses: Specimen Zero's flood.
/// </summary>
public sealed class PhaseFeaturesPiece : DirectorPiece<PhaseFeaturesParams>
{
    public override string Id => "piece/phase-features";

    protected override void Validate(PhaseFeaturesParams p, ParamValidation v)
    {
        if (!v.HasFeature(p.Feature)) v.Error("feature", $"unknown feature kind '{p.Feature}'");
        if (p.Phase < 1) v.Error("phase", "must be >= 1");
        if (p.DamagePerTick < 0f) v.Error("damagePerTick", "must be >= 0");
    }

    protected override IEnumerable<int> WarningTicks(PhaseFeaturesParams p) => [p.WarnFrames];

    protected override void OnPhase(PhaseFeaturesParams p, DirectorPieceState s, IDirectorContext ctx, int phase, int previous)
    {
        if (phase < p.Phase || previous >= p.Phase) return;
        foreach (float[] r in p.Areas.Resolve(ctx.Layouts)) ctx.AddFeature(p.Feature, Areas.Of(r), p.WarnFrames, p.DamagePerTick);
    }
}
