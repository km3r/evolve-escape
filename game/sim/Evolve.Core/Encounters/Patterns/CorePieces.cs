using System;
using System.Collections.Generic;
using Evolve.Core.Content;
using Evolve.Core.Effects;
using Evolve.Core.Simulation;

namespace Evolve.Core.Encounters.Patterns;

public sealed record SweepBeamParams
{
    /// <summary><c>target</c> (the enemy's current target), <c>facing</c>, or a <c>target/…</c> selector.</summary>
    public string Aim { get; init; } = "target";
    public Adaptive WindupFrames { get; init; } = 40f;
    public float Radius { get; init; } = 12f;
    public float Width { get; init; } = 0.6f;
    public float Damage { get; init; } = 18f;
    /// <summary>Half the swept angle (degrees): 90 = a 180° sweep. Each beam turns twice this.</summary>
    public Adaptive HalfDegrees { get; init; } = 90f;
    /// <summary>Frames the beam takes to turn through its sector.</summary>
    public Adaptive Frames { get; init; } = 72f;
    /// <summary>Beams spread evenly around the body (2 = twin sweep, opposite beams). With 2+ the sector telegraph shows everything.</summary>
    public Adaptive Beams { get; init; } = 1f;
    /// <summary>
    /// The gap a threshold leaves when it cuts the sweep short: <c>none</c> (the runner's minimum) or <c>elapsed</c> (at least
    /// the frames the beam has turned so far; as coded for the Lockdown AI's sweep laser, Q-176 (b)).
    /// </summary>
    public string InterruptGap { get; init; } = "none";
}

/// <summary>
/// <c>piece/sweep-beam</c> (ADR-0004 §8): a sector telegraph (the whole swept area) plus each beam's start line; at impact
/// the sector clears and each beam (0.6 u bar from the body) turns through 2 × <c>halfDegrees</c> over <c>frames</c>, hitting
/// each player once per beam (one telegraph per beam, so hit-once keys are per beam). Beams pass through cover (as coded,
/// Q-176). Uses: the Warden's sweep and twin sweep; the Lockdown AI's sweep laser (Issue 9). Outcome: <c>done</c>.
/// </summary>
public sealed class SweepBeamPiece : PatternPiece<SweepBeamParams>, IPatternPiece
{
    public override string Id => "piece/sweep-beam";
    public override IReadOnlyList<string> Outcomes { get; } = ["done"];

    /// <summary><c>interruptGap: elapsed</c>: a threshold mid-turn leaves a gap of at least the frames turned (as coded).</summary>
    public int InterruptGap(object parameters, in PieceState s) => ((SweepBeamParams)parameters).InterruptGap == "elapsed" && s.Stage == 1 ? s.Timer : 0;

    private const int MaxBeams = 3; // Tel0 = the sector, Tel1..3 = beams

    protected override void Validate(SweepBeamParams p, ParamValidation v)
    {
        if (p.Aim is not ("target" or "facing") && !p.Aim.StartsWith("target/", StringComparison.Ordinal)) v.Error("aim", "target | facing | target/…");
        if (!(p.Radius > 0f) || !(p.Width > 0f)) v.Error("radius", "radius and width must be > 0");
        if (p.Damage < 0f) v.Error("damage", "must be >= 0");
        foreach (float b in p.Beams.All) if (b is < 1 or > MaxBeams || b != MathF.Floor(b)) v.Error("beams", $"whole numbers 1-{MaxBeams}");
        foreach (float f in p.Frames.All) if (f < 1) v.Error("frames", "must be >= 1");
        foreach (float h in p.HalfDegrees.All) if (h is <= 0f or > 180f) v.Error("halfDegrees", "must be in (0, 180]");
        if (p.InterruptGap is not ("none" or "elapsed")) v.Error("interruptGap", "none | elapsed");
    }

    protected override IEnumerable<int> WindupTicks(SweepBeamParams p) => Ints(p.WindupFrames);

