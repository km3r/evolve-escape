using System;
using System.Collections.Generic;
using Evolve.Core.Content;
using Evolve.Core.Effects;
using Evolve.Core.Simulation;

namespace Evolve.Core.Encounters.Patterns;

public sealed record DockParams
{
    /// <summary>The feature kind it sits down at (one that is on in this arena).</summary>
    public string Feature { get; init; } = "";
    /// <summary>A player this close to one makes it choose another (2 players and up).</summary>
    public float HoldRadius { get; init; } = 3f;
    /// <summary>The lane to it: warning, width, speed and hit.</summary>
    public Adaptive WindupFrames { get; init; } = 45f;
    public float Width { get; init; } = 2.4f;
    public float Speed { get; init; } = 14f;
    public float Damage { get; init; } = 24f;
    /// <summary>It gives up walking to a clear lane after this long (then <c>none</c>).</summary>
    public int WalkFrames { get; init; } = 180;
    public Adaptive SitFrames { get; init; } = 480f;
    /// <summary>Damage that knocks it off, as a share of its max HP.</summary>
    public Adaptive KnockShare { get; init; } = 0.1f;
    /// <summary>After this many sits in a row nobody broke, <see cref="EasedShare"/> of that damage is enough.</summary>
    public int EaseAfter { get; init; } = 2;
    public float EasedShare { get; init; } = 0.5f;
    /// <summary>Each sit broken in a row makes the next need this much more, up to <see cref="HardenCap"/> times; a sit nobody breaks ends the row.</summary>
    public float Harden { get; init; }
    public float HardenCap { get; init; } = 1.75f;
    /// <summary>A channel that remembers the sits nobody broke (below 0: the sits broken in a row).</summary>
    public string? Memory { get; init; }
    /// <summary>Channels it shows while it sits: how far along it is, and how close to falling off (both 0-1).</summary>
    public string? TimeChannel { get; init; }
    public string? DamageChannel { get; init; }
}

/// <summary>
/// <c>piece/dock</c>: the boss picks one of the arena's features (the one the team isn't at; the nearest when all are held), warns a
/// lane to it, runs in, and sits down against it. Enough damage while it sits knocks it off. Outcomes: <c>knocked</c>,
/// <c>timeout</c> (nobody broke it), <c>none</c> (no feature, or no way there). It never enters the feature: the model leans
/// over it. Uses: the Foreman and the lift's engines.
/// </summary>
public sealed class DockPiece : PatternPiece<DockParams>
{
    public override string Id => "piece/dock";
    public override IReadOnlyList<string> Outcomes { get; } = ["knocked", "timeout", "none"];

    // Links = the feature it chose (index in the list of those that are on); Timer = frames in this stage; F0, F1 = the lane's
    // direction; F2 = its length; F3 = HP when it sat down.
    private const int Walk = 0, Windup = 1, Run = 2, Sit = 3, Nowhere = 4;
    private const float Gap = 0.05f;

    protected override void Validate(DockParams p, ParamValidation v)
    {
        if (!v.HasFeature(p.Feature)) v.Error("feature", $"unknown feature kind '{p.Feature}'");
        if (!(p.Speed > 0f) || !(p.Width > 0f)) v.Error("speed", "speed and width must be > 0");
        if (p.Damage < 0f || p.HoldRadius < 0f) v.Error("damage", "damage and holdRadius must be >= 0");
        foreach (float f in p.SitFrames.All) if (f < 1f) v.Error("sitFrames", "must be >= 1");
        foreach (float k in p.KnockShare.All) if (k is not (> 0f and <= 1f)) v.Error("knockShare", "must be above 0, at most 1");
        if (p.EasedShare is not (> 0f and <= 1f)) v.Error("easedShare", "must be above 0, at most 1");
        if (p.Harden < 0f || p.HardenCap < 1f) v.Error("harden", "harden must be >= 0, hardenCap >= 1");
        if (p.WalkFrames < 0) v.Error("walkFrames", "must be >= 0");
    }

    protected override IEnumerable<int> WindupTicks(DockParams p) => Ints(p.WindupFrames);

    protected override void Start(DockParams p, ref PieceState s, IPatternContext ctx)
    {
        IReadOnlyList<ObjectiveArea> all = ctx.FeaturesOn(p.Feature);
        s.Links = Choose(p, all, ctx);
        s.Stage = s.Links < 0 ? Nowhere : Walk;
        if (s.Links >= 0) TryLane(p, ref s, ctx, all[s.Links]);
    }

