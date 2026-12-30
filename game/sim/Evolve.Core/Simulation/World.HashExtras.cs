using System;
using System.Linq;

namespace Evolve.Core.Simulation;

/// <summary>
/// State the hash used to miss (M3 architecture review R1): per-player input and grace timers, facing, economy counters,
/// and the keyed tables. Dictionaries are mixed in sorted key order, so iteration order never reaches the hash.
/// <c>StateCoverageTests</c> keeps every World field classified as hashed or not state.
/// </summary>
public sealed partial class World
{
    private void MixExtrasHash(ref ulong h)
    {
        for (int p = 0; p < SimConstants.MaxPlayers; p++)
        {
            StateHash.Mix(ref h, _burstGrace[p]);
            StateHash.Mix(ref h, _contactGrace[p]);
            StateHash.Mix(ref h, _dashBuffered[p] ? 1 : 0);
            StateHash.Mix(ref h, _dashHeld[p] ? 1 : 0);
            StateHash.Mix(ref h, _faceX[p]);
            StateHash.Mix(ref h, _faceY[p]);
            StateHash.Mix(ref h, _wasByHand[p] ? 1 : 0);
            StateHash.Mix(ref h, _earned[p]);
            StateHash.Mix(ref h, _spent[p]);
            StateHash.Mix(ref h, _character[p]);
            StateHash.Mix(ref h, _weaponSlots[p]);
            StateHash.Mix(ref h, _condActive[p].Count);
            StateHash.Mix(ref h, _countMods[p].Count);
            if (_stolen[p] > 0f) StateHash.Mix(ref h, _stolen[p]);
            StateHash.Mix(ref h, _auraMods[p].Count);
            if (Character(p)?.Link != null || _linkMods[p].Count > 0) // Q-220; runs without a link keep their hash
            {
                StateHash.Mix(ref h, _linkedTo[p]);
                if (_linkSpent[p]) StateHash.Mix(ref h, 1);
                foreach (Content.ModifierDef m in _linkMods[p]) StateHash.Mix(ref h, m.Value);
            }
            if (_waveRoll[p] >= 0) StateHash.Mix(ref h, _waveRoll[p]); // only characters that roll
            StateHash.Mix(ref h, _fills[p].Count);
        }
        StateHash.Mix(ref h, _deployables.NextId); // was the mine counter: only kinds that use IDs (mines) advance it
        for (int i = 0; i < _arena.BreakableCount; i++) StateHash.Mix(ref h, _arena.BreakableHp(i));
        foreach (var b in _pendingBursts) { StateHash.Mix(ref h, b.Telegraph); StateHash.Mix(ref h, b.Damage); StateHash.Mix(ref h, (int)b.Kind); }
        foreach (var b in _pendingPools) { StateHash.Mix(ref h, b.Telegraph); StateHash.Mix(ref h, b.Radius); StateHash.Mix(ref h, b.Ticks); StateHash.Mix(ref h, b.Damage); }
        for (int p = 0; p < SimConstants.MaxPlayers; p++) if (_poolNext[p] > Tick) StateHash.Mix(ref h, _poolNext[p]);
        MixLeashHash(ref h);
        MixHitCountHash(ref h); // only players with an every-Nth-hit bonus
        MixInfectionHash(ref h); // only players with a once-per-enemy effect
        foreach (var pz in _patches) { StateHash.Mix(ref h, pz.Owner); StateHash.Mix(ref h, pz.Zone); }
        foreach (var wz in _weaponZones) { StateHash.Mix(ref h, (int)(wz.Key >> 32)); StateHash.Mix(ref h, (int)wz.Key); StateHash.Mix(ref h, wz.Zone); }
        StateHash.Mix(ref h, _directorShare); // the old _gasShare (World.Features.cs)
        foreach (char c in _elementOverride ?? "") StateHash.Mix(ref h, c);
        foreach (long k in _weaponMemory.Keys.OrderBy(k => k)) { StateHash.Mix(ref h, (int)(k >> 32)); StateHash.Mix(ref h, (int)k); StateHash.Mix(ref h, _weaponMemory[k]); }
        foreach (int k in _shieldLeash.Keys.OrderBy(k => k)) { StateHash.Mix(ref h, k); StateHash.Mix(ref h, _shieldLeash[k]); }
        foreach (var kv in _reactionVictim) { StateHash.Mix(ref h, (int)(kv.Key >> 32)); StateHash.Mix(ref h, (int)kv.Key); StateHash.Mix(ref h, kv.Value); }
        foreach (string k in _zoneKeys.Keys.OrderBy(k => k, StringComparer.Ordinal)) { foreach (char c in k) StateHash.Mix(ref h, c); StateHash.Mix(ref h, _zoneKeys[k]); }
    }
}
