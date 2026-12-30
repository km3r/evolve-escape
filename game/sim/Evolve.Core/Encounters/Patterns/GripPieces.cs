using System;
using System.Collections.Generic;
using Evolve.Core.Content;
using Evolve.Core.Effects;
using Evolve.Core.Enemies;
using Evolve.Core.Simulation;

namespace Evolve.Core.Encounters.Patterns;

public sealed record WithdrawParams
{
    /// <summary>Where it can come back (inline or a layout).</summary>
    public PointsRef Spots { get; init; } = PointsRef.Empty;
    /// <summary>Or areas: it comes up in the middle of the one nearest a player (<c>target/not-last</c>), wherever it left.</summary>
    public AreasRef Areas { get; init; } = new() { Inline = [] };
    /// <summary>Only spots this close to the one it left (0 = any): a claw stays on its own side.</summary>
    public float Reach { get; init; }
    /// <summary>Out of the fight for at least this long; longer while the fight keeps it out (<c>link.stages</c>).</summary>
    public int GoneFrames { get; init; } = 60;
    /// <summary>The warning on the spot where it comes back, and its hit.</summary>
    public Adaptive WindupFrames { get; init; } = 60f;
    public float Radius { get; init; } = 2f;
    public float Damage { get; init; } = 15f;
}

/// <summary>
/// <c>piece/withdraw</c>: the boss (or a part of one) goes where nothing reaches it, waits, and comes back at another spot after a
/// warning there. While the fight wants it out of the way (<c>link.stages</c>), it stays away. Outcome: <c>done</c>. Uses: the
/// Retriever's claws going over the side for a new grip, and its head coming up.
/// </summary>
public sealed class WithdrawPiece : PatternPiece<WithdrawParams>
{
    public override string Id => "piece/withdraw";
    public override IReadOnlyList<string> Outcomes { get; } = ["done"];

    private const int Gone = 0, Warn = 1; // Timer = frames gone; F0, F1 = the spot

    protected override void Validate(WithdrawParams p, ParamValidation v)
    {
        if (p.Spots.IsEmpty && p.Areas is { Layout: null, Inline: null or { Length: 0 } }) v.Error("spots", "needs at least one spot or area");
        if (p.GoneFrames < 0) v.Error("goneFrames", "must be >= 0");
        if (!(p.Radius > 0f) || p.Damage < 0f || p.Reach < 0f) v.Error("radius", "radius must be > 0; damage and reach >= 0");
    }

    protected override IEnumerable<int> WindupTicks(WithdrawParams p) => Ints(p.WindupFrames);

    protected override void Start(WithdrawParams p, ref PieceState s, IPatternContext ctx)
    {
        s.Timer = ctx.Away ? 0 : p.GoneFrames; // sent away by the fight already: only the warning is left
        ctx.SetUnderground(true);
    }

    protected override PieceResult Tick(WithdrawParams p, ref PieceState s, IPatternContext ctx)
    {
        ctx.Hold();
        if (s.Stage == Gone)
        {
            if (--s.Timer > 0 || ctx.SittingOut) return PieceResult.Running;
            (s.F0, s.F1) = p.Spots.IsEmpty ? Under(p, ctx) : Spot(p, ctx);
            ctx.Place(s.F0, s.F1);
            s.Tel0 = ctx.BeginTelegraph(TelegraphShape.Circle, 1f, 0f, p.Radius, 0f, (int)ctx.Resolve(p.WindupFrames));
            s.Stage = Warn;
            return PieceResult.Running;
        }
        if (!ctx.TelegraphReady(s.Tel0)) return PieceResult.Running;
        ctx.HitPlayersInTelegraph(s.Tel0, p.Damage, DamageKind.Hit);
        ctx.EndTelegraph(s.Tel0);
        ctx.SetUnderground(false);
        return PieceResult.Finish("done");
    }

    private static (float X, float Y) Under(WithdrawParams p, IPatternContext ctx)
    {
        if (!ctx.PickTarget("target/not-last", newChain: true, out float x, out float y, out _, out _)) return (ctx.X, ctx.Y);
        float best = float.MaxValue;
        (float, float) at = (ctx.X, ctx.Y);
        foreach (float[] r in p.Areas.Resolve(ctx.Layouts))
        {
            float d = Patterns.Areas.Distance(Patterns.Areas.Of(r), x, y);
            if (d < best) (best, at) = (d, ((r[0] + r[2]) / 2f, (r[1] + r[3]) / 2f));
        }
        return at;
    }

