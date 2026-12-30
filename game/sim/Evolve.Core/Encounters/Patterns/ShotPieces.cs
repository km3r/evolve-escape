using System;
using System.Collections.Generic;
using Evolve.Core.Content;
using Evolve.Core.Effects;
using Evolve.Core.Enemies;
using Evolve.Core.Simulation;

namespace Evolve.Core.Encounters.Patterns;

public sealed record BulletVolleyParams
{
    public string Target { get; init; } = "target/nearest";
    public Adaptive WindupFrames { get; init; } = 36f;
    public Adaptive Bullets { get; init; } = 7f;
    /// <summary>The fan's full angle (at least 2 bullets); 360 = all round, evenly spaced.</summary>
    public float SpreadDegrees { get; init; } = 70f;
    public Adaptive Volleys { get; init; } = 1f;
    /// <summary>Frames between volleys. Every other volley is turned half a step, so it fills the gaps; the rays show it first, so this holds the telegraph floor.</summary>
    public int VolleyGapFrames { get; init; } = 30;
    public float Speed { get; init; } = 7f;
    public float Range { get; init; } = 14f;
    public float Damage { get; init; } = 8f;
    public DamageKind Kind { get; init; } = DamageKind.Hit;
    public float BulletRadius { get; init; } = 0.25f;
    /// <summary>How far the warning rays reach.</summary>
    public float ShowLength { get; init; } = 7f;
}

/// <summary>
/// <c>piece/bullet-volley</c>: rays show where the bullets will go, then a fan at the target or a ring all round, once or
/// several times. The aim locks when the rays appear. Uses: Specimen Zero's spit fan and spore burst. Outcome: <c>done</c>.
/// </summary>
public sealed class BulletVolleyPiece : PatternPiece<BulletVolleyParams>
{
    public override string Id => "piece/bullet-volley";
    public override IReadOnlyList<string> Outcomes { get; } = ["done"];

    protected override void Validate(BulletVolleyParams p, ParamValidation v)
    {
        if (!p.Target.StartsWith("target/", StringComparison.Ordinal)) v.Error("target", "a target/… selector");
        foreach (float n in p.Bullets.All) if (n is < 2 or > 24) v.Error("bullets", "must be 2-24");
        foreach (float n in p.Volleys.All) if (n is < 1 or > 6) v.Error("volleys", "must be 1-6");
        if (!(p.SpreadDegrees > 0f) || p.SpreadDegrees > 360f) v.Error("spreadDegrees", "must be 1-360");
        if (!(p.Speed > 0f) || !(p.Range > 0f) || !(p.BulletRadius > 0f) || !(p.ShowLength > 0f)) v.Error("speed", "speed, range, bulletRadius and showLength must be > 0");
        if (p.Damage < 0f) v.Error("damage", "must be >= 0");
    }

    protected override IEnumerable<int> WindupTicks(BulletVolleyParams p)
    {
        foreach (int w in Ints(p.WindupFrames)) yield return w;
        foreach (float n in p.Volleys.All) if (n > 1f) { yield return p.VolleyGapFrames; break; }
    }

    /// <summary>Half the angle between the outer rays; all round, the last ray sits one step before the first.</summary>
    private static float Half(BulletVolleyParams p, int n) => (p.SpreadDegrees >= 360f ? 360f * (n - 1) / n : p.SpreadDegrees) * MathF.PI / 360f;

    protected override void Start(BulletVolleyParams p, ref PieceState s, IPatternContext ctx)
    {
        float aim = ctx.PickTarget(p.Target, newChain: true, out float x, out float y, out _, out _) ? SimMath.Atan2(y - ctx.Y, x - ctx.X) : 0f;
        s.F0 = aim;
        int n = (int)ctx.Resolve(p.Bullets);
        s.Count = (int)ctx.Resolve(p.Volleys);
        s.Tel0 = ctx.BeginTelegraph(TelegraphShape.Fan, SimMath.Cos(aim), SimMath.Sin(aim), p.ShowLength, Half(p, n), (int)ctx.Resolve(p.WindupFrames), n);
        s.Links = n; // the ray count shown is the bullet count fired
    }