    protected override void Start(SweepBeamParams p, ref PieceState s, IPatternContext ctx)
    {
        float aim = 0f;
        if (p.Aim == "facing") { (float fx, float fy) = ctx.Facing; aim = SimMath.Atan2(fy, fx); }
        else if (p.Aim == "target" ? ctx.TargetPlayer(out float px, out float py, out float d) : ctx.PickTarget(p.Aim, newChain: true, out px, out py, out d, out _)) aim = d > 1e-4f ? SimMath.Atan2(py - ctx.Y, px - ctx.X) : 0f;
        int beams = (int)ctx.Resolve(p.Beams);
        int windup = (int)ctx.Resolve(p.WindupFrames);
        bool many = beams >= 2;
        float half = ctx.Resolve(p.HalfDegrees) * MathF.PI / 180f;
        float step = 2f * MathF.PI / beams;
        // The sector shows the whole danger area (2+ beams: everything); beams start at the near edge.
        s.Tel0 = ctx.BeginTelegraph(TelegraphShape.Arc, SimMath.Cos(aim), SimMath.Sin(aim), p.Radius, many ? MathF.PI : half, windup);
        s.F0 = aim - half;
        s.F1 = 2f * half;
        for (int k = 0; k < beams; k++)
        {
            // The opposite beam uses the exact negation of the first one's direction (bit-identical to the twin sweep as coded).
            (float dx, float dy) = k == 0 ? (SimMath.Cos(s.F0), SimMath.Sin(s.F0))
                : k * 2 == beams ? (-SimMath.Cos(s.F0), -SimMath.Sin(s.F0))
                : (SimMath.Cos(s.F0 + k * step), SimMath.Sin(s.F0 + k * step));
            s.SetTel(1 + k, ctx.BeginTelegraph(TelegraphShape.Line, dx, dy, p.Radius, p.Width, windup));
        }
        // Presentation: where each beam starts and which way it turns.
        ctx.SetTelegraphSweep(s.Tel0, s.F0, s.F1, beams);
        for (int k = 0; k < beams; k++) ctx.SetTelegraphSweep(s.Tel(1 + k), k == 0 ? s.F0 : s.F0 + k * step, s.F1);
        s.Count = beams;
        s.Links = (int)ctx.Resolve(p.Frames);
        s.Stage = 0;
    }

    protected override PieceResult Tick(SweepBeamParams p, ref PieceState s, IPatternContext ctx)
    {
        ctx.Hold();
        if (s.Stage == 0)
        {
            if (!ctx.TelegraphReady(s.Tel0)) return PieceResult.Running;
            ctx.EndTelegraph(s.Tel0);
            s.Tel0 = -1;
            s.Stage = 1;
            s.Timer = 0;
            return PieceResult.Running;
        }
        int total = s.Links;
        float t = Math.Min(1f, ++s.Timer / (float)total);
        float angle = s.F0 + s.F1 * t;
        float step = 2f * MathF.PI / s.Count;
        for (int k = 0; k < s.Count; k++)
        {
            float a = k == 0 ? angle : angle + k * step;
            int tel = s.Tel(1 + k);
            ctx.MoveTelegraph(tel, ctx.X, ctx.Y, SimMath.Cos(a), SimMath.Sin(a));
            ctx.HitPlayersInTelegraph(tel, p.Damage, DamageKind.Hit);
        }
        if (s.Timer < total) return PieceResult.Running;
        for (int k = 0; k < s.Count; k++) { ctx.EndTelegraph(s.Tel(1 + k)); s.SetTel(1 + k, -1); }
        return PieceResult.Finish("done");
    }
}

public sealed record RamChargeParams
{
    /// <summary>The first link's selector (a new chain).</summary>
    public string Target { get; init; } = "target/not-last";
    /// <summary>Later links' selector.</summary>
    public string ChainTarget { get; init; } = "target/spread";
    public Adaptive WindupFrames { get; init; } = 45f;
    public Adaptive ChainWindupFrames { get; init; } = 30f;
    public Adaptive Links { get; init; } = 1f;
    public float Speed { get; init; } = 16f;
    public float Width { get; init; } = 2.4f;
    public float MaxLength { get; init; } = 26f;
    public float Damage { get; init; } = 28f;
    /// <summary>At the stop, a probe ahead of the body breaks cover it touches (the outcome is then <c>cover</c>).</summary>
    public bool BreaksCover { get; init; } = true;
    public float ProbeOffset { get; init; } = 0.6f;
    public float ProbeRadius { get; init; } = 0.7f;
    /// <summary>A lane shorter than <c>maxLength</c> − this ended at a wall.</summary>
    public float WallTolerance { get; init; } = 0.1f;
    /// <summary>The lane also ends where the body would stop at something low (an engine, a hole), which shots pass over.</summary>
    public bool StopsAtLow { get; init; }
}

/// <summary>
/// <c>piece/ram-charge</c> (ADR-0004 §8): a lane telegraph from the body to the first shot-blocking wall or cover
/// (≤ <c>maxLength</c> − body radius), then a dash along it at <c>speed</c> (ignores slows), hitting each player within body
/// reach once per link. A chain of <c>links</c> re-aims after each link (<c>chainWindupFrames</c>) with no recovery between.
/// Outcomes (the last link's): <c>wall</c>, <c>cover</c> (it broke cover), <c>none</c> (full length). Uses: the Warden's ram
/// charge; any charger boss (a mini-boss bull, a biome-3 drill).
/// </summary>
public sealed class RamChargePiece : PatternPiece<RamChargeParams>, IPatternPiece
{
    public override string Id => "piece/ram-charge";
    public override IReadOnlyList<string> Outcomes { get; } = ["wall", "cover", "none"];

