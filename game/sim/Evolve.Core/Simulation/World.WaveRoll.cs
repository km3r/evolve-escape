using System;
using Evolve.Core.Content;

namespace Evolve.Core.Simulation;

/// <summary>
/// What each wave starts with for a character (Q-220): The Gambler's bonus for the wave, and Twin's link whole again. The
/// bonus is a timed buff, so the wave's end takes it away with every other one (<see cref="ClearTimedEffects"/>).
/// </summary>
public sealed partial class World
{
    private const string WaveRollKey = "character/wave-roll";
    private const int WholeWave = 1 << 28;
    private readonly int[] _waveRoll = [-1, -1, -1, -1];

    /// <summary>The bonus this player's character rolled for the running wave, or null.</summary>
    public ModifierDef? WaveRoll(int slot) => _waveRoll[slot] >= 0 && _buffs[slot].Exists(b => b.Key == WaveRollKey) ? Character(slot)!.WaveRolls[_waveRoll[slot]] : null;

    /// <summary>The first tick of a wave.</summary>
    private void StartCharacterWave()
    {
        Array.Clear(_linkSpent);
        for (int p = 0; p < SimConstants.MaxPlayers; p++)
        {
            _waveRoll[p] = -1;
            if (!_active[p] || _left[p] || Character(p)?.WaveRolls is not { Length: > 0 } rolls) continue;
            _waveRoll[p] = Rng.Player(p).NextInt(rolls.Length);
            BuffPlayer(p, WaveRollKey, rolls[_waveRoll[p]], WholeWave, 1);
            RaiseCue(_content.CueIndex(EngineCues.WaveRoll), p, -1, _x[p], _y[p], _waveRoll[p]);
        }
    }
}