    private static (float X, float Y) Spot(WithdrawParams p, IPatternContext ctx)
    {
        float[][] all = p.Spots.Resolve(ctx.Layouts);
        float x = ctx.X, y = ctx.Y;
        // Any spot in reach but the one it left, at random; that one when it is the only one.
        int others = 0;
        for (int i = 0; i < all.Length; i++) if (Fits(all[i])) others++;
        if (others == 0) return Nearest();
        int pick = (int)(ctx.Random.NextFloat() * others);
        foreach (float[] c in all) if (Fits(c) && pick-- == 0) return (c[0], c[1]);
        return Nearest();

        bool Fits(float[] c)
        {
            float d = Distance(c);
            return d > 1f && (p.Reach <= 0f || d <= p.Reach);
        }
        float Distance(float[] c) => SimMath.Sqrt((c[0] - x) * (c[0] - x) + (c[1] - y) * (c[1] - y));
        (float, float) Nearest()
        {
            float best = float.MaxValue;
            (float, float) at = (x, y);
            foreach (float[] c in all) if (Distance(c) < best) (best, at) = (Distance(c), (c[0], c[1]));
            return at;
        }
    }
}

public sealed record HookParams
{
    public Adaptive WindupFrames { get; init; } = 45f;
    public float Width { get; init; } = 1f;
    public float Length { get; init; } = 16f;
    /// <summary>The leash gets this short, never shorter, by this much a second; it starts as long as it is when it catches.</summary>
    public float Radius { get; init; } = 5f;
    public float ReelSpeed { get; init; } = 3f;
    public int HoldFrames { get; init; } = 150;
    /// <summary>Damage to the holder that breaks it, as a share of its max HP. Damage it shrugs off at a phase's end counts too.</summary>
    public Adaptive BreakShare { get; init; } = 0.04f;
    /// <summary>Players on a leash at once in the whole fight; at that many it doesn't throw.</summary>
    public Adaptive MaxHeld { get; init; } = 1f;
    /// <summary>A freed player can't be caught again for this long.</summary>
    public int ImmuneFrames { get; init; } = 60;
    /// <summary>It waits up to this long for someone it may throw at (alone: until their dash is ready, too), then lets it be.</summary>
    public int WaitFrames { get; init; } = 90;
}

/// <summary>
/// <c>piece/hook</c>: a line at one player; the first one on it is put on a leash. They walk, aim and shoot, and may not get
/// further from the holder than the leash, which draws in slowly. A dash ends it, and so does enough damage to the holder from
/// anyone. It passes over players who are reviving, already on a leash or just freed, or standing in another part's lane. Outcomes:
/// <c>broken</c> (by damage), <c>escaped</c> (a dash, or time), <c>missed</c>, <c>none</c> (nobody to throw at). Uses: the
/// Retriever's claws.
/// </summary>
public sealed class HookPiece : PatternPiece<HookParams>
{
    public override string Id => "piece/hook";
    public override IReadOnlyList<string> Outcomes { get; } = ["broken", "escaped", "missed", "none"];

    private const int Wait = 0, Windup = 1, Holding = 2; // Links = the player held; F0 = the holder's hurt when it caught them

    protected override void Validate(HookParams p, ParamValidation v)
    {
        if (!(p.Width > 0f) || !(p.Length > 0f) || p.ReelSpeed < 0f) v.Error("length", "width and length must be > 0, reelSpeed >= 0");
        if (!(p.Radius >= 1.5f)) v.Error("radius", "must be at least 1.5: a leash, never a root");
        if (p.HoldFrames is < 1 or > 180) v.Error("holdFrames", "must be 1 to 180");
        foreach (float b in p.BreakShare.All) if (b is not (> 0f and <= 1f)) v.Error("breakShare", "must be above 0, at most 1");
        foreach (float n in p.MaxHeld.All) if (n < 1f) v.Error("maxHeld", "must be >= 1");
        if (p.ImmuneFrames < 0 || p.WaitFrames < 0) v.Error("immuneFrames", "must be >= 0");
    }

