namespace Evolve.Core.Simulation;

/// <summary>Telegraph shapes (style guide §7): a line/rect (lunge, sniper), a circle (slam, burst), an arc (sweep), a fan of rays (spread).</summary>
public enum TelegraphShape : byte { Line, Circle, Arc, Fan }

/// <summary>
/// A shown danger area. Its shape is the true hit area: attack damage only lands inside it, and only from
/// <see cref="ImpactTick"/> on, which is always at least the telegraph floor (24 ticks) after <see cref="StartTick"/>.
/// Line: from (X, Y) along (DirX, DirY) for <see cref="Length"/>, <see cref="Width"/> wide.
/// Circle: radius <see cref="Length"/> around (X, Y). Arc: radius <see cref="Length"/>, half-angle <see cref="Width"/> (radians) around the direction.
/// Fan: <see cref="Count"/> rays of <see cref="Length"/>, spread over ±<see cref="Width"/> radians.
/// </summary>
/// <summary>How a telegraph reads (M1 playtest C7): a tracking laser builds toward the shot, then locks.</summary>
public enum TelegraphPhase : byte { Normal, Tracking, Locked }

public struct TelegraphState
{
    /// <summary>Presentation phase; never changes timing or damage.</summary>
    public TelegraphPhase Phase;
    public int Id;
    public int EnemyId;
    public TelegraphShape Shape;
    public float X, Y, DirX, DirY;
    public float Length, Width;
    public int Count;
    /// <summary>Presentation only (not hashed, never changes a hit): an expanding ring's radius now (0 = not a ring). Set at
    /// the ring's start radius during its wind-up and by every ring hit check while it travels.</summary>
    public float Ring;
    /// <summary>Presentation only (not hashed, never changes a hit): a sweep. <see cref="SweepFrom"/> = the angle (radians, x
    /// right, y up) a beam starts at, <see cref="SweepTurn"/> = how far it turns (signed: + counter-clockwise; 0 = not a
    /// sweep), <see cref="SweepBeams"/> = beams spread evenly around (2 = a twin sweep: the second starts opposite). Set on
    /// the sweep's sector during its wind-up and on each beam, so the decal can show which way it travels (G4) and the whole
    /// area one sweep covers (G3).</summary>
    public float SweepFrom, SweepTurn;
    public int SweepBeams;
    /// <summary>Presentation only (not hashed): something flies from (<see cref="FromX"/>, <see cref="FromY"/>) to the shape
    /// in the last <see cref="AirTicks"/> ticks before impact: a lob, or the enemy itself leaping. 0 = nothing does.</summary>
    public float FromX, FromY;
    public int AirTicks;
    public int StartTick, ImpactTick;
    /// <summary>Attack-token bookkeeping (G23): which enemy type + behaviour slot holds it, on which player; -1 = none.</summary>
    public int TokenKey, TokenTarget;

    public readonly float Progress(int tick) =>
        ImpactTick <= StartTick ? 1f : System.Math.Clamp((tick - StartTick) / (float)(ImpactTick - StartTick), 0f, 1f);

    /// <summary>True if a circle (a player) at (px, py) with radius r overlaps the shape.</summary>
    public readonly bool Contains(float px, float py, float r)
    {
        float dx = px - X, dy = py - Y;
        switch (Shape)
        {
            case TelegraphShape.Circle:
                return dx * dx + dy * dy < (Length + r) * (Length + r);
            case TelegraphShape.Line:
            {
                float along = dx * DirX + dy * DirY, across = -dx * DirY + dy * DirX;
                return along > -r && along < Length + r && System.MathF.Abs(across) < Width / 2f + r;
            }
            case TelegraphShape.Arc:
            {
                float d2 = dx * dx + dy * dy;
                if (d2 > (Length + r) * (Length + r)) return false;
                if (d2 < r * r) return true;
                float d = SimMath.Sqrt(d2);
                float cos = (dx * DirX + dy * DirY) / d;
                float slack = SimMath.Asin(System.MathF.Min(1f, r / d)); // the player's body can poke in
                return SimMath.Acos(System.Math.Clamp(cos, -1f, 1f)) <= Width + slack;
            }
            default:
                return false; // fans are drawn only; their bullets do the damage
        }
    }
}
