using System;
using Evolve.Core.Effects;
using Evolve.Core.Simulation;

namespace Evolve.Core.Enemies;

/// <summary>Where shots have to be aimed so they and a walking target meet.</summary>
internal static class Aim
{
    /// <summary>The spot the target reaches when a shot of this speed, fired after the delay, does (two steps of guessing are close enough).</summary>
    public static (float X, float Y) Ahead(float fromX, float fromY, float x, float y, float vx, float vy, float speed, float delay)
    {
        float ax = x, ay = y;
        for (int i = 0; i < 2; i++)
        {
            float dx = ax - fromX, dy = ay - fromY, t = delay + SimMath.Sqrt(dx * dx + dy * dy) / speed;
            (ax, ay) = (x + vx * t, y + vy * t);
        }
        return (ax, ay);
    }
}

public sealed record ScreenParams
{
    /// <summary>It stands this far from the player, on the line to the enemy it covers.</summary>
    public float StandOff { get; init; } = 3f;
    /// <summary>Covers the nearest other enemy at least this far from the player; with none it walks at the player.</summary>
    public float CoverFrom { get; init; } = 4f;
    /// <summary>How fast the shield turns after the player: slower than somebody runs round it.</summary>
    public float TurnDegreesPerSecond { get; init; } = 90f;
}

/// <summary>
/// <c>behaviour/screen</c> (Riot Guard): movement only. Gets between its target and the enemy behind it and holds its shield
/// (<see cref="Content.EnemyShieldDef"/>) toward the target, turning slowly. List an attack after it.
/// </summary>
public sealed class ScreenBehaviour : EnemyBehaviour<ScreenParams>
{
    public override string Id => "behaviour/screen";

    protected override void Validate(ScreenParams p, ParamValidation v)
    {
        if (!(p.StandOff > 0f) || !(p.CoverFrom >= p.StandOff)) v.Error("coverFrom", "needs 0 < standOff <= coverFrom");
        if (!(p.TurnDegreesPerSecond > 0f)) v.Error("turnDegreesPerSecond", "must be > 0");
    }

    protected override void Tick(ScreenParams p, ref BehaviourState s, IEnemyContext ctx)
    {
        if (!ctx.TargetPlayer(out float px, out float py, out float d)) return;
        Turn(p, ref s, ctx, (px - ctx.X) / MathF.Max(d, 1e-4f), (py - ctx.Y) / MathF.Max(d, 1e-4f));
        if (ctx.NearestAlly(out float ax, out float ay, out _))
        {
            float ox = ax - px, oy = ay - py, away = SimMath.Sqrt(ox * ox + oy * oy);
            if (away >= p.CoverFrom)
            {
                float gx = px + ox / away * p.StandOff, gy = py + oy / away * p.StandOff, dx = gx - ctx.X, dy = gy - ctx.Y;
                if (dx * dx + dy * dy < 0.1f) { ctx.Hold(); return; }
                if (ctx.ClearShot(gx, gy))
                {
                    ctx.MoveDirection(dx, dy, ctx.WalkSpeed);
                    return;
                }
            }
        }
        ctx.MoveAlongFlow();
    }

    private static void Turn(ScreenParams p, ref BehaviourState s, IEnemyContext ctx, float dirX, float dirY)
    {
        if (s.DirX == 0f && s.DirY == 0f) (s.DirX, s.DirY) = (dirX, dirY);
        float step = p.TurnDegreesPerSecond * MathF.PI / 180f * SimConstants.TickSeconds;
        float cos = s.DirX * dirX + s.DirY * dirY, cross = s.DirX * dirY - s.DirY * dirX;
        if (cos >= SimMath.Cos(step)) (s.DirX, s.DirY) = (dirX, dirY);
        else
        {
            float a = cross >= 0f ? step : -step, c = SimMath.Cos(a), sn = SimMath.Sin(a);
            (s.DirX, s.DirY) = (s.DirX * c - s.DirY * sn, s.DirX * sn + s.DirY * c);
        }
        ctx.FaceShield(s.DirX, s.DirY);
    }
}