    protected override PieceResult Tick(BulletVolleyParams p, ref PieceState s, IPatternContext ctx)
    {
        ctx.Hold();
        if (!ctx.TelegraphReady(s.Tel0) || --s.Timer > 0) return PieceResult.Running;
        int n = s.Links;
        float half = Half(p, n), step = 2f * half / (n - 1);
        for (int i = 0; i < n; i++)
        {
            float a = s.F0 - half + i * step;
            ctx.FireBullet(s.Tel0, SimMath.Cos(a), SimMath.Sin(a), p.Speed, p.Damage, (int)(p.Range / p.Speed * SimConstants.TickRate), p.Kind, p.BulletRadius);
        }
        if (--s.Count <= 0)
        {
            ctx.EndTelegraph(s.Tel0);
            s.Tel0 = -1;
            return PieceResult.Finish("done");
        }
        s.F0 += (s.Stage++ % 2 == 0 ? step : -step) * 0.5f;
        ctx.MoveTelegraph(s.Tel0, ctx.X, ctx.Y, SimMath.Cos(s.F0), SimMath.Sin(s.F0));
        s.Timer = p.VolleyGapFrames;
        return PieceResult.Running;
    }
}

public sealed record LobVolleyParams
{
    /// <summary>Who gets a lob; <c>target/spread</c> gives each one to someone else.</summary>
    public string Target { get; init; } = "target/spread";
    public Adaptive Count { get; init; } = 1f;
    public Adaptive WindupFrames { get; init; } = 30f;
    /// <summary>In the air, landing circle showing.</summary>
    public int FlightFrames { get; init; } = 60;
    public float Radius { get; init; } = 1.75f;
    public float Damage { get; init; } = 14f;
    public DamageKind Kind { get; init; } = DamageKind.Hit;
    /// <summary>0 = the hit's radius.</summary>
    public float PoolRadius { get; init; }
    public int PoolFrames { get; init; } = 180;
    public float PoolDamage { get; init; } = 4f;
    /// <summary>Nobody standing in another boss's lane or sweep gets a lob (fights with two bosses).</summary>
    public bool AvoidLanes { get; init; }
}

/// <summary>
/// <c>piece/lob-volley</c>: after a wind-up, one lob per target at where they stand now; each hits where it lands and leaves a
/// pool. The boss is free again as soon as they fly (the data's <c>wait</c> is its recovery). Uses: Specimen Zero's lob
/// rain. Outcome: <c>done</c>.
/// </summary>
public sealed class LobVolleyPiece : PatternPiece<LobVolleyParams>
{
    public override string Id => "piece/lob-volley";
    public override IReadOnlyList<string> Outcomes { get; } = ["done"];

    protected override void Validate(LobVolleyParams p, ParamValidation v)
    {
        if (!p.Target.StartsWith("target/", StringComparison.Ordinal)) v.Error("target", "a target/… selector");
        foreach (float n in p.Count.All) if (n is < 1 or > 6) v.Error("count", "must be 1-6");
        if (!(p.Radius > 0f) || p.PoolRadius < 0f) v.Error("radius", "radius must be > 0, poolRadius >= 0");
        if (p.Damage < 0f || p.PoolDamage < 0f || p.PoolFrames < 0) v.Error("damage", "damage, poolDamage and poolFrames must be >= 0 (0 frames = no pool)");
    }

    protected override IEnumerable<int> WindupTicks(LobVolleyParams p)
    {
        foreach (int w in Ints(p.WindupFrames)) yield return w;
        yield return p.FlightFrames; // the landing circle is a warning of its own
    }

    protected override void Start(LobVolleyParams p, ref PieceState s, IPatternContext ctx)
    {
        float dx = 1f, dy = 0f;
        if (ctx.TargetPlayer(out float x, out float y, out float d) && d > 1e-4f) (dx, dy) = ((x - ctx.X) / d, (y - ctx.Y) / d);
        s.Tel0 = ctx.BeginTelegraph(TelegraphShape.Line, dx, dy, ctx.Radius + 1f, 0.4f, (int)ctx.Resolve(p.WindupFrames)); // the lean, not a danger area: nothing hits there
    }

    protected override PieceResult Tick(LobVolleyParams p, ref PieceState s, IPatternContext ctx)
    {
        ctx.Hold();
        if (!ctx.TelegraphReady(s.Tel0)) return PieceResult.Running;
        ctx.EndTelegraph(s.Tel0);
        s.Tel0 = -1;
        int n = (int)ctx.Resolve(p.Count);
        for (int i = 0; i < n; i++)
            if (ctx.PickTarget(p.Target, newChain: i == 0, out float x, out float y, out _, out _) && !(p.AvoidLanes && ctx.InOtherBossLane(x, y)))
                ctx.LobAt(x, y, p.Radius, p.FlightFrames, p.Damage, p.Kind, p.PoolRadius > 0f ? p.PoolRadius : p.Radius, p.PoolFrames, p.PoolDamage);
        return PieceResult.Finish("done");
    }
}
