using System;

namespace Evolve.Core.Simulation;

/// <summary>
/// Walking-skeleton world (M0 Issue 2): four player slots that move on a flat plane at a fixed tick.
/// Later issues add content loading, combat, effects and encounters behind this same Step contract.
/// </summary>
public sealed class World
{
    private const float MoveSpeed = 6f; // placeholder until characters come from content (Issue 3)

    private readonly bool[] _active = new bool[SimConstants.MaxPlayers];
    private readonly float[] _x = new float[SimConstants.MaxPlayers];
    private readonly float[] _y = new float[SimConstants.MaxPlayers];
    private readonly float[] _prevX = new float[SimConstants.MaxPlayers];
    private readonly float[] _prevY = new float[SimConstants.MaxPlayers];

    public World(int playerCount)
    {
        if (playerCount < 1 || playerCount > SimConstants.MaxPlayers)
            throw new ArgumentOutOfRangeException(nameof(playerCount), "must be 1-4");
        for (int p = 0; p < playerCount; p++) _active[p] = true;
    }

    public int Tick { get; private set; }

    public bool IsActive(int slot) => _active[slot];
    public (float X, float Y) Position(int slot) => (_x[slot], _y[slot]);
    public (float X, float Y) PreviousPosition(int slot) => (_prevX[slot], _prevY[slot]);

    /// <summary>Advance one tick. <paramref name="commands"/> has one entry per slot.</summary>
    public void Step(ReadOnlySpan<PlayerCommand> commands)
    {
        if (commands.Length < SimConstants.MaxPlayers)
            throw new ArgumentException("need one command per slot", nameof(commands));

        for (int p = 0; p < SimConstants.MaxPlayers; p++)
        {
            _prevX[p] = _x[p];
            _prevY[p] = _y[p];
            if (!_active[p]) continue;

            float mx = commands[p].MoveX, my = commands[p].MoveY;
            float m2 = mx * mx + my * my;
            if (m2 > 1f)
            {
                float inv = 1f / MathF.Sqrt(m2);
                mx *= inv;
                my *= inv;
            }
            _x[p] += mx * MoveSpeed * SimConstants.TickSeconds;
            _y[p] += my * MoveSpeed * SimConstants.TickSeconds;
        }
        Tick++;
    }

    /// <summary>FNV-1a hash of the full state, for determinism checks.</summary>
    public ulong ComputeHash()
    {
        ulong h = 14695981039346656037UL;
        Mix(ref h, Tick);
        for (int p = 0; p < SimConstants.MaxPlayers; p++)
        {
            Mix(ref h, _active[p] ? 1 : 0);
            Mix(ref h, BitConverter.SingleToInt32Bits(_x[p]));
            Mix(ref h, BitConverter.SingleToInt32Bits(_y[p]));
        }
        return h;

        static void Mix(ref ulong hash, int v)
        {
            unchecked
            {
                hash ^= (uint)v;
                hash *= 1099511628211UL;
            }
        }
    }
}
