namespace Evolve.Sim.Testing
{
    /// <summary>
    /// Deterministic fake players for benchmarks, tests and engine bench modes.
    /// Each bot walks between random waypoints and switches every 3 seconds between aiming
    /// in a random direction and leaving the right stick idle (to exercise the aimed-weapon fallback).
    /// Uses no trigonometry, so the inputs are bit-identical on every runtime.
    /// </summary>
    public sealed class BotInputs
    {
        private const int AimPhaseTicks = 180;
        private const int AimChangeTicks = 30;
        private const int WaypointTimeoutTicks = 240;

        private readonly PlayerInput[] _inputs = new PlayerInput[World.MaxPlayers];
        private readonly float[] _wayX = new float[World.MaxPlayers];
        private readonly float[] _wayY = new float[World.MaxPlayers];
        private readonly float[] _aimX = new float[World.MaxPlayers];
        private readonly float[] _aimY = new float[World.MaxPlayers];
        private readonly int[] _wayAge = new int[World.MaxPlayers];
        private readonly bool _stationary;
        private Pcg32 _rng;

        /// <param name="seed">Bot behavior seed.</param>
        /// <param name="stationary">If true, bots never move (worst case: enemies pile up around them). They still aim.</param>
        public BotInputs(ulong seed, bool stationary = false)
        {
            _rng = new Pcg32(seed, 99);
            _stationary = stationary;
        }

        /// <summary>Inputs for the next tick of <paramref name="world"/>. The returned array is reused.</summary>
        public PlayerInput[] Next(World world)
        {
            ArenaGrid g = world.Grid;
            for (int p = 0; p < World.MaxPlayers; p++)
            {
                if (!world.PlayerActive[p])
                {
                    _inputs[p] = default;
                    continue;
                }

                if (world.Tick == 0) PickWaypoint(g, p);

                float dx = _wayX[p] - world.PlayerX[p], dy = _wayY[p] - world.PlayerY[p];
                float d2 = dx * dx + dy * dy;
                _wayAge[p]++;
                if (d2 < 1f || _wayAge[p] > WaypointTimeoutTicks)
                {
                    PickWaypoint(g, p);
                    dx = _wayX[p] - world.PlayerX[p];
                    dy = _wayY[p] - world.PlayerY[p];
                    d2 = dx * dx + dy * dy;
                }

                float mx = 0f, my = 0f;
                if (!_stationary && d2 > 1e-8f)
                {
                    float inv = 1f / System.MathF.Sqrt(d2);
                    mx = dx * inv;
                    my = dy * inv;
                }

                if (world.Tick % AimChangeTicks == 0) PickAim(p);
                bool aiming = ((world.Tick / AimPhaseTicks) + p) % 2 == 0;

                _inputs[p] = aiming
                    ? new PlayerInput(mx, my, _aimX[p], _aimY[p])
                    : new PlayerInput(mx, my, 0f, 0f);
            }
            return _inputs;
        }

        private void PickWaypoint(ArenaGrid g, int p)
        {
            _wayAge[p] = 0;
            for (int attempt = 0; attempt < 8; attempt++)
            {
                float x = _rng.Range(g.MinX + 3f, g.MaxX - 3f);
                float y = _rng.Range(g.MinY + 3f, g.MaxY - 3f);
                _wayX[p] = x;
                _wayY[p] = y;
                if (!g.IsBlocked(x, y)) return;
            }
        }

        private void PickAim(int p)
        {
            float x, y, d2;
            do
            {
                x = _rng.Range(-1f, 1f);
                y = _rng.Range(-1f, 1f);
                d2 = x * x + y * y;
            } while (d2 < 0.04f || d2 > 1f);
            float inv = 1f / System.MathF.Sqrt(d2);
            _aimX[p] = x * inv;
            _aimY[p] = y * inv;
        }
    }
}