    private const int Windup = 0, Charging = 1, NoTarget = 2;

    /// <summary>As coded: a threshold mid-charge leaves a gap of at least the frames the charge had left.</summary>
    public int InterruptGap(object parameters, in PieceState s) => s.Stage == Charging ? s.Timer : 0;

    protected override void Validate(RamChargeParams p, ParamValidation v)
    {
        if (!p.Target.StartsWith("target/", StringComparison.Ordinal)) v.Error("target", "a target/… selector");
        if (!p.ChainTarget.StartsWith("target/", StringComparison.Ordinal)) v.Error("chainTarget", "a target/… selector");
        if (!(p.Speed > 0f) || !(p.Width > 0f) || !(p.MaxLength > 0f)) v.Error("speed", "speed, width and maxLength must be > 0");
        if (p.Damage < 0f) v.Error("damage", "must be >= 0");
        foreach (float l in p.Links.All) if (l < 1 || l != MathF.Floor(l)) v.Error("links", "whole numbers >= 1");
        if (p.ProbeRadius < 0f || p.WallTolerance < 0f) v.Error("probeRadius", "probeRadius and wallTolerance must be >= 0");
    }

    protected override IEnumerable<int> WindupTicks(RamChargeParams p)
    {
        foreach (int w in Ints(p.WindupFrames)) yield return w;
        foreach (int w in Ints(p.ChainWindupFrames)) yield return w;
    }

    protected override void Start(RamChargeParams p, ref PieceState s, IPatternContext ctx)
    {
        if (!ctx.PickTarget(p.Target, newChain: true, out float x, out float y, out float d, out _))
        {
            s.Stage = NoTarget;
            return;
        }
        Aim(p, ref s, ctx, x, y, d, (int)ctx.Resolve(p.Links), (int)ctx.Resolve(p.WindupFrames));
    }

    private static void Aim(RamChargeParams p, ref PieceState s, IPatternContext ctx, float px, float py, float d, int links, int windup)
    {
        s.F0 = d > 1e-4f ? (px - ctx.X) / d : 1f;
        s.F1 = d > 1e-4f ? (py - ctx.Y) / d : 0f;
        s.F2 = MathF.Max(1f, ctx.RayLength(s.F0, s.F1, p.MaxLength) - ctx.Radius);
        if (p.StopsAtLow) s.F2 = MathF.Max(1f, ctx.BodyReach(s.F0, s.F1, s.F2));
        s.Tel0 = ctx.BeginTelegraph(TelegraphShape.Line, s.F0, s.F1, s.F2, p.Width, windup);
        s.Links = links;
        s.Stage = Windup;
    }

    protected override PieceResult Tick(RamChargeParams p, ref PieceState s, IPatternContext ctx)
    {
        switch (s.Stage)
        {
            case NoTarget:
                return PieceResult.Finish("none");
            case Windup:
                ctx.Hold();
                if (!ctx.TelegraphReady(s.Tel0)) return PieceResult.Running;
                s.Stage = Charging;
                s.Timer = Math.Max(1, (int)MathF.Ceiling(s.F2 / p.Speed * SimConstants.TickRate));
                return PieceResult.Running;
            default:
                ctx.MoveDirection(s.F0, s.F1, p.Speed, dash: true);
                ctx.HitPlayersNearBody(s.Tel0, ctx.Radius + p.Width * 0.5f, p.Damage, DamageKind.Hit); // as the body passes
                if (--s.Timer > 0) return PieceResult.Running;
                ctx.EndTelegraph(s.Tel0);
                s.Tel0 = -1;
                bool wall = s.F2 < p.MaxLength - p.WallTolerance;
                bool cover = wall && p.BreaksCover
                             && ctx.BreakCover(ctx.X + s.F0 * (ctx.Radius + p.ProbeOffset), ctx.Y + s.F1 * (ctx.Radius + p.ProbeOffset), p.ProbeRadius);
                if (s.Links > 1 && ctx.PickTarget(p.ChainTarget, newChain: false, out float x, out float y, out float d, out _))
                {
                    Aim(p, ref s, ctx, x, y, d, s.Links - 1, (int)ctx.Resolve(p.ChainWindupFrames));
                    return PieceResult.Running;
                }
                return PieceResult.Finish(cover ? "cover" : wall ? "wall" : "none");
        }
    }
}