    /// <summary>Free ones first (nobody close), of those the ones it can run straight at, of those the one furthest from the team.
    /// Walls in every way, or all held: the nearest.</summary>
    private static int Choose(DockParams p, IReadOnlyList<ObjectiveArea> all, IPatternContext ctx)
    {
        int best = -1;
        float bestScore = float.MinValue;
        for (int i = 0; i < all.Count; i++)
        {
            float team = 0f, near = float.MaxValue;
            for (int slot = 0; slot < SimConstants.MaxPlayers; slot++)
            {
                if (!ctx.PlayerUpAt(slot, out float x, out float y)) continue;
                float d = Edge(all[i], x, y).Distance;
                team += d;
                near = MathF.Min(near, d);
            }
            float away = Edge(all[i], ctx.X, ctx.Y).Distance;
            bool free = near > p.HoldRadius, clear = Lane(ctx, all[i], out _, out _, out _);
            float score = (free ? 2000f : 0f) + (clear ? 1000f : 0f) + (free && clear ? team : -away);
            if (score > bestScore) (best, bestScore) = (i, score);
        }
        return best;
    }

    private static (float X, float Y, float Distance) Edge(in ObjectiveArea a, float x, float y)
    {
        float ex = Math.Clamp(x, a.MinX, a.MaxX), ey = Math.Clamp(y, a.MinY, a.MaxY), dx = ex - x, dy = ey - y;
        return (ex, ey, SimMath.Sqrt(dx * dx + dy * dy));
    }

    /// <summary>The straight way to its side, and whether the body fits all along it.</summary>
    private static bool Lane(IPatternContext ctx, in ObjectiveArea a, out float dx, out float dy, out float length)
    {
        (float ex, float ey, float d) = Edge(a, ctx.X, ctx.Y);
        if (d < 1e-3f) (ex, ey, d) = ((a.MinX + a.MaxX) / 2f, (a.MinY + a.MaxY) / 2f, 1f);
        (dx, dy, length) = ((ex - ctx.X) / d, (ey - ctx.Y) / d, MathF.Max(0f, d - ctx.Radius - Gap));
        return length <= 0.5f || ctx.BodyReach(dx, dy, length) >= length - 0.3f;
    }

    /// <summary>Warn the lane if the body fits all the way there.</summary>
    private static bool TryLane(DockParams p, ref PieceState s, IPatternContext ctx, in ObjectiveArea a)
    {
        if (!Lane(ctx, a, out float dx, out float dy, out float length)) return false;
        (s.F0, s.F1, s.F2) = (dx, dy, length);
        s.Tel0 = ctx.BeginTelegraph(TelegraphShape.Line, dx, dy, MathF.Max(1f, length), p.Width, (int)ctx.Resolve(p.WindupFrames));
        s.Stage = Windup;
        return true;
    }

    protected override PieceResult Tick(DockParams p, ref PieceState s, IPatternContext ctx)
    {
        switch (s.Stage)
        {
            case Nowhere:
                return PieceResult.Finish("none");
            case Walk:
            {
                IReadOnlyList<ObjectiveArea> all = ctx.FeaturesOn(p.Feature);
                if (s.Links >= all.Count || s.Timer++ >= p.WalkFrames) return PieceResult.Finish("none");
                if (s.Timer % 15 == 0) s.Links = Choose(p, all, ctx); // it may see another one by now
                if (TryLane(p, ref s, ctx, all[s.Links])) { ctx.Hold(); return PieceResult.Running; }
                (float ex, float ey, float d) = Edge(all[s.Links], ctx.X, ctx.Y);
                float back = (ctx.Radius + 0.4f) / MathF.Max(d, 1e-3f);
                ctx.MoveToPoint(ex + (ctx.X - ex) * back, ey + (ctx.Y - ey) * back);
                return PieceResult.Running;
            }
            case Windup:
                ctx.Hold();
                if (!ctx.TelegraphReady(s.Tel0)) return PieceResult.Running;
                (s.Stage, s.Timer) = (Run, (int)MathF.Ceiling(s.F2 / p.Speed * SimConstants.TickRate));
                return PieceResult.Running;
            case Run:
                ctx.HitPlayersNearBody(s.Tel0, ctx.Radius + p.Width * 0.5f, p.Damage, DamageKind.Hit);
                if (s.Timer-- > 0) { ctx.MoveDirection(s.F0, s.F1, p.Speed, dash: true); return PieceResult.Running; }
                ctx.Hold();
                ctx.EndTelegraph(s.Tel0);
                (s.Tel0, s.Stage, s.Timer, s.F3) = (-1, Sit, 0, ctx.Hp);
                ctx.PlayCue(EngineCues.SatDown, 0f);
                return PieceResult.Running;
            default:
            {
                ctx.Hold();
                float misses = p.Memory != null ? ctx.Channel(p.Memory) : 0f;
                float need = ctx.MaxHp * ctx.Resolve(p.KnockShare) * (p.EaseAfter > 0 && misses >= p.EaseAfter ? p.EasedShare : misses < 0f ? MathF.Min(p.HardenCap, 1f - p.Harden * misses) : 1f);
                float taken = s.F3 - ctx.Hp, total = ctx.Resolve(p.SitFrames);
                s.Timer++;
                // Two frames each, so they end by themselves however the sit ends.
                if (p.TimeChannel != null) ctx.SetChannel(p.TimeChannel, Math.Clamp(s.Timer / total, 0.01f, 1f), 2);
                if (p.DamageChannel != null) ctx.SetChannel(p.DamageChannel, Math.Clamp(taken / need, 0f, 1f), 2);
                bool knocked = taken >= need;
                if (!knocked && s.Timer < total) return PieceResult.Running;
                if (p.TimeChannel != null) ctx.SetChannel(p.TimeChannel, 0f, 1);
                if (p.DamageChannel != null) ctx.SetChannel(p.DamageChannel, 0f, 1);
                if (p.Memory != null) ctx.SetChannel(p.Memory, knocked ? p.Harden > 0f ? MathF.Min(misses, 0f) - 1f : 0f : MathF.Max(misses, 0f) + 1f, 0);
                if (knocked) ctx.PlayCue(EngineCues.KnockedOff, 0f);
                return PieceResult.Finish(knocked ? "knocked" : "timeout");
            }
        }
    }
}

