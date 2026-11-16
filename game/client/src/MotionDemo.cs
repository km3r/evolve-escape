using System;
using Evolve.Core.Input;
using Evolve.Core.Simulation;

namespace Evolve.Client;

/// <summary>
/// Art review input (M6 character movement): <c>--demo --motion-demo</c> drives every demo player through the same loop of
/// moves (run, stop, backpedal while aiming, strafe while aiming, dash, stop), each player <see cref="Offset"/> seconds
/// behind the one before, so one frame shows four different moves and a series of frames shows each move on every
/// character. The loop ends where it started. Client input only: the sim sees ordinary commands.
/// </summary>
public static class MotionDemo
{
    public const double Period = 6.6;
    public const double Offset = 1.65;
    /// <summary>Everyone first walks apart for this long (they spawn on top of each other), then starts the loop.</summary>
    public const double Spread = 0.55;
    private static readonly (float X, float Y)[] SpreadDir = [(-1f, 0.45f), (0.2f, 0.45f), (-1f, -0.8f), (0.2f, -0.8f)]; // a 2 x 2 grid, each loop's room clear

    // (start s, end s, move x, move y, aim x, aim y, dash)
    private static readonly (double From, double To, float Mx, float My, float Ax, float Ay, bool Dash)[] Steps =
    [
        (0.0, 0.7, 1f, 0f, 1f, 0f, false),    // run right, aiming along the move (forward run for gun holders too)
        (0.7, 1.5, 0f, 0f, 0f, 0f, false),    // stop
        (1.5, 2.2, -1f, 0f, 1f, 0f, false),   // backpedal left while aiming right
        (2.2, 2.8, 0f, 0f, 1f, 0f, false),    // stop, still aiming
        (2.8, 3.467, 0f, 1f, 1f, 0f, false),  // strafe up the screen while aiming right (4 u)
        (3.467, 3.52, 0f, -1f, 0f, 0f, true), // dash down (4 u): back to the start
        (3.52, Period, 0f, 0f, 0f, 0f, false), // idle; shown downed from DownFrom to DownTo (presentation only), then the revive
    ];

    /// <summary>The loop's downed stretch (seconds into the loop): the view draws the player as out (see <see cref="IsOut"/>).</summary>
    public const double DownFrom = 4.3, DownTo = 5.5;

    /// <summary>Art review: is player <paramref name="p"/> in the loop's downed stretch at this tick? The sim never hears of it.</summary>
    public static bool IsOut(int tick, int p)
    {
        double t = tick * (double)SimConstants.TickSeconds, start = Spread + 0.4 + p * Offset;
        if (t < start) return false;
        double local = (t - start) % Period;
        return local >= DownFrom && local < DownTo;
    }

    public static void Fill(int tick, PlayerCommand[] commands)
    {
        double t = tick * (double)SimConstants.TickSeconds;
        for (int p = 0; p < commands.Length; p++)
        {
            commands[p] = PlayerCommand.None;
            if (t < Spread)
            {
                commands[p] = new PlayerCommand(SpreadDir[p].X, SpreadDir[p].Y, 0f, 0f, 0u);
                continue;
            }
            double start = Spread + 0.4 + p * Offset;
            if (t < start) continue; // later players wait for their turn, then start the loop at its beginning
            double local = (t - start) % Period;
            foreach (var s in Steps)
            {
                if (local < s.From || local >= s.To) continue;
                commands[p] = new PlayerCommand(s.Mx, s.My, s.Ax, s.Ay, s.Dash ? (uint)CommandButtons.Dash : 0u);
                break;
            }
        }
    }

    /// <summary>
    /// Enemy review (<c>--enemy-demo</c>, M6 enemy movement): P1 walks a slow circle (half stick) for <see cref="CircleWalk"/>
    /// seconds, then stands for <see cref="CircleStand"/>, so chasers walk, turn, stop, idle and attack around it.
    /// </summary>
    public const double CircleWalk = 4.0, CircleStand = 2.5;

    public static void FillCircle(int tick, PlayerCommand[] commands)
    {
        double t = tick * (double)SimConstants.TickSeconds;
        for (int p = 0; p < commands.Length; p++) commands[p] = PlayerCommand.None;
        double local = t % (CircleWalk + CircleStand);
        if (local >= CircleWalk) return;
        double a = 0.6 * t; // heading turns 0.6 rad/s: a circle of ~5 u radius
        commands[0] = new PlayerCommand((float)(0.5 * Math.Cos(a)), (float)(0.5 * Math.Sin(a)), 0f, 0f, 0u);
    }
}