    protected override IEnumerable<int> WindupTicks(HookParams p) => Ints(p.WindupFrames);

    protected override void Start(HookParams p, ref PieceState s, IPatternContext ctx) => ctx.Hold();

    protected override PieceResult Tick(HookParams p, ref PieceState s, IPatternContext ctx)
    {
        ctx.Hold();
        switch (s.Stage)
        {
            case Wait:
                if (!ctx.HookTarget(p.Length, (int)ctx.Resolve(p.MaxHeld), out float tx, out float ty, out bool dashReady) || ctx.PlayerCount == 1 && !dashReady)
                    return s.Timer++ < p.WaitFrames ? PieceResult.Running : PieceResult.Finish("none");
                float dx = tx - ctx.X, dy = ty - ctx.Y, d = MathF.Max(1e-3f, SimMath.Sqrt(dx * dx + dy * dy));
                s.Tel0 = ctx.BeginTelegraph(TelegraphShape.Line, dx / d, dy / d, p.Length, p.Width, (int)ctx.Resolve(p.WindupFrames));
                s.Stage = Windup;
                return PieceResult.Running;
            case Windup:
                if (!ctx.TelegraphReady(s.Tel0)) return PieceResult.Running;
                s.Links = ctx.HookPlayer(s.Tel0, p.Radius, p.ReelSpeed, p.HoldFrames, p.ImmuneFrames);
                ctx.EndTelegraph(s.Tel0);
                s.Tel0 = -1;
                if (s.Links < 0) return PieceResult.Finish("missed");
                (s.Stage, s.F0) = (Holding, ctx.Hurt);
                ctx.PlayCue(EngineCues.Hooked, 0f);
                return PieceResult.Running;
            default:
                if (!ctx.Holds(s.Links)) return PieceResult.Finish("escaped");
                if (ctx.Hurt - s.F0 < ctx.MaxHp * ctx.Resolve(p.BreakShare)) return PieceResult.Running;
                ctx.Free(s.Links);
                ctx.PlayCue(EngineCues.HookBroken, 0f);
                return PieceResult.Finish("broken");
        }
    }

    protected override void Interrupt(HookParams p, ref PieceState s, IPatternContext ctx)
    {
        if (s.Stage == Holding) ctx.Free(s.Links);
        base.Interrupt(p, ref s, ctx);
    }
}

public sealed record RailParams
{
    /// <summary>The rail's two ends [x, y].</summary>
    public float[] From { get; init; } = [];
    public float[] To { get; init; } = [];
    /// <summary>Units a second. The enemy's own speed can stay 0, so nothing in the crowd shoves it.</summary>
    public float Speed { get; init; } = 2f;
}

/// <summary><c>behaviour/rail</c>: slide along a line, towards the point on it nearest the target. Movement only (the Retriever's head).</summary>
public sealed class RailBehaviour : EnemyBehaviour<RailParams>
{
    public override string Id => "behaviour/rail";

    protected override void Validate(RailParams p, ParamValidation v)
    {
        if (p.From.Length != 2 || p.To.Length != 2) v.Error("from", "from and to are [x, y]");
        if (!(p.Speed > 0f)) v.Error("speed", "must be > 0");
    }

    protected override void Tick(RailParams p, ref BehaviourState state, IEnemyContext ctx)
    {
        ctx.Hold();
        if (!ctx.TargetPlayer(out float tx, out float ty, out _)) return;
        float lx = p.To[0] - p.From[0], ly = p.To[1] - p.From[1], len2 = MathF.Max(1e-4f, lx * lx + ly * ly);
        float t = Math.Clamp(((tx - p.From[0]) * lx + (ty - p.From[1]) * ly) / len2, 0f, 1f);
        float dx = p.From[0] + lx * t - ctx.X, dy = p.From[1] + ly * t - ctx.Y, d = SimMath.Sqrt(dx * dx + dy * dy);
        float step = MathF.Min(p.Speed * SimConstants.TickSeconds, d - 0.2f);
        if (step > 0f) ctx.SlideTo(ctx.X + dx / d * step, ctx.Y + dy / d * step);
    }
}