public sealed record StripeFieldParams
{
    /// <summary>The player whose quadrant the stripes cover (a <c>target/…</c> selector).</summary>
    public string Target { get; init; } = "target/nearest";
    /// <summary>The feature kind each band is.</summary>
    public string Feature { get; init; } = EngineFeatures.LiveFloor;
    /// <summary>The quadrant starts this far from the arena's centre lines (clear of a centre boss).</summary>
    public float CoreClearance { get; init; } = 2f;
    public float StripeWidth { get; init; } = 2.5f;
    /// <summary>The safe lanes between bands (and at the quadrant's edges).</summary>
    public float LaneWidth { get; init; } = 2f;
    public Adaptive WarnFrames { get; init; } = 60f;
    public int LiveFrames { get; init; } = 180;
    public float DamagePerTick { get; init; } = 6f;
    /// <summary>The boss while the bands are there: <c>hold</c>, or <c>walk</c> (it keeps coming but starts nothing).</summary>
    public string Move { get; init; } = "hold";
}

/// <summary>
/// <c>piece/stripe-field</c> (ADR-0004 §8): hazard bands (<c>feature/live-floor</c>) across the target's quadrant of the arena,
/// horizontal, with safe lanes between and at the edges (≥ 2 u), clear of the centre. The bands warn, go live, then end; the
/// piece holds the boss until they are done (the attack's lockout, as coded), so nothing else starts meanwhile. A threshold
/// ends the bands (as coded: the Meltdown threshold ended them). Bands hurt enemies too, with no kill credit (the kind's
/// rule). Uses: the Lockdown AI's live floor; any boss that zones a quadrant (a biome-2 coolant flood).
/// Outcome: <c>done</c>.
/// </summary>
public sealed class StripeFieldPiece : PatternPiece<StripeFieldParams>, IPatternPiece
{
    public override string Id => "piece/stripe-field";
    public override IReadOnlyList<string> Outcomes { get; } = ["done"];

    /// <summary>As coded: a threshold during the bands leaves a gap of the frames they had left.</summary>
    public int InterruptGap(object parameters, in PieceState s) => ((StripeFieldParams)parameters).Move == "walk" ? 0 : s.Timer;

    protected override void Validate(StripeFieldParams p, ParamValidation v)
    {
        if (!p.Target.StartsWith("target/", StringComparison.Ordinal)) v.Error("target", "a target/… selector");
        if (!v.HasFeature(p.Feature)) v.Error("feature", $"unknown feature kind '{p.Feature}'");
        if (p.StripeWidth <= 0f || p.LaneWidth < 2f) v.Error("laneWidth", "stripes > 0; safe lanes at least 2 u");
        if (p.Move is not ("hold" or "walk")) v.Error("move", "hold or walk");
        if (p.CoreClearance < 0f || p.LiveFrames < 1 || p.DamagePerTick < 0f) v.Error("liveFrames", "coreClearance >= 0, liveFrames >= 1, damagePerTick >= 0");
    }

    protected override IEnumerable<int> WindupTicks(StripeFieldParams p) => Ints(p.WarnFrames);

    protected override void Start(StripeFieldParams p, ref PieceState s, IPatternContext ctx)
    {
        s.Timer = 0;
        if (!ctx.PickTarget(p.Target, newChain: true, out float px, out float py, out _, out _)) return;
        (float hw, float hd) = ctx.ArenaHalfSize;
        float c = p.CoreClearance;
        float x0 = px >= 0f ? c : -hw, x1 = px >= 0f ? hw : -c; // the target's quadrant, clear of the centre
        float y0 = py >= 0f ? c : -hd, y1 = py >= 0f ? hd : -c;
        int warn = (int)ctx.Resolve(p.WarnFrames);
        for (float y = y0 + p.LaneWidth; y + p.StripeWidth <= y1 - p.LaneWidth + 1e-3f; y += p.StripeWidth + p.LaneWidth)
            ctx.AddFeature(p.Feature, x0, y, x1, y + p.StripeWidth, warn, p.LiveFrames, p.DamagePerTick);
        s.Timer = warn + p.LiveFrames;
    }

    protected override PieceResult Tick(StripeFieldParams p, ref PieceState s, IPatternContext ctx)
    {
        if (p.Move == "walk") ctx.MoveAlongFlow();
        else ctx.Hold();
        if (--s.Timer > 0) return PieceResult.Running; // the floor is live; nothing else meanwhile
        return PieceResult.Finish("done");
    }

    protected override void Interrupt(StripeFieldParams p, ref PieceState s, IPatternContext ctx) => ctx.EndFeatures();
}