public sealed record PlaceFeaturesParams
{
    public required string Feature { get; init; }
    /// <summary>Their centres by the run's player count: alone, two or three players, four (empty = the one before).</summary>
    public required PointsRef Solo { get; init; }
    public PointsRef Team { get; init; } = PointsRef.Empty;
    public PointsRef Four { get; init; } = PointsRef.Empty;
    public float Width { get; init; } = 5f;
    public float Depth { get; init; } = 3.6f;
    /// <summary>Crossing into this phase (0 = the first) takes the one nearest the boss away; 0 = never.</summary>
    public int RemoveInPhase { get; init; }
    /// <summary>It is marked for this long first, counted from the threshold, so the boss's breather can be the warning.</summary>
    public int RemoveFrames { get; init; } = 120;
}

/// <summary>
/// <c>piece/place-features</c> (director): puts a feature on spots that depend on the player count when the fight starts, and can
/// take the one nearest the boss away in a later phase. Outcome <c>removed</c>. Uses: the engines the Foreman sits on, and the
/// one it wears. State: I0 = how many, I1 = the one going (+1), I2 = frames left.
/// </summary>
public sealed class PlaceFeaturesPiece : DirectorPiece<PlaceFeaturesParams>
{
    public override string Id => "piece/place-features";
    public override IReadOnlyList<string> Outcomes { get; } = ["removed"];

    protected override void Validate(PlaceFeaturesParams p, ParamValidation v)
    {
        if (!v.HasFeature(p.Feature)) v.Error("feature", $"unknown feature kind '{p.Feature}'");
        if (p.Solo.IsEmpty) v.Error("solo", "needs at least one spot");
        if (!(p.Width > 0f) || !(p.Depth > 0f)) v.Error("width", "width and depth must be > 0");
        if (p.RemoveInPhase < 0) v.Error("removeInPhase", "must be >= 0");
    }

    protected override IEnumerable<int> WarningTicks(PlaceFeaturesParams p) => p.RemoveInPhase > 0 ? [p.RemoveFrames] : [];

    private static List<ObjectiveArea> Spots(PlaceFeaturesParams p, IDirectorContext ctx)
    {
        PointsRef at = ctx.PlayerCount >= 4 && !p.Four.IsEmpty ? p.Four : ctx.PlayerCount >= 2 && !p.Team.IsEmpty ? p.Team : p.Solo;
        var list = new List<ObjectiveArea>();
        foreach (float[] c in at.Resolve(ctx.Layouts)) list.Add(new ObjectiveArea(c[0] - p.Width / 2f, c[1] - p.Depth / 2f, c[0] + p.Width / 2f, c[1] + p.Depth / 2f));
        return list;
    }

    protected override void Start(PlaceFeaturesParams p, DirectorPieceState s, IDirectorContext ctx)
    {
        List<ObjectiveArea> all = Spots(p, ctx);
        s.I[0] = all.Count;
        ctx.SetFeatures(p.Feature, all, [], default);
    }

    protected override void OnPhase(PlaceFeaturesParams p, DirectorPieceState s, IDirectorContext ctx, int phase, int previous)
    {
        if (p.RemoveInPhase == 0 || phase < p.RemoveInPhase || previous >= p.RemoveInPhase) return;
        List<ObjectiveArea> all = Spots(p, ctx);
        int best = 0;
        float bestD = float.MaxValue;
        for (int i = 0; i < all.Count; i++)
        {
            float dx = (all[i].MinX + all[i].MaxX) / 2f - ctx.BossX, dy = (all[i].MinY + all[i].MaxY) / 2f - ctx.BossY, d = dx * dx + dy * dy;
            if (d < bestD) (best, bestD) = (i, d);
        }
        (s.I[1], s.I[2]) = (best + 1, Math.Max(1, p.RemoveFrames));
        ctx.SetFeatures(p.Feature, all, [all[best]], default);
    }

    protected override void Update(PlaceFeaturesParams p, DirectorPieceState s, IDirectorContext ctx, bool phaseChanged)
    {
        if (s.I[2] <= 0 || --s.I[2] > 0) return;
        List<ObjectiveArea> all = Spots(p, ctx);
        all.RemoveAt(s.I[1] - 1);
        ctx.SetFeatures(p.Feature, all, [], default);
        ctx.Emit("removed");
    }
}
